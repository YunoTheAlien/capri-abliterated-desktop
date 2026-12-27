// capri-mod: 1
// id: circuit-designer
// name: Circuit designer
// version: 0.2.2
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
using DesktopNeon;
#endif

namespace CircuitLab
{
    internal class Ink
    {
        public Color Faint, Brim, Glow, Hot, Cyan, Rose;
        public Color Tone(int r,int g,int b) { return Color.FromArgb(r,g,b); }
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
            Faint=tint("Frame icons",Color.FromArgb(146,130,140));
            Brim=tint("Frame edge",Color.FromArgb(120,30,44));
            Glow=tint("Frame title",Color.FromArgb(54,14,26));
            Hot=tint("Frame accent",Color.FromArgb(232,66,70));
            Cyan=tint("Frame lights",Color.FromArgb(94,240,246));
            Rose=tint("Title text",Color.FromArgb(255,93,102));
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
    public class CircuitDesigner : INeonMod
    {
        Bench window;
        Ink palette;
        INeonHost host;
        public void Start(INeonHost h)
        {
            host=h;
            Colours();
            h.Ui.ColoursChanged+=Colours;
            h.Mainframe.AddTile("Circuit designer","chip",OpenBench);
            h.Mods.Received+=FromHouse;
        }
        void FromHouse(string from,string topic,string data)
        {
            if(from!="neoni"||topic!="house computer open"||data!="") return;
            OpenBench();
            host.Mods.SendTo(from,"house computer opened","");
        }
        void OpenBench()
        {
            if(window==null||window.IsDisposed) window=new Bench(palette,host.Folder);
            window.Show();
            if(window.WindowState==FormWindowState.Minimized) window.WindowState=FormWindowState.Normal;
            window.Activate();
        }
        void Colours()
        {
            palette=new Ink(host.Ui.Colour);
            if(window!=null && !window.IsDisposed) window.Recolour(palette);
        }
        public bool Heard(string words) { return false; }
        public void Stop()
        {
            host.Mods.Received-=FromHouse;
            host.Ui.ColoursChanged-=Colours;
            if(window!=null&&!window.IsDisposed) window.Shutdown();
        }
    }
#endif
}
