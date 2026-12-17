param([switch]$StudioOnly)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$cs=(Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object LastWriteTime | Select-Object -Last 1).FullName
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs='mscorlib','System','System.Core','System.Net.Http','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.Xaml','Microsoft.CSharp','System.IO.Compression','System.IO.Compression.FileSystem','WPF\PresentationFramework','WPF\WindowsBase','WPF\PresentationCore','System.Xml','System.Runtime.Serialization' | ForEach-Object {"/r:$fx\$_.dll"}
$base='/nologo','/noconfig','/nostdlib','/target:winexe','/platform:x64','/optimize+','/win32manifest:app.manifest','/win32icon:cat.ico','/resource:theme.xaml,theme.xaml','Shared.cs'
dotnet $cs @refs @base '/out:LongCat Studio.exe' '/resource:studio.xaml,studio.xaml' '/resource:settings.xaml,settings.xaml' Studio.cs
if($LASTEXITCODE){throw 'Studio compilation failed'}
if($StudioOnly){return}
$bundle='LongCat Studio.exe','files.json','render.py','install.ps1','Guide.txt','sample.jpg','hello.wav','extensions'
Compress-Archive -Path $bundle -DestinationPath payload.zip -Force
dotnet $cs @refs @base '/out:LongCat-Avatar-1.6-Setup.exe' '/resource:payload.zip,payload.zip' '/resource:files.json,files.json' '/resource:setup.xaml,setup.xaml' Setup.cs
if($LASTEXITCODE){throw 'Setup compilation failed'}
