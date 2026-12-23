using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EncodeLab.Core;

public record Source(string Path, double Seconds, string Codec, int Width, int Height,
                     string PixelFormat, string Rate, string Transfer, int Audio, int Subs,long? Frames=null,HdrTags? Tags=null,bool Verified=false,MediaDetails? Info=null,string[]? AudioTracks=null)
{
    public bool Hdr => Transfer is "smpte2084" or "arib-std-b67" || Tags?.Dynamic==true || Tags?.Master!=null || Tags?.Light!=null;
    public bool HdrReady=>Verified && (Transfer is "smpte2084" or "arib-std-b67") && PixelFormat=="yuv420p10le" && Tags?.Supported==true;
    public bool CanMeasure => !Hdr && PixelFormat is "yuv420p" or "yuv420p10le";
}
public record Profile(string Encoder, string Preset, int Crf,string Extra="",string VideoMode="Auto");
public record Clip(int Start, int Length);
public record Quality(double? Vmaf, double? Ssim, double? Psnr,double? P1=null,double? P5=null,double? Ssim2=null,double? Ssim2P1=null,double? Ssim2P5=null);
public record Tools(string FFmpeg, string FFprobe, string[] Encoders, bool Vmaf){ public string? Version {get;init;} public string[] AudioEncoders {get;init;}=[]; }

public static class Engine
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static string[] ProbeArgs(string path) =>
        ["-v","error","-show_streams","-show_format","-of","json",path];
    public static Source Parse(string path,string json)
    {
        using var data = JsonDocument.Parse(json);
        var root = data.RootElement;
        var streams = root.GetProperty("streams").EnumerateArray().ToArray();
        static string Field(JsonElement el, string key) => el.TryGetProperty(key,out var v) ? v.ToString() : "—";
        int Count(string type) => streams.Count(x => Field(x,"codec_type")==type);
        var video = streams.FirstOrDefault(x => Field(x,"codec_type")=="video" &&
            (!x.TryGetProperty("disposition",out var d) || Field(d,"attached_pic")!="1"));
        if(video.ValueKind==JsonValueKind.Undefined) throw new InvalidDataException("NoVideo");
        string V(string key) => Field(video,key);
        double.TryParse(Field(root.GetProperty("format"),"duration"),NumberStyles.Float,Inv,out var duration);
        return new(path, double.IsFinite(duration) && duration>0 ? duration : 0, V("codec_name"),
            video.GetProperty("width").GetInt32(),video.GetProperty("height").GetInt32(),
            V("pix_fmt"),V("avg_frame_rate"),V("color_transfer"),Count("audio"),Count("subtitle"),
            long.TryParse(V("nb_frames"),out long frames)&&frames>0 ? frames : null,HdrTags.Read(video),false,MediaDetails.Read(video,root.GetProperty("format"),streams),
            streams.Where(s=>Field(s,"codec_type")=="audio").Select(s=>
                $"{Field(s,"index")} · {Field(s,"codec_name")} · {Field(s,"channel_layout")} · {Field(s,"sample_rate")} Hz · "+
                (s.TryGetProperty("tags",out var tag)?Field(tag,"language"):"—")).ToArray());
    }

    // Trim before encoder time-base rounding. An output -t can drop the last
    // picture at fractional rates even with passthrough frame timing.
    internal static string[] ClipInput(Clip clip) =>
        ["-ss",clip.Start.ToString(Inv),"-t",clip.Length.ToString(Inv)];

    public static string[] EncodeArgs(Source input,Profile profile,Clip? clip,string output,AudioPlan? audio=null)
    {
        List<string> args = ["-hide_banner","-nostdin","-n","-loglevel","warning","-progress","pipe:1","-nostats"];
        if(clip!=null) args.AddRange(ClipInput(clip));
        args.AddRange(["-i",input.Path,"-map","0:V:0"]);
        if(audio?.Tracks is {} tracks && tracks.Length!=input.Audio)throw new InvalidDataException("SourceChanged");
        if(clip!=null) {
            args.AddRange(["-map_chapters","-1"]);
            if(audio!=null)args.AddRange(["-ss","0",..audio.Arguments()]);
        }
        else args.AddRange(["-map","0:s?","-map","0:t?",..(audio??new AudioPlan()).Arguments(),"-c:s","copy","-c:t","copy","-map_chapters","0"]);
        if(profile.VideoMode=="Copy"){
            if(!input.Hdr||clip!=null)throw new InvalidDataException("Hdr");
            return [..args,"-c:v","copy","-f","matroska",output];
        }
        if(profile.VideoMode=="Reference" && clip==null)throw new InvalidDataException("Hdr");
        if(profile.VideoMode=="Base" || profile.VideoMode=="Reference" && HdrTags.CanExtract(input))args.InsertRange(args.IndexOf("-i"),["-c:v","hevc"]);
        args.AddRange(Spec.Arguments(profile));
        args.AddRange(HdrTags.Args(input,profile));
        args.AddRange(["-fps_mode","passthrough","-f","matroska",output]);
        return args.ToArray();
    }

    // Keep both sides video-only. Pass single-stream files through unchanged.
    public static async Task<string> ComparisonSample(Tools tools,string sample,string temporary,
        CancellationToken token,IProgress<string>? log=null)
    {
        var streams=await Run(tools.FFprobe,["-v","error","-show_entries","stream=codec_type",
            "-of","default=nw=1:nk=1",sample],token,log);
        if(streams.Trim()=="video")return sample;
        await Run(tools.FFmpeg,["-v","error","-nostdin","-n","-i",sample,"-map","0:V:0",
            "-map_chapters","-1","-c:v","copy","-f","matroska",temporary],token,log);
        return temporary;
    }

    public static async Task<long> VideoBytes(Tools tools,string file,CancellationToken token){
        long bytes=0;
        await Run(tools.FFprobe,["-v","error","-select_streams","V:0","-show_entries","packet=size","-of","csv=p=0",file],
            token,progress:line=>{if(long.TryParse(line.Split(',')[0],out long n))bytes+=n;});
        return bytes>0?bytes:throw new InvalidDataException("Empty");
    }
    public static string Command(string exe,IEnumerable<string> args) =>
        string.Join(" ",args.Prepend(exe).Select(x=>"\""+x+"\""));

    public static async Task<string> Run(string exe,string[] args, CancellationToken token,
        IProgress<string>? log=null, Action<string>? progress=null,string? folder=null)
    {
        token.ThrowIfCancellationRequested();
        log?.Report(Command(exe,args));
        var info = new ProcessStartInfo(exe) {UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardError=true,RedirectStandardOutput=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        if(folder!=null)info.WorkingDirectory=folder;
        foreach(var a in args) info.ArgumentList.Add(a);
        using var child = Process.Start(info) ?? throw new InvalidOperationException();
        using var stop = token.Register(() => {
            try { if(!child.HasExited) child.Kill(true); }
            catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        });
        async Task<string> Drain(StreamReader reader,Action<string>? callback)
        {
            var buffer = new StringBuilder();
            while(await reader.ReadLineAsync().ConfigureAwait(false) is {} line)
            {
                callback?.Invoke(line);
                if(callback==null) buffer.AppendLine(line);
                if(buffer.Length>4000000) buffer.Remove(0,1000000);
            }
            return buffer.ToString();
        }
        var err=Drain(child.StandardError,null);
        var stdout=Drain(child.StandardOutput,progress);
        await Task.WhenAll(child.WaitForExitAsync(),stdout,err).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if(err.Result.Length>0) log?.Report(err.Result.Length>5000 ? err.Result[^5000..] : err.Result);
        if(child.ExitCode!=0) throw new IOException(Path.GetFileName(exe)+" ("+child.ExitCode+") "+err.Result.Trim());
        return args.Contains("-show_streams") || args.Contains("-show_frames") ? stdout.Result : stdout.Result+err.Result;
    }

    public static async Task<Tools> Inspect(string ff,string probe,CancellationToken token)
    {
        await Run(probe,["-version"],token);
        var version=(await Run(ff,["-version"],token)).Split('\n')[0].Split(" Copyright")[0].Trim();
        var codecs=await Run(ff,["-hide_banner","-encoders"],token);
        var filters=await Run(ff,["-hide_banner","-filters"],token);
        return new(ff,probe,Spec.Discover(codecs),
            Regex.IsMatch(filters,@"\blibvmaf\b")) { Version=version,AudioEncoders=Regex.Matches(codecs,@"(?m)^ *A[.A-Z]{5} +([a-zA-Z0-9_]+)").Select(m=>m.Groups[1].Value).Distinct().ToArray() };
    }

    public static async Task Encode(Tools tools,Source src,Profile profile,Clip? clip,string target,
        CancellationToken token,IProgress<string>? log=null,Telemetry? telemetry=null,AudioPlan? audio=null,Action<string>? capture=null)
    {
        if(File.Exists(target) || Path.GetFullPath(target).Equals(Path.GetFullPath(src.Path),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Exists");
        var partial=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(target))!,Guid.NewGuid()+".partial.mkv");
        try
        {
            var args=EncodeArgs(src,profile,clip,partial,audio);
            capture?.Invoke(Command(tools.FFmpeg,args));
            await Run(tools.FFmpeg,args,token,log,
                telemetry==null ? null : telemetry.Accept);
            token.ThrowIfCancellationRequested();
            if(new FileInfo(partial).Length==0) throw new InvalidDataException("Empty");
            if(src.Hdr)HdrTags.CheckOutput(src,await HdrTags.Probe(tools,partial,token,log),profile);
            token.ThrowIfCancellationRequested();
            File.Move(partial,target,false);
        }
        finally { File.Delete(partial); }
    }

    // Compare the decoded frames in display order. A common synthetic timebase
    // prevents the Matroska millisecond rounding from shifting matches.
    public static async Task<Quality> Score(Tools tools,Source src,Clip clip,string sample,
        CancellationToken token,IProgress<string>? log=null,QualityProgress? progress=null,MetricOptions? metrics=null)
    {
        if(!src.CanMeasure&&!src.HdrReady&&!HdrTags.CanExtract(src)) throw new InvalidDataException("Unsupported");
        var options=(metrics??new MetricOptions()).Supported(tools,src.Hdr);
        if(!options.Any)throw new InvalidDataException("NoScores");
        string[] names=[..(options.Ssim?new[]{"ssim"}:[]),..(options.Psnr?new[]{"psnr"}:[]),..(options.Vmaf?new[]{"libvmaf"}:[])];
        var outputs=options.Ssim2?names.Append("rgb").ToArray():names;
        string Split(int stream,string key) =>
            $"[{stream}:V:0]settb=1/25,setpts=N,split={outputs.Length}"+
            string.Concat(outputs.Select(n=>"["+key+n+"]"));
        var filters=new List<string>{Split(0,"a"),Split(1,"b")};
        foreach(var n in names){
            var inputs=$"[a{n}][b{n}]";
            if(src.Hdr && n=="libvmaf"){
                filters.Add($"[alibvmaf]{HdrTags.Tone}[atone]");
                filters.Add($"[blibvmaf]{HdrTags.Tone}[btone]");
                inputs="[atone][btone]";
            }
            var stats=n=="libvmaf"?"log_fmt=json:log_path=scores.json":"stats_file="+n+".txt";
            filters.Add($"{inputs}{n}=shortest=1:{stats}[{n}]");
        }
        if(options.Ssim2){
            if(!MetricOptions.Available)throw new InvalidDataException("NeedSsim2");
            // Convert each side separately before stacking, with the reference first.
            filters.Add("[brgb]format=rgb48be[original]");
            filters.Add("[argb]format=rgb48be[encoded]");
            filters.Add("[original][encoded]vstack=shortest=1[pair]");
        }
        List<string> args=["-hide_banner","-nostdin","-nostats","-i",sample,..ClipInput(clip),"-i",src.Path,"-filter_complex",string.Join(";",filters)];
        if(progress!=null&&!options.Ssim2)args.InsertRange(1,["-progress","pipe:1"]);
        foreach(string n in names)args.AddRange(["-map","["+n+"]"]);
        if(names.Length>0)args.AddRange(["-f","null","-"]);
        if(options.Ssim2)args.AddRange(["-map","[pair]","-fps_mode","passthrough","-c:v","ppm","-pix_fmt","rgb48be","-f","image2pipe","pipe:1"]);
        var values=new List<double>();
        void ReadFrame(string line){
            if(!double.TryParse(line,NumberStyles.Float,Inv,out double value)||!double.IsFinite(value))value=double.NaN;
            values.Add(value);
            progress?.Accept("frame="+values.Count);
            progress?.Accept("progress=continue");
        }
        string result;
        (double? P1,double? P5) tail=(null,null);
        var dir=Directory.CreateTempSubdirectory("EncodeLab-score-");
        try{
            if(options.Ssim2){
                result=await Run(MetricOptions.Helper,[tools.FFmpeg,..args],token,log,ReadFrame,dir.FullName).ConfigureAwait(false);
                if(values.Count==0||values.Any(v=>!double.IsFinite(v)))throw new InvalidDataException("Metric");
                progress?.Accept("frame="+values.Count);
                progress?.Accept("progress=end");
            }else result=await Run(tools.FFmpeg,args.ToArray(),token,log,progress==null?null:progress.Accept,folder:dir.FullName).ConfigureAwait(false);
            try{await FrameCache.Capture(tools,src.Path,sample,clip,dir!.FullName,token,options,values).ConfigureAwait(false);}
            catch(Exception error) when(error is not OperationCanceledException){log?.Report(error.Message);}
            if(options.Vmaf){
                try{tail=await Insights.ReadTail(Path.Combine(dir.FullName,"scores.json"),token).ConfigureAwait(false);}
                catch(Exception ex) when(ex is IOException or JsonException){log?.Report(ex.Message);}
            }
        }finally{dir.Delete(true);}
        double Read(string label)
        {
            var match=Regex.Match(result,Regex.Escape(label)+@"\s*(inf|[0-9.]+)");
            if(!match.Success) throw new InvalidDataException("Metric");
            return match.Groups[1].Value=="inf" ? double.PositiveInfinity : double.Parse(match.Groups[1].Value,Inv);
        }
        var lower=Insights.LowerTail(values);
        return new(options.Vmaf?Read("VMAF score:"):null,options.Ssim?Read("All:"):null,options.Psnr?Read("average:"):null,
            tail.P1,tail.P5,values.Count>0?values.Average():null,lower.P1,lower.P5);
    }
}
