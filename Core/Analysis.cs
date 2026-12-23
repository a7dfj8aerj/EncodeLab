using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace EncodeLab.Core;
public record PointScore(double Time,double Score);
public static class Analysis
{
    // On-demand frame timeline for a saved sample.
    public static async Task<PointScore[]> Curve(Tools tools,Entry r,string metric,CancellationToken token,IProgress<string>? log=null,QualityProgress? progress=null)
    {
        if(metric==MetricOptions.Name){
            var source=await HdrTags.Probe(tools,r.Source,token,log);
            if(r.HdrMetrics||source.Hdr)throw new InvalidDataException("Ssim2Sdr");
            await Engine.Score(tools,source,r.Clip,r.FileName,token,log,progress,new(false,false,false,true));
            return FrameCache.Read(tools,r,metric)??throw new InvalidDataException("Metric");
        }
        var filter=metric switch{
            "VMAF" when tools.Vmaf=>"libvmaf=shortest=1:log_fmt=json:log_path=curve.json",
            "SSIM"=>"ssim=shortest=1:stats_file=curve.txt",
            "PSNR"=>"psnr=shortest=1:stats_file=curve.txt",
            _=>throw new ArgumentException("NoVmaf")};
        string graph="[0:V:0]settb=1/25,setpts=N[a];[1:V:0]settb=1/25,setpts=N[b];[a][b]"+filter+"[result]";
        if(r.HdrMetrics&&metric=="VMAF")graph=graph.Replace("setpts=N","setpts=N,"+HdrTags.Tone);
        var dir=Directory.CreateTempSubdirectory("EncodeLab-");
        try
        {
            var times=await Engine.Run(tools.FFprobe,["-v","error","-select_streams","V:0","-show_frames","-show_entries","frame=best_effort_timestamp_time","-of","json",r.FileName],token).ConfigureAwait(false);
            using var stamps=JsonDocument.Parse(times);
            var ts=stamps.RootElement.GetProperty("frames").EnumerateArray().Select(f=>double.Parse(f.GetProperty("best_effort_timestamp_time").GetString()!,CultureInfo.InvariantCulture)).ToArray();
            progress?.SetTimeline(ts);
            await Engine.Run(tools.FFmpeg,["-v","error","-nostdin","-nostats",
                ..(progress==null?Array.Empty<string>():new[]{"-progress","pipe:1"}),
                "-i",r.FileName,..Engine.ClipInput(r.Clip),"-i",r.Source,"-filter_complex",graph,"-map","[result]","-f","null","-"],
                token,log,progress==null?null:progress.Accept,folder:dir.FullName).ConfigureAwait(false);
            double[] values;
            if(metric=="VMAF"){
                using var json=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(dir.FullName,"curve.json"),token));
                values=json.RootElement.GetProperty("frames").EnumerateArray().Select(f=>f.GetProperty("metrics").GetProperty("vmaf").GetDouble()).ToArray();
            }else{
                var pattern=new Regex((metric=="SSIM"?"All:":"psnr_avg:")+@"\s*(inf|-?[0-9.]+)");
                values=File.ReadLines(Path.Combine(dir.FullName,"curve.txt")).Select(line=>pattern.Match(line).Groups[1].Value)
                    .Select(v=>v=="inf"?double.PositiveInfinity:double.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            }
            if(values.Length==0||values.Length>ts.Length)throw new InvalidDataException("Metric");
            return values.Select((v,i)=>new PointScore(r.Clip.Start+ts[i]-ts[0],v)).ToArray();
        }finally{dir.Delete(true);}
    }
}

public sealed record Candidate(Tools Tools,Profile Profile,int Min,int Max)
{
    public string Label=>$"{Profile.Encoder}  /  {Profile.Preset}  /  {Spec.For(Profile.Encoder)?.Mode} {Min}–{Max}  {Profile.Extra}    {Tools.FFmpeg}";
}
public record MatchResult(Profile Settings,double Minimum,double Mean,double MiB,double Seconds,Entry Weakest);

public static class Matcher
{
    // Search integer quality settings using a decreasing-quality assumption, then
    // choose by measured minimum. Never accept a missing score or an incomplete job.
    public static async Task<MatchResult?> Find(Candidate candidate,Clip[] clips,string metric,double floor,
        Func<Profile,Clip,Task<Entry>> encode,CancellationToken token)
    {
        int lo=candidate.Min,hi=candidate.Max;
        var trials=new List<MatchResult>();
        while(lo<=hi)
        {
            token.ThrowIfCancellationRequested();
            int q=lo+(hi-lo)/2;
            var p=candidate.Profile with {Crf=q};
            var samples=new List<Entry>();
            foreach(var clip in clips){
                var row=await encode(p,clip);
                if(row.Metric(metric)==null)throw new InvalidDataException("Metric");
                samples.Add(row);
            }
            var weakest=samples.MinBy(x=>x.Metric(metric))!;
            double minimum=weakest.Metric(metric)!.Value;
            if(minimum>=floor){
                trials.Add(new(p,minimum,samples.Average(x=>x.Metric(metric)!.Value),samples.Sum(x=>x.MiB),samples.Sum(x=>x.Seconds),weakest));
                lo=q+1;
            }else hi=q-1;
        }
        return trials.OrderBy(x=>x.Minimum-floor).ThenBy(x=>x.MiB).FirstOrDefault();
    }
}
