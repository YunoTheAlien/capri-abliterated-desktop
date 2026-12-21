namespace CircuitLab
{
    // All editor panes share the six-pixel track and minimum thumb used by Mainframe.
    internal sealed class Rail : Control
    {
        public Ink Palette;
        public bool Horizontal;
        public Action<int> MoveTo;
        internal int Position,Reach;
        int page,grab=-1;
        int Length { get { return Horizontal?Width:Height; } }
        int Thumb { get { return Math.Min(Length,Math.Max(24,(int)((long)Length*page/Math.Max(1,page+Reach)))); } }
        int Start { get { return (int)((long)Position*(Length-Thumb)/Math.Max(1,Reach)); } }
        public Rail()
        {
            DoubleBuffered=true;ResizeRedraw=true;TabStop=false;
            SetStyle(ControlStyles.Selectable,false);
            Cursor=Cursors.Hand;
        }
        public void Sync(int offset,int visible,int total)
        {
            page=Math.Max(1,visible);
            Reach=Math.Max(0,total-page);
            Position=Math.Max(0,Math.Min(Reach,offset));
            Visible=Reach>0;
            Invalidate();
        }
        public void Seek(int to)
        {
            if(MoveTo!=null)MoveTo(Math.Max(0,Math.Min(Reach,to)));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left)return;
            int at=Horizontal?e.X:e.Y;
            if(at<Start || at>=Start+Thumb)Seek(Position+(at<Start?-page:page));
            else { grab=at-Start;Capture=true;Invalidate(); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(grab>=0&&Capture)Seek((int)((long)((Horizontal?e.X:e.Y)-grab)*Reach/Math.Max(1,Length-Thumb)));
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(!Capture) { grab=-1;Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e) { Capture=false;grab=-1;Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Seek(Position-Math.Sign(e.Delta)*Math.Max(1,page/4));
        }
        static Color Blend(Color a,Color b,int amount)
        {
            return Color.FromArgb(a.R+(b.R-a.R)*amount/100,a.G+(b.G-a.G)*amount/100,a.B+(b.B-a.B)*amount/100);
        }
        internal Color Track { get { return Blend(Palette.Well,Palette.Active,14); } }
        internal Color HandleColour { get { return grab<0?Blend(Palette.Active,Palette.Warn,27):Palette.Active; } }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(Palette==null)return;
            e.Graphics.Clear(Track);
            using(var brush=new SolidBrush(HandleColour))
                e.Graphics.FillRectangle(brush,Horizontal?Start:0,Horizontal?0:Start,Horizontal?Thumb:Width,Horizontal?Height:Thumb);
        }
    }

    internal sealed class Rows : Control
    {
        internal readonly Rail Bar=new Rail();
        public List<object> Items=new List<object>();
        public int ItemHeight=25;
        public event DrawItemEventHandler DrawItem;
        public event EventHandler SelectedIndexChanged;
        public Func<int,MouseEventArgs,bool> HandleRow;
        int selected=-1;
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                selected=Math.Max(-1,Math.Min(Items.Count-1,value));
                int y=selected*ItemHeight;
                ScrollTo(y<Bar.Position?y:Math.Max(Bar.Position,y+ItemHeight-Height));
                if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);
            }
        }
        public object SelectedItem { get { return selected<0||selected>=Items.Count?null:Items[selected]; } }
        public Rows()
        {
            DoubleBuffered=true;ResizeRedraw=true;TabStop=true;
            Controls.Add(Bar);Bar.MoveTo=ScrollTo;
            Resize+=delegate { Bar.SetBounds(Width-6,0,6,Height);ScrollTo(Bar.Position); };
        }
        public void ScrollTo(int pos) { Bar.Sync(pos,Height,Items.Count*ItemHeight);Invalidate(); }
        public int IndexFromPoint(Point p)
        {
            int i=(p.Y+Bar.Position)/ItemHeight;
            return i<Items.Count?i:-1;
        }
        protected override bool IsInputKey(Keys key)
        {
            return key==Keys.Up||key==Keys.Down||key==Keys.Home||key==Keys.End||key==Keys.PageUp||key==Keys.PageDown||base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch(e.KeyCode)
            {
                case Keys.Up:SelectedIndex=Math.Max(0,selected-1);break;
                case Keys.Down:SelectedIndex=selected+1;break;
                case Keys.Home:SelectedIndex=0;break;
                case Keys.End:SelectedIndex=Items.Count-1;break;
                case Keys.PageUp:SelectedIndex=Math.Max(0,selected-Height/ItemHeight);break;
                case Keys.PageDown:SelectedIndex=selected+Height/ItemHeight;break;
            }
            base.OnKeyDown(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();int i=IndexFromPoint(e.Location);
            if(i<0)return;
            if(HandleRow!=null&&HandleRow(i,e))return;
            // Keep the row below the pointer stable until a drag has started.
            selected=i;Invalidate();
            if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);
            base.OnMouseDown(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e) { ScrollTo(Bar.Position-Math.Sign(e.Delta)*ItemHeight*2); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(DrawItem==null)return;
            for(int i=Bar.Position/ItemHeight;i<Items.Count && i*ItemHeight<Bar.Position+Height;i++)
                DrawItem(this,new DrawItemEventArgs(e.Graphics,Font,new Rectangle(0,i*ItemHeight-Bar.Position,Width-8,ItemHeight),
                    i,i==selected?DrawItemState.Selected:DrawItemState.None));
        }
    }

    internal sealed class InspectorPane : Panel
    {
        internal readonly Rail Bar=new Rail();
        internal readonly Panel Content=new Panel();
        public InspectorPane()
        {
            Controls.AddRange(new Control[]{Bar,Content});
            Bar.MoveTo=ScrollTo;
            Resize+=delegate { Bar.SetBounds(Width-9,6,6,Math.Max(0,Height-12));ScrollTo(Bar.Position); };
            Content.ControlAdded+=delegate(object sender,ControlEventArgs e) { e.Control.Enter+=FocusedField; };
            Content.ControlRemoved+=delegate(object sender,ControlEventArgs e) { e.Control.Enter-=FocusedField; };
        }
        void FocusedField(object sender,EventArgs e)
        {
            var c=(Control)sender;
            if(c.Top<Bar.Position)ScrollTo(c.Top-25);
            else if(c.Bottom>Bar.Position+Height)ScrollTo(c.Bottom-Height+12);
        }
        public void ScrollTo(int position)
        {
            int total=Content.Controls.Cast<Control>().Select(c=>c.Bottom+14).DefaultIfEmpty(0).Max();
            Bar.Sync(position,Height,total);
            Content.SetBounds(0,-Bar.Position,Math.Max(0,Width-13),Math.Max(Height,total));
        }
        protected override void OnMouseWheel(MouseEventArgs e) { ScrollTo(Bar.Position-Math.Sign(e.Delta)*54); }
    }

    internal sealed class CodeArea : TextBox
    {
        internal readonly Rail Down=new Rail(),Across=new Rail{Horizontal=true};
        int columns;
        int CharWidth { get { return Math.Max(1,TextRenderer.MeasureText("0000000000",Font,Size.Empty,TextFormatFlags.NoPadding).Width/10); } }
        public CodeArea()
        {
            Multiline=true;WordWrap=false;ScrollBars=ScrollBars.None;
            Down.MoveTo=y=>Shift(0,y-Down.Position);
            Across.MoveTo=x=>Shift(x-Across.Position,0);
            TextChanged+=delegate {
                columns=Lines.Select(l=>l.Replace("\t","        ").Length).DefaultIfEmpty(0).Max()+1;
                UpdateBars();
            };
            KeyUp+=delegate { UpdateBars(); };
            MouseUp+=delegate { UpdateBars(); };
            Resize+=delegate { UpdateBars(); };
        }
        public void Put(Panel pane,int x,int y,int w,int h)
        {
            if(Down.Parent==null)pane.Controls.AddRange(new Control[]{Down,Across});
            SetBounds(x,y,w-10,h-10);
            Down.SetBounds(x+w-6,y,6,h-10);Across.SetBounds(x,y+h-6,w-10,6);
            UpdateBars();
        }
        // Query and move only this editor's own line buffer, keeping the selection intact.
        int EditMessage(int code,int x,int y)
        {
            var message=Message.Create(Handle,code,new IntPtr(x),new IntPtr(y));
            base.WndProc(ref message);
            return message.Result.ToInt32();
        }
        public void UpdateBars()
        {
            if(!IsHandleCreated||IsDisposed||Down.IsDisposed)return;
            int line=EditMessage(0xce,0,0),count=EditMessage(0xba,0,0);
            int horizontal=TextLength==0?0:Math.Max(0,2-GetPositionFromCharIndex(0).X);
            Down.Sync(line,ClientSize.Height/Math.Max(1,Font.Height),count);
            Across.Sync((horizontal+CharWidth/2)/CharWidth,(ClientSize.Width-4)/CharWidth,columns);
        }
        void Shift(int chars,int lines)
        {
            if(!IsHandleCreated)return;
            EditMessage(0xb6,chars,lines);UpdateBars();
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e);UpdateBars(); }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x20a)
            {
                int direction=Math.Sign((short)(m.WParam.ToInt64()>>16));
                if((ModifierKeys&Keys.Shift)!=0)Across.Seek(Across.Position-8*direction);
                else Down.Seek(Down.Position-3*direction);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
