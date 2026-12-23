using System.Drawing.Imaging;
namespace NeoniWorld;
static class Program {
    [STAThread] static int Main(string[] args){
        ApplicationConfiguration.Initialize();
        try{
            if(args.Contains("--verify")){
                foreach(var p in new[]{Plan.Start(),Plan.Start(true),Plan.Compact()}){
                    foreach(var i in p.Items.Where(v=>!p.Valid(v)))Console.Error.WriteLine($"Invalid {i}");
                    if(!p.Sound())throw new Exception($"Invalid plan {p.Width}, "+string.Join(" / ", Access.Zones(p).Where(z=>z.Blocked(p))));
                    if(Plan.Decode(p.Encode()).Encode()!=p.Encode())throw new Exception("Round trip");
                }
                Checks.Run(args.Length>1?args[1]:null);
                Console.WriteLine("Passed");
                return 0;
            }
            if(args.Length>1&&args[0]=="--capture"){
                Directory.CreateDirectory(args[1]);
                using var f=new Form{ClientSize=new(1600,1000),ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None};
                using var gpu=new Gpu(f.Handle);
                Console.WriteLine(gpu.Driver);
                var cam=new Camera();
                foreach(int i in args.Skip(2).DefaultIfEmpty("0").Select(int.Parse)){
                    Plan plan=i>=15?Plan.Compact():Plan.Start(i>=5&&i<=9);
                    if(i>=20)District.Focus(cam,i%10,1.6f);else cam.Preset(plan,i%5,1.6f);
                    if(i==38)cam.Angle=1.42f;
                    if(i==48)cam.Angle=3.45f;
                    if(i==58)cam.Angle=-.58f;
                    if(i is 68 or 78 or 88){
                        cam.At=Scene.AtMarket(new(0,1.51f,.015f));cam.Span=.505f;cam.Angle=i==78?1.57f:0;cam.Elevation=.045f;
                    }
                    cam.Set(1600,1000);
                    var scene=i>=20?new Scene(new List<Vertex>(2200000),i%10==8,true,new Looks{Hair=i!=88}):
                        new Scene(plan,cam.Direction,i%5==4?2:0,i%5==4,hidePendant:i%5 is 1 or 4);
                    gpu.Upload(scene);
                    Console.WriteLine($"View {i}   {scene.Triangles.Count/3} triangles");
                    gpu.Draw(1600,1000,cam,plan,i>=10&&i<15,i%5==4,0);
                    using var bmp=gpu.Capture();
                    bmp.Save(Path.Combine(args[1],$"view-{i}.png"),ImageFormat.Png);
                }
                return 0;
            }
            string? testDir=args.Length==2&&args[0]=="--ui-check"?args[1]:null;
            if(testDir!=null)Directory.CreateDirectory(testDir);
            Application.Run(new Window(testDir,args.Contains("--kora")));
            return testDir!=null&&!File.Exists(Path.Combine(testDir,"ui-check.txt"))?1:0;
        }catch(Exception e){
            Console.Error.WriteLine(e);
            if(args.Length==0)MessageBox.Show(e.Message,"neoniWorld");
            return 1;
        }
    }
}
