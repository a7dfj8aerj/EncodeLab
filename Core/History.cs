using System.Text.Json;
using System.Text.Json.Serialization;

namespace EncodeLab.Core;

public record Entry(string RunId,DateTime When,string Source,string Build,Clip Clip,Profile Profile,
                    string FileName,long Bytes,double Seconds,Quality? Scores,int Jobs,int PlannedClips=1,string? Scorer=null)
{
    public double? Metric(string name)=>name switch {
        "VMAF P1"=>Scores?.P1,"VMAF P5"=>Scores?.P5,"SSIM"=>Scores?.Ssim,"PSNR"=>Scores?.Psnr,_=>Scores?.Vmaf};
    [JsonIgnore] public double MiB=>Bytes/1048576d;
    [JsonIgnore] public string Stamp=>When.ToString("yyyy-MM-dd HH:mm:ss");
    [JsonIgnore] public string SampleName=>Path.GetFileName(FileName);
    [JsonIgnore] public string FileLabel=>Path.GetFileName(Source);
    [JsonIgnore] public string Interval=>$"{Clip.Start}s + {Clip.Length}s";
    [JsonIgnore] public string Setting=>Spec.For(Profile.Encoder)?.Mode is {Length:>0} mode ? mode+" "+Profile.Crf : "—";
}

public static class History
{
    static readonly JsonSerializerOptions Options=new(){
        NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals
    };
    public static void Append(string path,Entry e)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path,JsonSerializer.Serialize(e,Options)+Environment.NewLine);
    }
    public static IEnumerable<Entry> Read(string path)
    {
        if(!File.Exists(path))yield break;
        foreach(string line in File.ReadLines(path))
        {
            Entry? item;
            try { item=JsonSerializer.Deserialize<Entry>(line,Options); }
            catch(JsonException){continue;}
            if(item is {Profile:not null,Source:not null,Clip:not null,Build:not null,FileName:not null,RunId:not null})yield return item;
        }
    }

    // Compare complete combinations from the same run and identical clips only.
    public static Entry? Recommend(IEnumerable<Entry> rows,int expectedClips,string metric,double target)
    {
        var candidates = rows.ToArray();
        if (expectedClips < 1 || candidates.Select(r=>r.Clip).Distinct().Count()!=expectedClips) return null;
        return candidates.GroupBy(r=>r.Profile)
            .Where(g=>g.Count()==expectedClips && g.Select(r=>r.Clip).Distinct().Count()==expectedClips
                && g.All(r=>r.Bytes>0 && r.Metric(metric)>=target))
            .OrderBy(g=>g.Sum(r=>r.Bytes)).ThenBy(g=>g.Sum(r=>r.Seconds))
            .ThenBy(g=>g.Key.Encoder,StringComparer.Ordinal)
            .ThenBy(g=>g.Key.Preset,StringComparer.Ordinal).ThenBy(g=>g.Key.Crf)
            .ThenBy(g=>g.Key.Extra,StringComparer.Ordinal)
            .Select(g=>g.OrderBy(r=>r.Metric(metric)).ThenBy(r=>r.Clip.Start).ThenBy(r=>r.Clip.Length).First())
            .FirstOrDefault();
    }
}
