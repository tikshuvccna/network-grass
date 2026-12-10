#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

// The offline recorder reads the composited Game view, including IMGUI. The source stays
// at capture resolution through to the video encoder. Each frame is submitted exactly once.
internal sealed class NativeChapterMovie : IDisposable
{
    readonly RenderTexture target;
    readonly Queue<AsyncGPUReadbackRequest> pending = new Queue<AsyncGPUReadbackRequest>();
    readonly byte[] bytes;
    readonly Process process;
    readonly Stream input;
    readonly Task<string> errors;
    bool closed;
    public NativeChapterMovie(string directory, string encoder, int frameRate, bool flip)
    {
        int width=Screen.width,height=Screen.height;
        if (width < 1920 || height < 1080) throw new InvalidOperationException("Select a Full HD or larger Game view.");
        var file=Path.Combine(directory,"picture.mp4");
        string filter=flip ? "vflip," : "";
        // Set the range and colour matrix explicitly for consistent grey levels and HUD colours.
        string arguments=$"-nostdin -hide_banner -loglevel error -y -f rawvideo -pixel_format rgba -video_size {width}x{height} -framerate {frameRate} -i pipe:0 " +
            $"-vf {filter}scale=out_color_matrix=bt709:out_range=tv,format=yuv420p -an -c:v h264_nvenc -preset p5 -tune hq -rc vbr -cq 16 -b:v 42M -maxrate 72M -bufsize 100M -spatial-aq 1 -aq-strength 7 -g {2*frameRate} -colorspace bt709 -color_primaries bt709 -color_trc bt709 -movflags +faststart \"{file}\"";
        process=Process.Start(new ProcessStartInfo(encoder,arguments) {UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardError=true});
        input=process.StandardInput.BaseStream;
        errors=process.StandardError.ReadToEndAsync();
        target=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.Create();
        bytes=new byte[width*height*4];
    }

    public void Capture()
    {
        ScreenCapture.CaptureScreenshotIntoRenderTexture(target);
        pending.Enqueue(AsyncGPUReadback.Request(target,0,TextureFormat.RGBA32));
        while (pending.Count>0 && (pending.Peek().done || pending.Count>=3)) DrainFrame();
    }

    void DrainFrame()
    {
        var request=pending.Dequeue();
        if (!request.done) request.WaitForCompletion();
        if (request.hasError) throw new IOException("Could not read the composed Game view.");
        request.GetData<byte>().CopyTo(bytes);
        input.Write(bytes,0,bytes.Length);
    }

    public void Dispose()
    {
        if(closed)return;
        closed=true;
        try { while(pending.Count>0) DrainFrame(); }
        finally
        {
            input.Close();
            process.WaitForExit();
            int code=process.ExitCode;
            string message=errors.GetAwaiter().GetResult();
            process.Dispose();
            target.Release();
            UnityEngine.Object.Destroy(target);
            if(code!=0) throw new IOException("Video encoder exited with "+code+" "+message);
        }
    }
}
#endif
