using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
class Setup:Shared{
 const string name="LongCat Studio.exe";
 const string marker=".junglejim-longcat16";
 bool busy=false,stopped=false,done=false;
 string target="";
 string last="";
 static string[] command;
 class Entry{public string name{get;set;}public long size{get;set;}}
 Entry[] files=json.Deserialize<Entry[]>(Read("files.json"));
 DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 [STAThread] static void Main(string[] args){command=args;MainLoop(args,()=>new Setup());}
 Setup(){
    win=Load("setup");
    Box("target").Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LongCat16");
    var tested=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Codex","LongCat16");
    if(File.Exists(Path.Combine(tested,marker)))Box("target").Text=tested;
    B("browse").Click+=(_,e)=>{
        using(var d=new Forms.FolderBrowserDialog{Description="Choose a parent folder. Studio will use a LongCat16 folder inside it.",ShowNewFolderButton=true}){
            if(d.ShowDialog()==Forms.DialogResult.OK)Box("target").Text=File.Exists(Path.Combine(d.SelectedPath,marker))||string.Equals(Path.GetFileName(d.SelectedPath),"LongCat16",StringComparison.OrdinalIgnoreCase)?d.SelectedPath:Path.Combine(d.SelectedPath,"LongCat16");
        }
    };
    B("install").Click+=async(_,e)=>{if(done)win.Close();else if(busy)Stop();else await Install();};
    win.Closing+=(_,e)=>{if(busy){e.Cancel=true;Stop();}};
    timer.Tick+=(_,e)=>Update();
    if(command.Length==2&&command[0]=="--verify"){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-10000;
        win.ContentRendered+=async(_,e)=>{
            foreach(var k in new[]{"desk","menu","launch"})Get<CheckBox>(k).IsChecked=false;
            Box("target").Text=command[1];
            await Install();Environment.ExitCode=done?0:1;win.Close();
        };
    }
 }
 void Stop(){
    var p=current;
    if(p==null||p.HasExited||stopped)return;
    stopped=true;Status("Pausing setup");
    try{using(var killer=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskkill.exe"),"/PID "+p.Id+" /T /F"){UseShellExecute=false,CreateNoWindow=true})){killer.WaitForExit(3000);}}
    catch{stopped=false;}
 }
 void Update(){
    long count=0,total=files.Sum(x=>x.size);
    for(int i=0;i<files.Length;i++){
        var f=files[i];
        var path=Path.Combine(target,i==0?"downloads":@"ComfyUI_windows_portable\ComfyUI\models",f.name);
        if(File.Exists(path)||(i==0&&File.Exists(Path.Combine(target,"engine-v049.ok"))))count+=f.size;
        else try{if(File.Exists(path+".part"))using(var s=File.Open(path+".part",FileMode.Open,FileAccess.Read,FileShare.ReadWrite))count+=s.Length;}catch(IOException){}
    }
    Bar.Value=97.0*count/total;
    Label("detail").Text=string.Format("{0:0.00} of {1:0.00} GB  ·  {2:0}%",count/1e9,total/1e9,100.0*count/total);
 }
 void Extract(){
    using(var z=new ZipArchive(Resource("payload.zip"),ZipArchiveMode.Read)){
        foreach(var f in z.Entries){
            var dest=Path.GetFullPath(Path.Combine(target,f.FullName));
            if(!dest.StartsWith(target+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid entry");
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if(f.Name!="")f.ExtractToFile(dest,true);
        }
    }
 }
 void Shortcut(Environment.SpecialFolder location){
    var file=Path.Combine(Environment.GetFolderPath(location),"LongCat Avatar Studio.lnk");
    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    dynamic link=shell.CreateShortcut(file);
    if(File.Exists(file)&&!string.Equals((string)link.TargetPath,Path.Combine(target,name),StringComparison.OrdinalIgnoreCase)){
        file=Path.Combine(Path.GetDirectoryName(file),"LongCat Avatar Studio "+DateTime.Now.ToString("yyyyMMddHHmmss")+".lnk");
        link=shell.CreateShortcut(file);
    }
    link.TargetPath=Path.Combine(target,name);link.WorkingDirectory=target;link.Description="LongCat Avatar 1.6 by Jungle Jim";link.Save();
 }
 async Task Install(){
    try{
        last="";stopped=false;
        var raw=Box("target").Text.Trim().Trim('"');
        if(raw.Length<4||raw[1]!=':'||raw[2]!='\\')throw new Exception("Choose a local folder using a full drive path.");
        target=Path.GetFullPath(raw).TrimEnd('\\');
        if(target.Length<4||target.Length>85)throw new Exception("Choose a folder path of 4 to 85 characters to leave space for the runtime's nested folders.");
        var drive=new DriveInfo(Path.GetPathRoot(target));
        if(drive.DriveFormat=="FAT32")throw new Exception("FAT32 cannot store the model. Select an NTFS disk.");
        var tag=Path.Combine(target,marker);
        bool existing=File.Exists(tag)&&File.ReadAllText(tag)=="LongCat16-v1";
        if(!existing&&Directory.Exists(target)&&Directory.EnumerateFileSystemEntries(target).Any())throw new Exception("Choose an empty installation folder to protect your existing files.");
        if(!existing&&drive.AvailableFreeSpace<35000000000L)throw new Exception("Please choose a drive with at least 35 GB free.");
        busy=true;Get<StackPanel>("options").IsEnabled=false;B("install").Content="Pause";
        Directory.CreateDirectory(target);
        File.WriteAllText(tag,"LongCat16-v1");
        Status("Installing Studio");
        Extract();timer.Start();Update();
        var ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        var code=await Run(ps,"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "+Arg(Path.Combine(target,"install.ps1"))+" -Root "+Arg(target),target,Path.Combine(target,"setup.log"),msg=>{
            if(msg.Length>0&&!msg.StartsWith(" ")&&!msg.StartsWith("+")&&!msg.StartsWith("At ")){last=msg;Status(msg);}
        });
        timer.Stop();
        if(stopped){Status("Setup paused. Install again in this folder to resume.");return;}
        if(code!=0)throw new Exception("Setup failed. Check setup.log in the installation folder, then retry. "+last);
        Status("Testing CUDA and the LongCat worker");Bar.Value=98;
        code=await Run(Path.Combine(target,@"ComfyUI_windows_portable\python_embeded\python.exe"),"-s -u "+Arg(Path.Combine(target,"render.py")),target,Path.Combine(target,"cuda.log"),msg=>{if(msg.StartsWith("READY"))last=msg;});
        if(stopped){Status("Paused. Select Install to resume.");return;}
        if(code!=0||!last.StartsWith("READY"))throw new Exception("CUDA test failed. Check cuda.log and the NVIDIA driver.");
        if(Get<CheckBox>("desk").IsChecked==true)Shortcut(Environment.SpecialFolder.DesktopDirectory);
        if(Get<CheckBox>("menu").IsChecked==true)Shortcut(Environment.SpecialFolder.Programs);
        done=true;Status("Studio is ready  ·  "+last.Substring(6));Bar.Value=100;Label("detail").Text="Installed in "+target;
        if(Get<CheckBox>("launch").IsChecked==true)Open(Path.Combine(target,name));
    }catch(Exception e){
        Status(e.Message);
        if(command.Length>0)File.WriteAllText(At("verify-error.txt"),e.ToString());
    }finally{
        busy=false;timer.Stop();Get<StackPanel>("options").IsEnabled=!done;B("install").Content=done?"Finish":"Install Studio";
    }
 }
}
