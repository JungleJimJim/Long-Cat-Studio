"""LongCat Studio local worker. One isolated process per job, no HTTP server."""
import os, sys, json, time, gc, traceback, errno, shutil, tempfile
from pathlib import Path
ROOT = Path(__file__).resolve().parent
CORE = ROOT / 'ComfyUI_windows_portable' / 'ComfyUI'
os.chdir(CORE)
sys.path[:0] = [str(CORE), str(ROOT / 'extensions')]
os.environ.update(HF_HUB_OFFLINE='1',TRANSFORMERS_OFFLINE='1',HF_HUB_DISABLE_TELEMETRY='1',DO_NOT_TRACK='1')
job = json.load(open(sys.argv[1], encoding='utf-8-sig')) if len(sys.argv)>1 else None
sys.argv = [str(CORE/'main.py'),'--disable-all-custom-nodes','--offline','--reserve-vram','1.5','--disable-pinned-memory']
def report(n, msg):
    print(f'@{n}|{msg}', flush=True)

def publish(source, destination):
    # Windows rename is atomic on the same volume and refuses to replace a file.
    try:
        source.rename(destination)
        return
    except OSError as exc:
        if exc.errno != errno.EXDEV and getattr(exc, 'winerror', None) != 17:
            raise
    with tempfile.NamedTemporaryFile(dir=destination.parent, prefix='.longcat-', suffix='.part', delete=False) as tmp:
        partial=Path(tmp.name)
    try:
        shutil.copyfile(source, partial)
        partial.rename(destination)
    finally:
        partial.unlink(missing_ok=True)
    source.unlink()

def run():
    report(2,'Starting CUDA')
    import main, torch, av, nodes, folder_paths, numpy as np
    from PIL import Image, ImageOps
    from comfy_extras.nodes_audio_encoder import AudioEncoderLoader
    from longcat.nodes import LongCatAvatarModelLoader, LongCatAvatarAudioEncode, LongCatAvatarVideo
    import comfy.model_management as mm
    import comfy.utils as utils
    assert torch.cuda.is_available(), 'CUDA unavailable. Check your NVIDIA driver.'
    name=torch.cuda.get_device_name()
    print(name, torch.__version__, torch.version.cuda, flush=True)
    if not job:
        torch.ones((16,16), device='cuda').sum().item()
        print('READY', name, flush=True)
        return
    folder=Path(job.get('outputFolder') or ROOT/'Videos')
    if folder==ROOT/'Videos': folder.mkdir(exist_ok=True)
    destination=folder/job['output']
    if not folder.is_absolute() or not folder.is_dir() or destination.parent!=folder or destination.suffix!='.mp4' or ':' in job['output']:
        raise ValueError('Check the video save folder in Settings.')
    folder_paths.set_temp_directory(str(ROOT/'scratch'))
    files=[f['name'].split('/',1)[-1].replace('/',os.sep) for f in json.loads((ROOT/'files.json').read_text(encoding='utf-8-sig'))]
    _,whisper,dit,dmd,opsd,umt,vae_name=files
    preview=job['preview']
    width,height=job['width'],job['height']
    picture=None
    if job.get('image'):
        with Image.open(job['image']) as pic:
            rgb=ImageOps.exif_transpose(pic).convert('RGB')
            picture=torch.from_numpy(np.array(rgb,dtype=np.float32)/255.)[None]
    report(5,'Reading voice recording')
    audio_path=Path(job['audio']).resolve(strict=True)
    chunks=[]
    with av.open(str(audio_path), options={'protocol_whitelist':'file'}) as inp:
        resampler=av.AudioResampler(format='fltp',layout='mono',rate=48000)
        n=0
        for frame in inp.decode(audio=0):
            for chunk in resampler.resample(frame):
                chunks.append(chunk.to_ndarray())
                n+=chunk.samples
            if preview and n>=178560: break
        for chunk in resampler.resample(None): chunks.append(chunk.to_ndarray())
    if not chunks: raise ValueError('No decodable speech in this recording.')
    wave=np.concatenate(chunks,axis=1)
    if preview: wave=wave[:,:178560]
    if wave.shape[1]<4800: raise ValueError('Choose a longer recording.')
    audio={'waveform':torch.from_numpy(wave)[None],'sample_rate':48000}
    def clear():
        mm.unload_all_models()
        gc.collect()
        mm.soft_empty_cache()
    with torch.inference_mode():
        report(8,'Encoding speech with Whisper')
        encoder=AudioEncoderLoader.execute(whisper)[0]
        features=LongCatAvatarAudioEncode.execute(encoder,audio)[0]
        del encoder
        clear()
        report(13,'Encoding the scene description')
        clip=nodes.CLIPLoader().load_clip(umt,'wan')[0]
        positive=nodes.CLIPTextEncode().encode(clip,job['prompt'])[0]
        del clip
        clear()
        report(20,'Loading LongCat Avatar 1.6')
        vae=nodes.VAELoader().load_vae(vae_name)[0]
        model=LongCatAvatarModelLoader.execute(dit)[0]
        def progress(value,total,*args,**kwargs):
            if total>0 and total==8*features['segments']:
                report(24+int(70*value/total),f'Rendering step {value} of {total}' if value<total else 'Decoding frames')
        utils.set_progress_bar_global_hook(progress)
        report(24,'Starting the first segment')
        video=LongCatAvatarVideo.execute(model,positive,vae,features,audio,dmd,opsd,int(job['seed']),width,height,
                                         1 if preview else 0,'euler',4,1.0,10,'h264 nvenc',picture)[0]
        report(97,'Checking video and audio')
        source=Path(video.get_stream_source())
        with av.open(str(source)) as mp4:
            assert mp4.streams.video and mp4.streams.audio and mp4.streams.video[0].frames>0,'Missing video or audio'
            assert next(mp4.decode(video=0)).width==width
        try:
            publish(source,destination)
        except OSError as exc:
            raise OSError(f'Could not finish saving. Check the rendered file at {source}. {exc}') from exc
        print('Peak CUDA allocated (GiB)',round(torch.cuda.max_memory_allocated()/2**30,2))
        report(100,'Video saved')
if __name__=='__main__':
    try: run()
    except Exception as e:
        traceback.print_exc()
        report(-1,str(e).splitlines()[0][:240] if str(e) else type(e).__name__)
        sys.exit(1)
