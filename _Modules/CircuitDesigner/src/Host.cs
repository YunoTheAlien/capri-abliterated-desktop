// capri-mod: 1
// id: circuit-designer
// name: Circuit designer
// version: 0.2.0
// author: Yuno
// description: Design circuits, route PCBs, measure traces and simulate beginner Uno and ESP32 sketches on Windows.
// requires: api 12
// kind: app
// section: learning
// assets: resistor.png

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
#if !STANDALONE
using CapriDesktop;
#endif

namespace CircuitLab
{
    internal class Ink
    {
        public Color Ground, Panel, Well, Rule, Text, Dim, Active, Live, Warn, Blue;
        public Ink(Func<string,Color,Color> tint)
        {
            Ground=tint("Grid",Color.FromArgb(17,16,16));
            Panel=tint("Panels",Color.FromArgb(26,24,23));
            Well=tint("Fields",Color.FromArgb(42,38,35));
            Rule=tint("Lines",Color.FromArgb(64,56,51));
            Text=tint("Text",Color.FromArgb(237,230,222));
            Dim=tint("Secondary",Color.FromArgb(184,172,158));
            Active=tint("Selection",Color.FromArgb(239,183,69));
            Live=tint("Current",Color.FromArgb(96,231,168));
            Warn=tint("Warnings",Color.FromArgb(255,128,104));
            Blue=tint("Bottom copper",Color.FromArgb(131,167,255));
        }
    }
#if STANDALONE
    internal static class Standalone
    {
        [STAThread] public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Bench(new Ink((s,c)=>c),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Neon Circuits")));
        }
    }
#else
    public class CircuitDesigner : ICapriMod
    {
        Bench window;
        Ink palette;
        ICapriHost host;
        public void Start(ICapriHost h)
        {
            host=h;
            Colours();
            h.Ui.ColoursChanged+=Colours;
            h.Mainframe.AddTile("Circuit designer","chip",delegate {
                if(window==null||window.IsDisposed) window=new Bench(palette,h.Folder);
                window.Show();
                if(window.WindowState==FormWindowState.Minimized) window.WindowState=FormWindowState.Normal;
                window.Activate();
            });
        }
        void Colours()
        {
            palette=new Ink(host.Ui.Colour);
            if(window!=null && !window.IsDisposed) window.Recolour(palette);
        }
        public bool Heard(string words) { return false; }
        public void Stop()
        {
            host.Ui.ColoursChanged-=Colours;
            if(window!=null&&!window.IsDisposed) window.Shutdown();
        }
    }
#endif
}
