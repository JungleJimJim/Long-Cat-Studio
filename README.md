# Long Cat Studio for 16gb VRAM machines

Create talking portraits on a Windows PC using LongCat-Video-Avatar 1.6. Choose a picture, add a voice recording and describe the movement. Leave the picture blank to generate a character from the prompt.

**[Download the Windows installer](https://github.com/JungleJimJim/Long-Cat-Studio/releases/latest/download/LongCat-Avatar-1.6-Setup.exe)** · [Release notes](https://github.com/JungleJimJim/Long-Cat-Studio/releases/latest) · [User guide](Guide.txt)

![Long Cat Studio with the included fictional pilot and voice sample](docs/studio.png)

## Get started

1. Download the setup EXE above. Choose an installation folder and optional desktop and Start menu shortcuts. Allow **35 GB of free space** on a local NTFS drive, plus room for your videos. The first setup downloads about 23 GB from GitHub and Hugging Face and checks SHA-256 hashes.
2. Select **Try sample** and **Create video**. Compact mode previews the first 3.72 seconds or the length of the recording, whichever is shorter.
3. Choose your own portrait and recording. Start with one visible face and clear speech. When the preview looks right, select **Full recording**. Use only material you have permission to animate.
4. Use **Videos** to see your MP4 files. To change the destination, open **Settings → Video save folder → Browse**, then choose **Done**. Existing files stay in place.

## Hardware and runtime

Tested on Windows 11 x64 with an RTX 4080 SUPER (16 GB VRAM), 32 GB RAM and a recent NVIDIA driver. Other hardware may perform differently. Standard resolution approaches this card’s memory limit. Use Compact first and close other GPU workloads.

The installer provides a dedicated ComfyUI Portable 0.49.0 runtime with embedded Python, a W4A8 transformer, two LoRAs, Whisper, UMT5 and a Wan VAE. Rendering runs locally. No account or running web server is required. Video is encoded as H.264 with AAC audio at 25 fps.

## Updates

**Settings → Check for updates** compares the installed Studio version with the latest stable GitHub release. When a newer version is available, choose **View release**. Close Studio and run the new installer in the same folder to reuse verified model files. The app version and the Avatar model version are separate.

## Build from source

On Windows 11 with PowerShell 7, .NET Framework 4.8 and the .NET SDK installed, run `pwsh -File .\build.ps1` from the repository root. The build uses the SDK’s Roslyn compiler and Windows framework assemblies. It creates `LongCat Studio.exe` and `LongCat-Avatar-1.6-Setup.exe`. Run the setup EXE to provision the runtime. See [files.json](files.json) for the download manifest.

## Credits and license

Desktop app and installer by [Jungle Jim](https://junglejimjim.github.io/3D/). This independent project uses the [Meituan LongCat model](https://meigen-ai.github.io/LongCat-Video-Avatar-1.6-Page/) with [PedroMarinhoDev’s native ComfyUI nodes](https://github.com/PedroMarinhoDev/ComfyUI-LongCat-Avatar) and [ComfyUI](https://github.com/Comfy-Org/ComfyUI).

Studio is distributed under [GPL v3](LICENSE). See the [node notices](extensions/longcat/NOTICE) and [MIT license](extensions/longcat/LICENSE-MIT). Separately downloaded models and software retain their own licenses. The example uses a generated fictional character and synthetic speech.
