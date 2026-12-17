using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

class Studio:Shared {
 class Options {
    public string outputFolder="";
    public string image="",audio="",prompt="",shape="fit",seed="871";
    public bool preview=true,compact=true,remember=false,autoPlay=false;
 }
 Options prefs=new Options();
 bool Selected(string id)=>Get<RadioButton>(id).IsChecked==true;
 string[] shapes={"fit","portrait","square","wide"};
 string image="",audio="",latest="",error="";
 int width,height;
 double ratio=1;
 bool busy,cancelled;
 string[] imageExt={".jpg",".jpeg",".png"};
 string[] audioExt={".wav",".mp3",".flac",".m4a",".ogg",".aac"};
 string videos=>string.IsNullOrWhiteSpace(prefs.outputFolder)?At("Videos"):prefs.outputFolder;
 void RefreshVideos(){
    latest=null;
    try{
        if(videos==At("Videos")) Directory.CreateDirectory(videos);
        latest=Directory.EnumerateFiles(videos,"*.mp4").Where(f=>Path.GetExtension(f).Equals(".mp4",StringComparison.OrdinalIgnoreCase)).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }catch(IOException){}catch(UnauthorizedAccessException){}
    B("play").IsEnabled=File.Exists(latest);
    B("videos").ToolTip=videos;
 }
 static string CheckFolder(string value){
    var path=value.Trim().Trim('"');
    if(!((path.Length>=3&&path[1]==':'&&(path[2]=='\\'||path[2]=='/'))||path.StartsWith(@"\\",StringComparison.Ordinal)))
        throw new IOException("Enter a full folder path or choose Browse.");
    path=Path.GetFullPath(path);
    if(path.Length>Path.GetPathRoot(path).Length)path=path.TrimEnd('\\');
    if(!Directory.Exists(path))throw new IOException("This folder is unavailable. Reconnect the drive or choose an existing folder in Settings.");
    using(var probe=new FileStream(Path.Combine(path,".longcat-"+Guid.NewGuid().ToString("N")+".tmp"),FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){probe.WriteByte(0);}
    return path;
 }
 string opt=>At("studio.json");
 Stopwatch watch=new Stopwatch();
 DispatcherTimer ticker=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 static string[] command;
 [STAThread] static void Main(string[] args){
    command=args;
    using(var mutex=new Mutex(true,@"Local\JungleJim_LongCat16_"+Root.ToUpperInvariant().GetHashCode(),out bool first)){
        if(!first){if(args.Length==0)MessageBox.Show("Studio is already running. Check the taskbar.");return;}
        MainLoop(args,()=>new Studio());
    }
 }
 Studio(){
    win=Load("studio");
    B("play").Click+=(_,e)=>Open(latest);
    B("videos").Click+=(_,e)=>{if(Directory.Exists(videos))Open(videos);else Alert("The video folder is unavailable. Reconnect the drive or choose a folder in Settings.");};
    B("settings").Click+=(_,e)=>Settings();
    B("browseImage").Click+=(_,e)=>Choose(true);
    B("browseAudio").Click+=(_,e)=>Choose(false);
    Get<Border>("drop").MouseLeftButtonUp+=(_,e)=>Choose(true);
    B("clear").Click+=(_,e)=>SetImage("");
    B("listen").Click+=(_,e)=>Open(audio);
    B("listen").IsEnabled=false;
    B("random").Click+=(_,e)=>Box("seed").Text=new Random().Next().ToString();
    B("generate").Click+=async (_,e)=>{if(busy)Cancel();else await Render();};
    B("example").Click+=(_,e)=>Sample();
    win.AllowDrop=true;
    win.PreviewDragOver+=(_,e)=>{e.Effects=!busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
    win.PreviewDrop+=(_,e)=>{
        e.Handled=true;if(busy)return;
        foreach(string path in e.Data.GetData(DataFormats.FileDrop) as string[]??new string[0]){
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(imageExt.Contains(ext))SetImage(path);
            else if(audioExt.Contains(ext))SetAudio(path);
            else Status("Choose a PNG, JPG or voice recording.");
        }
    };
    foreach(var id in shapes.Concat(new[]{"draft","standard"}))Get<RadioButton>(id).Checked+=(_,e)=>Size();
    ticker.Tick+=(_,e)=>Label("elapsed").Text=watch.Elapsed.ToString(@"hh\:mm\:ss");
    win.Closing+=(_,e)=>{
        if(busy){e.Cancel=true;if(MessageBox.Show(win,"Stop this render? Once it stops you can close Studio.","LongCat",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Cancel();return;}
        if(command.Length==0)Save();
    };
    try{
        if(File.Exists(opt))prefs=json.Deserialize<Options>(File.ReadAllText(opt))??new Options();
    }catch{prefs=new Options();}
    RefreshVideos();
    try{
        if(prefs.remember){
            if(File.Exists(prefs.image))SetImage(prefs.image);
            if(File.Exists(prefs.audio))SetAudio(prefs.audio);
            Box("prompt").Text=prefs.prompt;Box("seed").Text=prefs.seed;
            Get<RadioButton>(shapes.Contains(prefs.shape)?prefs.shape:"fit").IsChecked=true;
            Get<RadioButton>(prefs.compact?"draft":"standard").IsChecked=true;
            Get<RadioButton>(prefs.preview?"preview":"full").IsChecked=true;
        }
    }catch{prefs.remember=false;}
    Size();
    Status(audio==""?"Choose a recording or try the sample.":"Ready to render");
    if(command.Length==2&&command[0]=="--snapshot")Sample();
    if(command.Length==2&&command[0]=="--check"){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-10000;
        win.ContentRendered+=async (_,e)=>{
            Sample();
            var dialog=SettingsWindow();dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-10000;
            dialog.Show();Capture(dialog,command[1]);dialog.Close();
            if(command[1].EndsWith("render.png"))await Render();
            win.Close();
        };
    }
 }
 void Sample(){
    SetImage(At("sample.jpg"));SetAudio(At("hello.wav"));
    Box("prompt").Text="A friendly space pilot in an orange flight suit looks into the camera and speaks warmly. Natural blinking, small head movements, soft studio lighting, steady camera.";
    Get<RadioButton>("fit").IsChecked=true;Get<RadioButton>("draft").IsChecked=true;Get<RadioButton>("preview").IsChecked=true;Box("seed").Text="871";
    Status("Sample loaded. Select Create video to begin.");
 }
 void Choose(bool pic){
    var d=new OpenFileDialog{Filter=pic?"Portrait|*.jpg;*.jpeg;*.png":"Voice|*.wav;*.mp3;*.m4a;*.flac;*.ogg;*.aac"};
    if(d.ShowDialog(win)==true){if(pic)SetImage(d.FileName);else SetAudio(d.FileName);}
 }
 void SetImage(string path){
    var img=Get<Image>("picture");
    if(path!=""){
        var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=900;b.UriSource=new Uri(path);b.EndInit();b.Freeze();
        ratio=(double)b.PixelWidth/b.PixelHeight;img.Source=b;
    }else{ratio=1;img.Source=null;}
    image=path;Label("imageLabel").Text=path==""?"PNG or JPG":Path.GetFileName(path);
    Label("imageLabel").ToolTip=path;
    Get<StackPanel>("empty").Visibility=path==""?Visibility.Visible:Visibility.Collapsed;
    Size();
 }
 void SetAudio(string path){audio=path;Label("audioLabel").Text=Path.GetFileName(path);Label("audioLabel").ToolTip=path;B("listen").IsEnabled=true;Status("Ready to render");}
 void Size(){
    bool compact=Selected("draft");
    double r=Selected("portrait")?0.57:Selected("wide")?1.78:Selected("square")?1:ratio;
    int a=compact?288:480,b=compact?512:832,c=compact?384:624;
    if(r>0.87&&r<1.15){width=height=c;}
    else{
        if(Selected("fit")&&r>0.65&&r<1.54){a=compact?320:512;b=compact?448:768;}
        width=r<1?a:b;height=r<1?b:a;
    }
    Label("size").Text=width+" × "+height+"  ·  25 fps";
    Get<Image>("picture").Stretch=System.Windows.Media.Stretch.Uniform;
    Get<Border>("drop").ToolTip="The output is center-cropped to "+width+" × "+height+".";
 }
 void Save(){
    var p=new Options{remember=prefs.remember,autoPlay=prefs.autoPlay,outputFolder=prefs.outputFolder};
    if(p.remember){
        p.image=image;p.audio=audio;p.prompt=Box("prompt").Text;p.seed=Box("seed").Text;
        p.shape=shapes.First(Selected);p.preview=Selected("preview");p.compact=Selected("draft");
    }
    File.WriteAllText(opt,json.Serialize(p));
 }
 const string Repo="JungleJimJim/Long-Cat-Studio";
 static readonly Version Installed=new Version(typeof(Studio).Assembly.GetName().Version.ToString(3));
 static readonly HttpClient Client=new HttpClient{Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=1024*1024};
 static Version ReleaseVersion(string tag){
    if(string.IsNullOrEmpty(tag))throw new FormatException();
    if(tag.StartsWith("v",StringComparison.OrdinalIgnoreCase))tag=tag.Substring(1);
    if(!Version.TryParse(tag,out var v)||v.Revision>=0)throw new FormatException();
    return new Version(v.Major,v.Minor,Math.Max(0,v.Build));
 }
 void ConnectUpdates(Window dialog){
    var status=(TextBlock)dialog.FindName("updateStatus");
    var button=(Button)dialog.FindName("updates");
    var release=(Button)dialog.FindName("release");
    ((TextBlock)dialog.FindName("version")).Text="Installed version "+Installed;
    release.Click+=(_,e)=>Open("https://github.com/"+Repo+"/releases/latest");
    button.Click+=async (_,e)=>{
        button.IsEnabled=false;
        release.Visibility=Visibility.Collapsed;
        status.Text="Checking GitHub…";
        try{
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            using(var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/"+Repo+"/releases/latest")){
                request.Headers.UserAgent.ParseAdd("LongCatStudio/"+Installed);
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using(var response=await Client.SendAsync(request)){
                    if(!response.IsSuccessStatusCode){
                        int code=(int)response.StatusCode;
                        status.Text=code==404?"No public release found.":code==403||code==429?"GitHub limited requests. Try again later.":"GitHub is unavailable. Try again later.";
                        release.Visibility=Visibility.Visible;
                        return;
                    }
                    var data=json.Deserialize<System.Collections.Generic.Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
                    var available=ReleaseVersion(data["tag_name"] as string);
                    if(available>Installed){
                        status.Text="Version "+available+" is available.";
                        release.Visibility=Visibility.Visible;
                    }else status.Text="You’re up to date.";
                }
            }
        }catch(TaskCanceledException){status.Text="Update check timed out. Try again.";}
        catch(HttpRequestException){status.Text="Couldn’t reach GitHub. Check your connection.";}
        catch(Exception){status.Text="Couldn’t read the latest version.";release.Visibility=Visibility.Visible;}
        finally{button.IsEnabled=true;}
    };
 }
 Window SettingsWindow(){
    var w=Load("settings");w.Owner=win;
    ConnectUpdates(w);
    w.MaxHeight=SystemParameters.WorkArea.Height;
    var where=(TextBox)w.FindName("where");where.Text=videos;
    var hint=(TextBlock)w.FindName("hint");
    if(busy){
        ((StackPanel)w.FindName("destination")).IsEnabled=false;
        hint.Text="You can change the folder after this render finishes.";
    }
    ((Button)w.FindName("browsePath")).Click+=(_,e)=>{
        using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="Choose where to save new LongCat videos",ShowNewFolderButton=true}){
            if(Directory.Exists(where.Text))picker.SelectedPath=where.Text;
            if(picker.ShowDialog(new DialogOwner(w))==System.Windows.Forms.DialogResult.OK)where.Text=picker.SelectedPath;
        }
    };
    ((Button)w.FindName("resetPath")).Click+=(_,e)=>where.Text=At("Videos");
    var auto=(CheckBox)w.FindName("autoPlay");auto.IsChecked=prefs.autoPlay;
    var rem=(CheckBox)w.FindName("remember");rem.IsChecked=prefs.remember;
    ((Button)w.FindName("store")).Click+=(_,e)=>Open("https://junglejimjim.github.io/3D/");
    ((Button)w.FindName("guide")).Click+=(_,e)=>Open(At("Guide.txt"));
    ((Button)w.FindName("folder")).Click+=(_,e)=>Open(Root);
    ((Button)w.FindName("log")).Click+=(_,e)=>Open(At("render.log"));
    ((Button)w.FindName("log")).IsEnabled=File.Exists(At("render.log"));
    ((Button)w.FindName("done")).Click+=(_,e)=>{
        var old=prefs;
        try{
            var path=where.Text;
            if(path!=videos){
                if(path==At("Videos"))Directory.CreateDirectory(path);
                path=CheckFolder(path);
            }
            prefs=new Options{remember=rem.IsChecked==true,autoPlay=auto.IsChecked==true,
                outputFolder=string.Equals(path,At("Videos"),StringComparison.OrdinalIgnoreCase)?"":path};
            Save();
        }catch(Exception ex){prefs=old;hint.Text=ex.Message;hint.Foreground=System.Windows.Media.Brushes.Salmon;return;}
        w.Close();
        if(old.outputFolder!=prefs.outputFolder){RefreshVideos();Status("Video save folder updated");}
    };
    return w;
 }
 class DialogOwner:System.Windows.Forms.IWin32Window {
    public IntPtr Handle{get;}
    public DialogOwner(Window w){Handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;}
 }
 void Settings()=>SettingsWindow().ShowDialog();
 void Cancel(){
    if(current!=null&&!current.HasExited){cancelled=true;current.Kill();Status("Stopping render");}
 }
 void Progress(string msg){
    if(!msg.StartsWith("@"))return;
    int split=msg.IndexOf('|');if(split<2||!int.TryParse(msg.Substring(1,split-1),out int value))return;
    if(value<0)error=msg.Substring(split+1);
    else{Bar.Value=value;Status(msg.Substring(split+1));}
 }
 async Task Render(){
    if(!File.Exists(audio)){Status("Choose a voice recording first.");Choose(false);if(!File.Exists(audio))return;}
    if(image!=""&&!File.Exists(image)){Alert("Choose an existing portrait or clear the image.");return;}
    if(!uint.TryParse(Box("seed").Text,out uint seed)){Alert("Enter a seed from 0 to 4294967295.");return;}
    var prompt=Box("prompt").Text.Trim();if(prompt==""){Alert("Describe your speaker and their movement.");return;}
    string file="Avatar "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff")+".mp4";
    string job=At("current-job.json");
    string py=At(@"ComfyUI_windows_portable\python_embeded\python.exe");
    string outputFolder;
    try{
        if(videos==At("Videos"))Directory.CreateDirectory(videos);
        outputFolder=CheckFolder(videos);
    }catch(Exception ex){Status("Check the video save folder in Settings.");Alert(ex.Message);return;}
    try{
        if(new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace<1073741824L)throw new IOException("Free at least 1 GB on the installation drive before rendering.");
        busy=true;cancelled=false;error="";
        B("example").IsEnabled=Get<Grid>("inputs").IsEnabled=false;
        B("generate").Content="Cancel render";Status("Preparing inputs");Bar.Value=0;
        File.WriteAllText(job,json.Serialize(new{image,audio,prompt,seed,width,height,preview=Selected("preview"),output=file,outputFolder}));
        watch.Restart();ticker.Start();
        int code=await Run(py,"-s -u "+Arg(At("render.py"))+" "+Arg(job),Root,At("render.log"),Progress);
        if(cancelled){Bar.Value=0;Status("Render cancelled");return;}
        if(code!=0||!File.Exists(Path.Combine(outputFolder,file)))throw new Exception(error==""?"The worker stopped. Check Settings → Render log.":error);
        latest=Path.Combine(outputFolder,file);B("play").IsEnabled=true;Bar.Value=100;
        Status("Saved  ·  "+file);
        if(prefs.autoPlay&&command.Length==0)Open(latest);
    }catch(Exception e){
        Status("Render failed. Open Settings → Render log.");
        if(command.Length==0)Alert(e.Message+"\n\nFor memory errors, close other GPU apps and select Compact.");
        else Environment.ExitCode=1;
    }finally{
        busy=false;ticker.Stop();watch.Stop();B("generate").Content="Create video";
        B("example").IsEnabled=Get<Grid>("inputs").IsEnabled=true;
        if(File.Exists(job))File.Delete(job);
    }
 }
}
