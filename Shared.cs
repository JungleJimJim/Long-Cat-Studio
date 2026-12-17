using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
[assembly:AssemblyCompany("Jungle Jim")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyProduct("LongCat Avatar Studio")]
public class Shared {
 protected Window win;
 protected static readonly JavaScriptSerializer json=new JavaScriptSerializer();
 protected static string Root=AppDomain.CurrentDomain.BaseDirectory;
 protected static string At(string name)=>Path.Combine(Root,name);
 protected static Stream Resource(string name)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
 protected static string Read(string name){using(var r=new StreamReader(Resource(name))) return r.ReadToEnd();}
 protected static Window Load(string name)=>(Window)XamlReader.Parse(Read(name+".xaml").Replace("THEME",Read("theme.xaml")));
 protected T Get<T>(string name)=>(T)win.FindName(name);
 protected Button B(string name)=>Get<Button>(name);
 protected TextBox Box(string name)=>Get<TextBox>(name);
 protected TextBlock Label(string name)=>Get<TextBlock>(name);
 protected ProgressBar Bar=>Get<ProgressBar>("meter");
 protected void Status(string msg){Label("status").Text=msg;Label("status").ToolTip=msg;}
 protected void Alert(string msg)=>MessageBox.Show(win,msg,win.Title,MessageBoxButton.OK,MessageBoxImage.Information);
 protected void Open(string file){
    try{Process.Start(new ProcessStartInfo(file){UseShellExecute=true});}catch(Exception e){Alert(e.Message);}
 }
 protected static string Arg(string path)=>"\""+path+"\"";
 protected static void Capture(Window w,string file){
    w.UpdateLayout();
    var bmp=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
    bmp.Render(w);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
    using(var s=File.Create(file)) png.Save(s);
 }
 protected static Process current;
 protected async Task<int> Run(string exe,string args,string cwd,string log,Action<string> line){
    using(var output=new StreamWriter(log,false,Encoding.UTF8){AutoFlush=true})
    using(var proc=new Process()){
        var info=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=cwd,RedirectStandardError=true,RedirectStandardOutput=true};
        if(exe.EndsWith("python.exe")){
            info.EnvironmentVariables["PYTHONUTF8"]="1";info.StandardOutputEncoding=info.StandardErrorEncoding=Encoding.UTF8;
        }
        proc.StartInfo=info;
        DataReceivedEventHandler receive=(_,e)=>{
            if(e.Data==null)return;
            lock(output)output.WriteLine(e.Data);
            win.Dispatcher.BeginInvoke(new Action(()=>line(e.Data)));
        };
        proc.OutputDataReceived+=receive;proc.ErrorDataReceived+=receive;
        proc.Start();current=proc;
        try{
            proc.BeginOutputReadLine();proc.BeginErrorReadLine();
            await Task.Run(()=>proc.WaitForExit());
            return proc.ExitCode;
        }finally{current=null;}
    }
 }
 protected static void MainLoop(string[] args,Func<Shared> create){
    try{
        var app=new Application();
        app.DispatcherUnhandledException+=(o,e)=>{MessageBox.Show(e.Exception.Message,"LongCat Studio");e.Handled=true;};
        var instance=create();
        var w=instance.win;
        w.MaxHeight=SystemParameters.WorkArea.Height;
        if(args.Length==2&&args[0]=="--snapshot"){
            w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-10000;
            w.ContentRendered+=(s,e)=>{Capture(w,args[1]);w.Close();};
        }
        app.Run(w);
    }catch(Exception e){if(args.Length>0){File.WriteAllText(At("startup-error.txt"),e.ToString());Environment.ExitCode=1;}else MessageBox.Show(e.ToString(),"LongCat Studio");}
 }
}
