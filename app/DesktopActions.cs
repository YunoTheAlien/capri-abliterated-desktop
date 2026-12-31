using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace DesktopNeon
{
    internal static partial class Computer
    {
        // Desktop only. The game flag follows the job even across a temporary switch out of its game.
        [ThreadStatic] internal static bool PlayingStep;
        internal static Func<bool> ShowPointer = delegate { return true; };

        private static bool DesktopStep(Sight view)
        {
            return view != null && view.Window != IntPtr.Zero && !PlayingStep && !holding && !closing
                && !interrupted && !MenuOpen && !RunSeal.On && Security.On(Security.Mouse)
                && !SysLines.Skipped(view.Program, view.Title) && !GameWindow(view);
        }

        // A foreground or keyboard focus change can finish a wait early. An unchanged window
        // provides no evidence of completion, so it keeps the original delay.
        [StructLayout(LayoutKind.Sequential)]
        private struct GuiState
        {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, Menu, Move, Caret;
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(int thread, ref GuiState state);

        private static IntPtr ActiveFocus()
        {
            var state = new GuiState { Size = Marshal.SizeOf(typeof(GuiState)) };
            // Blinking text carets are harmless. Menu and move/size loops need the full delay.
            return GetGUIThreadInfo(0, ref state) && (state.Flags & 0x1e) == 0 ? state.Focus : IntPtr.Zero;
        }

        private struct DesktopWait
        {
            internal IntPtr Window, Focus;
            private IntPtr last;
            private int same;

            internal bool Settled(IntPtr current)
            {
                if (current == IntPtr.Zero || current == Focus) { same = 0; return false; }
                same = current == last ? same + 1 : 1;
                last = current;
                return same >= 5;
            }

            internal void After(int milliseconds)
            {
                if (Window == IntPtr.Zero) { Pause(milliseconds); return; }
                Stopwatch watch = Stopwatch.StartNew();
                while (!interrupted && watch.ElapsedMilliseconds < milliseconds)
                {
                    Thread.Sleep(20);
                    IntPtr current = ActiveFocus();
                    if (Native.GetForegroundWindow() != Window) current = IntPtr.Zero;
                    if (Settled(current) && IsWindow(current) && Native.GetAncestor(current, 2) == Window) return;
                }
            }
        }

        private static DesktopWait BeforeInput(Sight view)
        {
            if (!DesktopStep(view) || Native.GetForegroundWindow() != view.Window) return new DesktopWait();
            IntPtr focus = ActiveFocus();
            return focus == IntPtr.Zero ? new DesktopWait() : new DesktopWait { Window = view.Window, Focus = focus };
        }

        // Keep the normal key down/up path and its release bookkeeping. A partially
        // delivered Return must never trigger another attempt to type the entire field.
        [ThreadStatic] private static bool keyRejected;

        private static bool SubmitEdit()
        {
            keyRejected = false;
            return !interrupted && Keys("enter") && !keyRejected;
        }

        private enum DirectResult { Unsupported, Done, Stale, Uncertain }
        private static int activeRequest;
        private class DesktopRequest
        {
            internal Sight View;
            internal Target Target;
            internal string Tool, Text;
            internal bool Enter, Visible;
            internal Func<bool> Site, Instruction;
            // Copy delegates before dispatch. The job clears its arguments
            // after a timeout, even if an automation provider is still busy.
            internal void Bind(ToolArguments args)
            {
                Site = args.WebCurrent;
                Instruction = InstructionCurrent;
            }
            internal volatile bool Cancelled;
            internal DirectResult Result = DirectResult.Stale;
            private bool sent;
#if CHECKS
            internal string Diagnostic = "started";
#endif
            [Conditional("CHECKS")]
            private void Stage(string detail)
            {
#if CHECKS
                Diagnostic = detail;
#endif
            }

            protected virtual bool InFront()
            {
                return Native.GetForegroundWindow() == View.Window && WindowAt(Target.Middle) == View.Window;
            }

            protected virtual AutomationElement Hit(Point p)
            {
                return AutomationElement.FromPoint(new System.Windows.Point(p.X, p.Y));
            }

            protected virtual AutomationElement FocusedField()
            {
                AutomationElement current = AutomationElement.FocusedElement;
                return current != null && current.Current.HasKeyboardFocus ? current : null;
            }

            private bool Current()
            {
                return !Cancelled && !interrupted && !closing && !MenuOpen && !RunSeal.On && Security.On(Security.Mouse)
                    && InFront() && !Cancelled && !interrupted && (Instruction == null || Instruction());
            }

            private bool BeforeSend()
            {
                return Current() && (Site == null || Site() && Current());
            }

            // Resolve the original hit again instead of retaining a provider from the scan thread.
            private AutomationElement Resolve()
            {
                Point p = Target.Middle;
                AutomationElement e = Hit(p);
                for (int level = 0; level < 6 && e != null; level++, e = TreeWalker.ControlViewWalker.GetParent(e))
                {
                    if (FieldId(e) != Target.Id) continue;
                    var info = e.Current;
                    if (!info.IsEnabled || info.IsOffscreen || info.IsPassword || !info.BoundingRectangle.Contains(p.X, p.Y)
                        || Role(info.ControlType) != Target.Role) return null;
                    string name = System.Text.RegularExpressions.Regex.Replace(info.Name ?? "", @"\s+", " ").Trim();
                    if (name.Length > 60) name = name.Substring(0, 57) + "...";
                    return name == Target.Name ? e : null;
                }
                return null;
            }

            private bool MatchesFocus()
            {
                AutomationElement e = FocusedField();
                return e != null && FieldId(e) == Target.Id && !e.Current.IsPassword && Current();
            }

            private bool WaitUntil(Func<bool> ready)
            {
                Stopwatch sw = Stopwatch.StartNew();
                while (!Cancelled && !interrupted && sw.ElapsedMilliseconds < 700)
                {
                    Thread.Sleep(20);
                    if (ready()) return true;
                }
                return false;
            }

            protected virtual bool Submit() { return SubmitEdit(); }

            private DirectResult Edit(AutomationElement e)
            {
                object pattern;
                if (e.Current.ControlType != ControlType.Edit || !e.Current.IsKeyboardFocusable
                    || !e.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)) return DirectResult.Unsupported;
                Stage("value pattern");
                ValuePattern edit = (ValuePattern)pattern;
                if (edit.Current.IsReadOnly) return DirectResult.Stale;
                string original = edit.Current.Value;
                if (Target.Value == null || original.Length > 60) return DirectResult.Unsupported;
                if (original != Target.Value && System.Text.RegularExpressions.Regex.Replace(original, @"\s+", " ").Trim() == Target.Value)
                    return DirectResult.Unsupported;
                if (original != Target.Value) return DirectResult.Stale;
                if (!MatchesFocus())
                {
                    if (!BeforeSend()) return DirectResult.Stale;
                    e.SetFocus();
                }
                if (!WaitUntil(MatchesFocus) || edit.Current.Value != original || !MatchesFocus() || !BeforeSend())
                    return DirectResult.Stale;
                sent = true;
                Stage("set value");
                edit.SetValue(Text);
                Stage("verify");
                if (!WaitUntil(delegate { return edit.Current.Value == Text; })) return DirectResult.Uncertain;
                if (Enter)
                {
                    if (!MatchesFocus() || edit.Current.Value != Text) return DirectResult.Uncertain;
                    DesktopWait wait = BeforeInput(View);
                    if (edit.Current.Value != Text || !MatchesFocus() || !BeforeSend() || !Submit()) return DirectResult.Uncertain;
                    wait.After(700);
                }
                return DirectResult.Done;
            }

            private DirectResult ClickControl(AutomationElement e)
            {
                object pattern;
                if (e.Current.ControlType == ControlType.CheckBox && e.TryGetCurrentPattern(TogglePattern.Pattern, out pattern))
                {
                    TogglePattern toggle = (TogglePattern)pattern;
                    ToggleState before = toggle.Current.ToggleState;
                    // A named lesson can be withdrawn while the pointer travels.
                    // Check its previous step, window and current state again.
                    var selection = Target.SelectionCurrent;
                    if (!Current() || selection != null && (!selection() || toggle.Current.ToggleState != before) ||
                        !BeforeSend()) return DirectResult.Stale;
                    sent = true;
                    toggle.Toggle();
                    return WaitUntil(delegate { return toggle.Current.ToggleState != before; }) ? DirectResult.Done : DirectResult.Uncertain;
                }
                // Classic buttons can route Invoke through a simulated click which requires
                // foreground activation. Keep their original physical path from the outset.
                if (e.Current.ControlType != ControlType.Button || e.Current.NativeWindowHandle != 0
                    || !e.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
                    return DirectResult.Unsupported;
                DesktopWait wait = BeforeInput(View);
                // The pointer animation may outlast a pause, a profile change
                // or the last verified label. Repeat the guarded selection here.
                var verify = Target.SelectionCurrent;
                if (!Current() || verify != null && !verify() || !BeforeSend()) return DirectResult.Stale;
                sent = true;
                ((InvokePattern)pattern).Invoke();
                wait.After(700);
                return DirectResult.Done;
            }

            private DirectResult Scroll(AutomationElement e)
            {
                // Only the requested control or its nearest scrollable parent. Never search sibling panes.
                for (int level = 0; level < 10 && e != null; level++, e = TreeWalker.ControlViewWalker.GetParent(e))
                {
                    object pattern;
                    if (e.TryGetCurrentPattern(ScrollPattern.Pattern, out pattern))
                    {
                        ScrollPattern pane = (ScrollPattern)pattern;
                        if (pane.Current.VerticallyScrollable)
                        {
                            double before = pane.Current.VerticalScrollPercent;
                            bool up = Text == "up";
                            if (!BeforeSend()) return DirectResult.Stale;
                            if (up ? before <= 0 : before >= 100) return DirectResult.Done;
                            sent = true;
                            pane.Scroll(ScrollAmount.NoAmount, up ? ScrollAmount.LargeDecrement : ScrollAmount.LargeIncrement);
                            return WaitUntil(delegate { return pane.Current.VerticalScrollPercent != before; }) ? DirectResult.Done : DirectResult.Uncertain;
                        }
                    }
                    if (e.Current.ControlType == ControlType.Window || e.Current.NativeWindowHandle == View.Window.ToInt64()) break;
                }
                return DirectResult.Unsupported;
            }

            internal void Run()
            {
                try
                {
                    if (!Current() || AboveHer(View.Window) || HerMainframe(View.Window)) return;
                    Stage("resolve");
                    AutomationElement e = Resolve();
                    if (e == null || !Current()) return;
                    Stage("before dispatch");
                    using (InControl.Hold())
                    {
                        if (Visible)
                        {
                            Glide(Target.Middle);
                            if (!Current() || (e = Resolve()) == null) return;
                        }
                        Result = Tool == "type" ? Edit(e) : Tool == "scroll" ? Scroll(e) : ClickControl(e);
                        if (sent && Visible && !Cancelled && Tool != "scroll") Tapped(Target.Middle);
                    }
                }
                catch (Exception error)
                {
                    Stage(error.GetType().Name + " " + error.HResult);
                    Result = sent ? DirectResult.Uncertain : DirectResult.Stale;
                }
                finally { Interlocked.Exchange(ref activeRequest, 0); }
            }
        }

        private static DirectResult Direct(Sight view, Target target, string tool, ToolArguments args)
        {
            if (target == null || target.Secret || string.IsNullOrEmpty(target.Id) || !target.Automatable
                || !DesktopStep(view) || WindowButton(view, target) || CardBox(target)) return DirectResult.Unsupported;
            if (tool == "click" && ((!string.IsNullOrEmpty(args.Button) && args.Button != "left")
                || target.Role != "button" && target.Role != "checkbox")) return DirectResult.Unsupported;
            if (tool == "type" && (!target.Line || target.Role != "box" || args.Text.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0))
                return DirectResult.Unsupported;
            var request = new DesktopRequest { View = view, Target = target, Tool = tool,
                Text = tool == "scroll" ? args.Direction : args.Text, Enter = args.Enter == "yes", Visible = ShowPointer() };
            request.Bind(args);
            return Dispatch(request);
        }

        private static DirectResult Dispatch(DesktopRequest request)
        {
            if (Interlocked.CompareExchange(ref activeRequest, 1, 0) != 0) return DirectResult.Stale;
            var worker = new Thread(request.Run) { IsBackground = true, Name = "Desktop control" };
            worker.SetApartmentState(ApartmentState.MTA);
            try { worker.Start(); }
            catch { Interlocked.Exchange(ref activeRequest, 0); throw; }
            Stopwatch clock = Stopwatch.StartNew();
            while (!worker.Join(25))
                if (interrupted || clock.ElapsedMilliseconds >= 3500)
                {
                    request.Cancelled = true;
                    return DirectResult.Uncertain;
                }
            return request.Result;
        }

#if CHECKS
        // The isolated smoke desktop may have no foreground handle. Use the actual
        // controls in our fixture, supplying only the window manager observations.
        private sealed class FixtureRequest : DesktopRequest
        {
            internal IntPtr Child;
            internal bool Inactive;
            internal int Attempts;
            protected override bool Submit() { Attempts++; return false; }
            protected override bool InFront() { return !Inactive && IsWindow(Child) && Native.GetAncestor(Child, 2) == View.Window; }
            private AutomationElement item;
            protected override AutomationElement Hit(Point p)
            {
                var all = AutomationElement.FromHandle(Child).FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement e in all) if (FieldId(e) == Target.Id) return item = e;
                return null;
            }
            internal Action ReadingFocus;
            protected override AutomationElement FocusedField()
            {
                if (ReadingFocus != null) ReadingFocus();
                return item;
            }
        }

        internal static void CheckDesktopActions(System.Collections.Generic.List<string> checks)
        {
            string saved = Security.Saved;
            bool playing = PlayingStep, wasInterrupted = interrupted;
            Func<bool> show = ShowPointer;
            try
            {
                interrupted = false;
                Security.Pick(Security.Trusted);
                Job.CheckSettingResults();
                checks.Add("PASS a named setting needs a stable final state and never toggles again on an uncertain result");
                Job.CheckControlPurpose();
                checks.Add("PASS a doubtful control can be withheld before input");
                Job.CheckDesktopOutcomes();
                checks.Add("PASS a failed desktop action cannot become a claim of completion");
                Job.CheckRevisions();
                checks.Add("PASS a correction invalidates previous instructions and approvals, and ordinary asides preserve them");
                ShowPointer = delegate { return false; };
                var wait = new DesktopWait { Window = new IntPtr(1), Focus = new IntPtr(10) };
                for (int i = 0; i < 13; i++) if (wait.Settled(new IntPtr(10))) throw new Exception("Unchanged focus shortened a wait.");
                for (int i = 0; i < 4; i++) if (wait.Settled(new IntPtr(11))) throw new Exception("Transient focus treated as ready.");
                if (wait.Settled(IntPtr.Zero)) throw new Exception("Missing focus treated as ready.");
                for (int i = 0; i < 4; i++) if (wait.Settled(new IntPtr(11))) throw new Exception("Focus sample gap ignored.");
                if (!wait.Settled(new IntPtr(11))) throw new Exception("Stable focus never ready.");
                checks.Add("PASS adaptive wait needs five consecutive changed samples, ignores gaps and preserves a slow response");
                var args = new ToolArguments { Text = "fresh" };
                Sight fake = new Sight { Window = new IntPtr(7), Program = "notepad" };
                Target sample = new Target { Automatable = true, Id = "123", Role = "box", Line = true };
                PlayingStep = true;
                if (DesktopStep(fake)) throw new Exception("Game job accelerated.");
                PlayingStep = false;
                if (!DesktopStep(fake)) throw new Exception("Trusted desktop unavailable.");
                sample.Secret = true;
                if (Direct(fake, sample, "type", args) != DirectResult.Unsupported) throw new Exception("Secret edit used direct input.");
                sample.Secret = false;
                Security.Pick(Security.Lockdown);
                if (DesktopStep(fake)) throw new Exception("Lockdown accelerated.");
                Security.Pick(Security.Trusted);
                interrupted = true;
                if (DesktopStep(fake)) throw new Exception("Interruption missed.");
                interrupted = false;
                checks.Add("PASS adaptive input leaves game jobs, secrets, Lockdown and interrupted steps on their guarded paths");
                Exception problem = null;
                Thread host = new Thread(delegate()
                {
                    try { DesktopFixture(args); }
                    catch (Exception error) { problem = error; }
                });
                host.SetApartmentState(ApartmentState.STA);
                host.IsBackground = true;
                host.Start();
                Stopwatch limit = Stopwatch.StartNew();
                while (!host.Join(10) && limit.ElapsedMilliseconds < 45000) System.Windows.Forms.Application.DoEvents();
                if (host.IsAlive) throw new Exception("Test window stalled.");
                if (problem != null) throw problem;
                checks.Add("PASS native desktop controls with simulated window focus apply two edits once each, flag failed Return, invoke, toggle and scroll only the second pane, reject inactive and stale targets");
            }
            finally
            {
                PlayingStep = playing;
                ShowPointer = show;
                interrupted = wasInterrupted;
                Security.Load(saved);
            }
        }

        private static void DesktopFixture(ToolArguments args)
        {
            var form = new System.Windows.Window { Title = "Desktop action fixture", Width = 430, Height = 410, Left = 40, Top = 50 };
            var layout = new System.Windows.Controls.StackPanel { Margin = new System.Windows.Thickness(12) };
            var edit = new System.Windows.Controls.TextBox { Text = "old", Height = 28 };
            var button = new System.Windows.Controls.Button { Content = "Count", Height = 35 };
            var check = new System.Windows.Controls.CheckBox { Content = "Option", Height = 32 };
            int changes = 0, clicks = 0;
            edit.TextChanged += delegate { changes++; };
            button.Click += delegate { clicks++; };
            var panes = new System.Windows.Controls.ScrollViewer[2];
            layout.Children.Add(edit);
            layout.Children.Add(button);
            layout.Children.Add(check);
            for (int i = 0; i < panes.Length; i++)
            {
                var entries = new System.Windows.Controls.StackPanel();
                entries.Children.Add(new System.Windows.Controls.Button { Content = "Pane " + i, Height = 28 });
                entries.Children.Add(new System.Windows.Controls.TextBlock { Height = 500, Text = "Scroll content" });
                layout.Children.Add(panes[i] = new System.Windows.Controls.ScrollViewer { Height = 105, Content = entries });
            }
            form.Content = layout;
            form.Show();
            form.UpdateLayout();
            IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(form).Handle;
            var view = new Sight { Window = hwnd, Bounds = System.Windows.Forms.Screen.FromHandle(hwnd).Bounds, Title = form.Title, Program = "notepad" };
            string issue = null;
            var dispatcher = form.Dispatcher;
            Thread test = new Thread(delegate()
            {
                try
                {
                    var items = Read(view.Window, view.Bounds, view.Words);
                    Target field = items.Find(t => t.Line);
                    Target action = items.Find(t => t.Name == "Count");
                    Target toggle = items.Find(t => t.Role == "checkbox");
                    Target pane = items.Find(t => t.Name == "Pane 1");
                    if (field == null || action == null || toggle == null || pane == null)
                        throw new Exception("Missing fixture controls (" + items.Count + ").");
                    if (Native.GetForegroundWindow() != view.Window || WindowAt(field.Middle) != view.Window)
                        if (Direct(view, field, "type", args) != DirectResult.Stale)
                            throw new Exception("Missing foreground allowed an edit.");
                    Func<Target, string, string, FixtureRequest> make = (target, tool, text) =>
                        new FixtureRequest { View = view, Target = target, Tool = tool, Text = text, Child = hwnd };
                    var inactive = make(field, "type", args.Text);
                    inactive.Inactive = true;
                    if (Dispatch(inactive) != DirectResult.Stale) throw new Exception("Inactive window accepted input.");
                    Action<FixtureRequest> run = delegate(FixtureRequest request)
                    {
                        var result = Dispatch(request);
                        if (result != DirectResult.Done)
                            throw new Exception(request.Tool + " " + request.Target.Role + " " + result + " stage=" + request.Diagnostic + " timeout=" + request.Cancelled);
                    };
                    // Same window and control ID, but the bound destination
                    // has changed since the job handed off its arguments.
                    foreach (var switched in new[] { make(field, "type", "wrong"), make(toggle, "click", null),
                        make(action, "click", null), make(pane, "scroll", "down") })
                    {
                        int checkedSite = 0;
                        var bound = new ToolArguments { WebCurrent = () => { checkedSite++; return false; } };
                        switched.Bind(bound);
                        bound.WebCurrent = null;
                        if (Dispatch(switched) != DirectResult.Stale || checkedSite == 0)
                            throw new Exception("A delayed control ignored its destination.");
                    }
                    var revised = make(action, "click", null);
                    bool valid = true;
                    revised.Instruction = () => valid;
                    revised.Site = () => { valid = false; return true; };
                    if (Dispatch(revised) != DirectResult.Stale || valid)
                        throw new Exception("A correction during the destination check escaped.");
                    var duringFocus = make(field, "type", "stale");
                    bool samePage = true;
                    duringFocus.Site = () => samePage;
                    duringFocus.ReadingFocus = () => samePage = false;
                    if (Dispatch(duringFocus) != DirectResult.Stale || samePage)
                        throw new Exception("A destination change during a focus read escaped.");
                    run(make(field, "type", args.Text));
                    field.Value = args.Text;
                    var failedReturn = make(field, "type", "new text");
                    failedReturn.Enter = true;
                    if (Dispatch(failedReturn) != DirectResult.Uncertain || failedReturn.Attempts != 1)
                        throw new Exception("Unconfirmed Return reported success or allowed a retry.");
                    run(make(action, "click", null));
                    bool checkedAgain = false;
                    toggle.SelectionCurrent = () => { checkedAgain = true; return false; };
                    if (Dispatch(make(toggle, "click", null)) != DirectResult.Stale || !checkedAgain)
                        throw new Exception("A revoked checkbox lesson reached direct input.");
                    var withdrawn = make(toggle, "click", null);
                    bool permitted = true;
                    withdrawn.Instruction = () => permitted;
                    toggle.SelectionCurrent = () => { permitted = false; return true; };
                    if (Dispatch(withdrawn) != DirectResult.Stale || permitted)
                        throw new Exception("A queued checkbox survived withdrawal during review.");
                    toggle.SelectionCurrent = null;
                    run(make(toggle, "click", null));
                    run(make(pane, "scroll", "down"));
                    action.Id += ".stale";
                    if (Dispatch(make(action, "click", null)) != DirectResult.Stale) throw new Exception("Stale target invoked.");
                }
                catch (Exception error) { issue = error.Message; }
                finally { dispatcher.BeginInvoke(new Action(delegate { form.Close(); })); }
            });
            test.IsBackground = true;
            form.Closed += delegate { dispatcher.BeginInvokeShutdown(System.Windows.Threading.DispatcherPriority.Background); };
            test.Start();
            System.Windows.Threading.Dispatcher.Run();
            if (issue != null || edit.Text != "new text" || clicks != 1 || changes != 2 || check.IsChecked != true
                || panes[0].VerticalOffset != 0 || panes[1].VerticalOffset <= 0)
                throw new Exception("Desktop fixture " + issue + " clicks=" + clicks + " edits=" + changes + " toggle=" + check.IsChecked + " pane=" + panes[1].VerticalOffset);
        }
#endif

        private static string DirectFailure(DirectResult result)
        {
            if (interrupted) return Why;
            if (result == DirectResult.Stale) return "Couldn't verify that control. Scan the window again.";
            if (result == DirectResult.Uncertain)
            {
                Interrupt("Couldn't confirm the action. Stopped to avoid repeating it.");
                return Why;
            }
            return null;
        }
    }
}
