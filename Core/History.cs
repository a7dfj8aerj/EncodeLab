using System.Text.Json;
using System.Text.Json.Serialization;

namespace EncodeLab.Core;

public record Entry(string RunId,DateTime When,string Source,string Build,Clip Clip,Profile Profile,
                    string FileName,long Bytes,double Seconds,Quality? Scores,int Jobs,int PlannedClips=1,string? Scorer=null,string? RelativeSample=null,string? RelativeSource=null,string? BuildVersion=null,string? EncodeCommand=null,bool Full=false,AudioPlan? Audio=null,bool HdrMetrics=false)
{
    public double? Metric(string name)=>name switch {
        MetricOptions.Name=>Scores?.Ssim2,"SSIMULACRA2 P1"=>Scores?.Ssim2P1,"SSIMULACRA2 P5"=>Scores?.Ssim2P5,
        "VMAF P1"=>Scores?.P1,"VMAF P5"=>Scores?.P5,"SSIM"=>Scores?.Ssim,"PSNR"=>Scores?.Psnr,_=>Scores?.Vmaf};
    [JsonIgnore] public double MiB=>Bytes/1048576d;
    [JsonIgnore] public string Stamp=>When.ToString("yyyy-MM-dd HH:mm:ss");
    [JsonIgnore] public string SampleName=>Path.GetFileName(FileName);
    [JsonIgnore] public string FileLabel=>Path.GetFileName(Source);
    [JsonIgnore] public string Interval=>(HdrMetrics?"HDR · TM VMAF · ":"")+(Full?"Full · "+Clip.Length+"s":$"{Clip.Start}s + {Clip.Length}s");
    [JsonIgnore] public string Setting=>Profile.VideoMode=="Copy"?"—":Spec.For(Profile.Encoder)?.Mode is {Length:>0} mode ? mode+" "+Profile.Crf : "—";
}

public static class History
{
    static readonly JsonSerializerOptions Options=new(){
        NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals
    };
    public static void Append(string path,Entry e)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var root=Directory.GetParent(Path.GetDirectoryName(Path.GetFullPath(path))!)!.FullName;
        string? Relative(string file)=>Path.IsPathFullyQualified(file)&&file.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)?Path.GetRelativePath(root,file):null;
        e=e with{RelativeSample=Relative(e.FileName),RelativeSource=Relative(e.Source)};
        File.AppendAllText(path,JsonSerializer.Serialize(e,Options)+Environment.NewLine);
    }
    public static void UpdateScore(string path,Entry row){
        string temp=path+"."+Guid.NewGuid()+".tmp";
        bool found=false;
        IEnumerable<string> Replace(){
            foreach(var line in File.ReadLines(path)){
                Entry? item=null;
                try{item=JsonSerializer.Deserialize<Entry>(line,Options);}catch(JsonException){}
                if(item?.RunId==row.RunId && item.Full && item.When==row.When){
                    found=true;
                    yield return JsonSerializer.Serialize(item with{Scores=row.Scores,Scorer=row.Scorer},Options);
                }else yield return line;
            }
        }
        try{
            File.WriteAllLines(temp,Replace());
            if(!found)throw new IOException("LostHistory");
            File.Move(temp,path,true);
        }finally{File.Delete(temp);}
    }
    public static IEnumerable<Entry> Read(string path)
    {
        if(!File.Exists(path))yield break;
        foreach(string line in File.ReadLines(path))
        {
            Entry? item;
            try { item=JsonSerializer.Deserialize<Entry>(line,Options); }
            catch(JsonException){continue;}
            if(item is {Profile:not null,Source:not null,Clip:not null,Build:not null,FileName:not null,RunId:not null}){
                var root=Directory.GetParent(Path.GetDirectoryName(Path.GetFullPath(path))!)!.FullName;
                string Expand(string? relative,string original)=>relative!=null&&!Path.IsPathRooted(relative)&&!relative.Split('/','\\').Contains("..")?Path.Combine(root,relative):original;
                yield return item with{FileName=Expand(item.RelativeSample,item.FileName),Source=Expand(item.RelativeSource,item.Source)};
            }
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
