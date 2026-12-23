using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text;

namespace EncodeLab.Core;

public record MediaDetails(long? FileBytes,long? VideoBps,int? Depth,string? Dar,string? Sar,string? Scan,
                            string? AudioCodec,int? Channels)
{
    public static MediaDetails Read(JsonElement video,JsonElement format,JsonElement[] streams)
    {
        static string? Value(JsonElement e,string key){
            if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty(key,out var v))return null;
            return v.ToString() is "" or "N/A" or "unknown" or "0:1" ? null:v.ToString();
        }
        static long? Number(JsonElement e,string k)=>long.TryParse(Value(e,k),out var n)&&n>0?n:null;
        var sound=streams.FirstOrDefault(e=>Value(e,"codec_type")=="audio");
        int? depth=(int?)Number(video,"bits_per_raw_sample");
        string fmt=Value(video,"pix_fmt")??"";
        if(depth==null){
            var m=Regex.Match(fmt,@"(?:p|p0|gray)(9|10|12|14|16)(?:le|be)$");
            if(m.Success)depth=int.Parse(m.Groups[1].Value);
            else if(Regex.IsMatch(fmt,@"^(?:yuva?j?\d+p|nv12|nv21|gray|rgb24|bgr24)$"))depth=8;
        }
        var bps=Number(video,"bit_rate");
        if(!bps.HasValue && video.TryGetProperty("tags",out var tags))bps=Number(tags,"BPS")??Number(tags,"BPS-eng");
        return new(Number(format,"size"),bps,depth,Value(video,"display_aspect_ratio"),Value(video,"sample_aspect_ratio"),
            Value(video,"field_order"),Value(sound,"codec_name"),(int?)Number(sound,"channels"));
    }
}

public static class Insights
{
    // Inclusive, linearly interpolated percentiles (type 7).
    public static (double? P1,double? P5) LowerTail(IEnumerable<double> values)
    {
        var a=values.Where(double.IsFinite).Order().ToArray();
        if(a.Length==0)return (null,null);
        double At(double p){
            double pos=p*(a.Length-1);int i=(int)pos;
            return a[i]+(pos-i)*(a[Math.Min(i+1,a.Length-1)]-a[i]);
        }
        return (At(.01),At(.05));
    }

    public static async Task<(double? P1,double? P5)> ReadTail(string file,CancellationToken token)
    {
        using var stream=File.OpenRead(file);
        using var json=await JsonDocument.ParseAsync(stream,cancellationToken:token).ConfigureAwait(false);
        if(!json.RootElement.TryGetProperty("frames",out var frames))return (null,null);
        return LowerTail(frames.EnumerateArray().Select(f=>f.TryGetProperty("metrics",out var m)&&
            m.TryGetProperty("vmaf",out var v)&&v.ValueKind==JsonValueKind.Number?v.GetDouble():double.NaN));
    }

    public static bool SameFootage(Entry a,Entry b)=>a.Full==b.Full && a.HdrMetrics==b.HdrMetrics && a.Clip==b.Clip && string.Equals(a.Source,b.Source,StringComparison.OrdinalIgnoreCase);
    public static double Size(Entry e,bool rate)=>rate?e.Bytes*.008/Math.Max(1,e.Clip.Length):e.MiB;
    public static Entry? Smallest(IEnumerable<Entry> data,string metric,double threshold)=>
        data.Where(e=>e.Bytes>0&&e.Metric(metric)>=threshold).OrderBy(e=>e.Bytes).ThenBy(e=>e.Seconds).FirstOrDefault();

    // Maximum normalized distance above the chord on the increasing frontier.
    public static Entry? Knee(IEnumerable<Entry> entries,string metric)
    {
        var front=new List<Entry>();
        double Q(Entry r)=>r.Metric(metric)??double.NaN;
        foreach(var row in entries.Where(r=>r.Bytes>0&&double.IsFinite(Q(r))).OrderBy(r=>r.Bytes).ThenByDescending(Q)){
            if(front.Count==0||Q(row)>Q(front[^1]))front.Add(row);
        }
        if(front.Count<4||front.Select(x=>x.Profile.Crf).Distinct().Count()<4)return null;
        var first=front[0];var last=front[^1];
        if(Q(last)-Q(first)<(metric=="SSIM"?.0005:.1))return null;
        double Gap(Entry r)=>(Q(r)-Q(first))/(Q(last)-Q(first))-(r.Bytes-first.Bytes)/(double)(last.Bytes-first.Bytes);
        var best=front.MaxBy(Gap)!;
        return Gap(best)>=.1?best:null;
    }

    public static string[] Fields(Entry r)
    {
        string N(double? n,string format)=>n?.ToString(format,CultureInfo.InvariantCulture)??"—";
        return [r.Source,r.Interval,r.Profile.Encoder,r.Profile.Preset,r.Setting,N(r.Scores?.Vmaf,"F2"),
            N(r.Scores?.P1,"F2"),N(r.Scores?.P5,"F2"),N(r.Scores?.Ssim,"F5"),N(r.Scores?.Psnr,"F2"),
            N(r.MiB,"F3"),N(r.Seconds,"F2"),r.Jobs.ToString(),r.Stamp,r.Build,r.FileName,r.SampleName,r.BuildVersion??"—",r.EncodeCommand??"—",
            N(r.Scores?.Ssim2,"F2"),N(r.Scores?.Ssim2P5,"F2"),N(r.Scores?.Ssim2P1,"F2")];
    }
    public static string Text(IEnumerable<Entry> ordered,IEnumerable<string> headers)
    {
        static string Safe(string? value)=>(value??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
        var result=new StringBuilder();
        result.AppendJoin('\t',headers.Select(Safe)).Append("\r\n");
        foreach(var row in ordered)result.AppendJoin('\t',Fields(row).Select(Safe)).Append("\r\n");
        return result.ToString();
    }
}
