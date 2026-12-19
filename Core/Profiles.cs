using System.Globalization;
using System.Text.RegularExpressions;

namespace EncodeLab.Core;

public record Spec(string Mode, int Min, int Max, int Default, string[] Speeds, string Speed, bool Hardware=false)
{
    public static string[] Discover(string listing) =>
        Regex.Matches(listing,@"(?m)^\s*V[A-Z.]{5}\s+([a-zA-Z0-9_-]+)\s+")
        .Select(m=>m.Groups[1].Value).Distinct()
        .OrderBy(x=>x switch {"libsvtav1"=>0,"libx265"=>1,"libx264"=>2,"av1_nvenc"=>3,_=>For(x)!=null?4:5})
        .ThenBy(x=>x,StringComparer.Ordinal).ToArray();

    public static Spec? For(string encoder,string help="")
    {
        string[] Range(string flag,int max)
        {
            var m=Regex.Match(help,@"(?m)^\s*-"+flag+@"\s+.*?\(from -?\d+ to (\d+)\)");
            if(m.Success && int.TryParse(m.Groups[1].Value,out int limit)) max=Math.Min(limit,max);
            return Enumerable.Range(0,max+1).Select(i=>i.ToString(CultureInfo.InvariantCulture)).ToArray();
        }
        string[] x26=["ultrafast","superfast","veryfast","faster","fast","medium","slow","slower","veryslow"];
        string[] hw=["p1","p2","p3","p4","p5","p6","p7"];
        if(help.Length>0 && encoder.EndsWith("_nvenc"))
            hw=hw.Where(p=>Regex.IsMatch(help,@"(?m)^\s+"+p+@"\s+")).ToArray();
        Spec? spec=encoder switch{
            "libx264" or "libx265"=>new("CRF",0,51,encoder=="libx264"?20:24,x26,"slow"),
            "libsvtav1"=>new("CRF",0,63,27,Range("preset",13),"4"),
            "libaom-av1"=>new("CRF",0,63,30,Range("cpu-used",8),"5"),
            "libvpx-vp9"=>new("CRF",0,63,30,Range("cpu-used",5),"3"),
            "librav1e"=>new("QP",0,255,100,Range("speed",10),"6"),
            "ffv1"=>new("",0,0,0,["—"],"—"),
            "prores_ks"=>new("",0,0,0,["proxy","lt","standard","hq"],"hq"),
            "av1_nvenc" or "hevc_nvenc" or "h264_nvenc" when hw.Length>0=>new("CQ",1,encoder=="av1_nvenc"?63:51,24,hw,"p5",true),
            "av1_qsv" or "hevc_qsv" or "h264_qsv"=>new("ICQ",1,51,24,x26[2..^1],"medium",true),
            "av1_amf" or "hevc_amf" or "h264_amf"=>new("QP",1,51,24,["speed","balanced","quality"],"balanced",true),
            _=>null
        };
        if(spec!=null && !spec.Speeds.Contains(spec.Speed))spec=spec with {Speed=spec.Speeds.Last()};
        return spec==null?null:Advanced.Refine(encoder,spec,help);
    }

    // Some SVT builds advertise 12 and 13 while mapping them to preset 11.
    // Check the installed binary just once when its profile list is loaded.
    public static async Task<Spec> CheckAliases(Tools tools,Spec spec,CancellationToken token)
    {
        var speeds=spec.Speeds.ToList();
        foreach(var v in new[]{"12","13"}.Where(spec.Speeds.Contains))
        {
            try{
                string log=await Engine.Run(tools.FFmpeg,["-v","warning","-nostdin","-f","lavfi","-i","color=size=256x144:rate=25",
                    "-frames:v","1","-c:v","libsvtav1","-preset",v,"-crf","27","-f","null","-"],token);
                var match=Regex.Match(log,@"Preset M?"+v+@" is mapped to M?(\d+)",RegexOptions.IgnoreCase);
                if(match.Success&&match.Groups[1].Value!=v)speeds.Remove(v);
            }catch(IOException){ /* Synthetic input may be unavailable in a custom build. */ }
        }
        return spec with {Speeds=speeds.ToArray()};
    }

    public static string[] Arguments(Profile p)
    {
        var s=For(p.Encoder);
        if(s==null || !s.Speeds.Contains(p.Preset) || p.Crf<s.Min || p.Crf>s.Max)
            throw new ArgumentException("InvalidProfile");
        string q=p.Crf.ToString(CultureInfo.InvariantCulture),v=p.Preset;
        string[] opts=p.Encoder switch{
            "libaom-av1" or "libvpx-vp9"=>["-cpu-used",v,"-b:v","0","-crf",q],
            "librav1e"=>["-speed",v,"-qp",q],
            "ffv1"=>["-level:v","3"],
            "prores_ks"=>["-profile:v",v,"-pix_fmt","yuv422p10le"],
            _ when s.Mode=="CQ"=>["-preset",v,"-rc","vbr","-cq",q,"-b:v","0"],
            _ when s.Mode=="ICQ"=>["-preset",v,"-global_quality",q,"-b:v","0"],
            _ when s.Hardware=>["-quality",v,"-rc","cqp","-qp_i",q,"-qp_p",q],
            _=>["-preset",v,"-crf",q]
        };
        return ["-c:v",p.Encoder,..opts,..Advanced.Parse(p.Extra)];
    }

    public static async Task CheckHardware(Tools tools,Profile p,CancellationToken token,IProgress<string>? log)
    {
        if(For(p.Encoder)?.Hardware!=true)return;
        string[] args=["-v","error","-nostdin","-f","lavfi","-i","color=size=640x360:rate=25",
            "-frames:v","3",..Arguments(p),"-f","null","-"];
        await Engine.Run(tools.FFmpeg,args,token,log);
    }
}

public static class Plan
{
    public static string Filename(string source,Profile p,Clip? c=null)
    {
        if(p.VideoMode=="Copy")return Path.GetFileNameWithoutExtension(source)+"_copy.mkv";
        var spec=Spec.For(p.Encoder)??throw new InvalidDataException("InvalidProfile");
        string speed=p.Preset=="—"?"":p.Encoder=="prores_ks"?"_profile"+p.Preset:"_preset"+p.Preset;
        string quality=spec.Mode==""?"":"_"+spec.Mode.ToLowerInvariant()+p.Crf;
        string sample=c==null?"":$"_sample_{c.Start}s_{c.Length}s";
        return $"{Path.GetFileNameWithoutExtension(source)}_{p.Encoder}{speed}{quality}{(p.VideoMode=="Auto"?"":"_"+p.VideoMode)}{sample}.mkv";
    }

    public static string[] Values(string text)=>text.Split([',',' ',';'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
    public static Profile[] Matrix(string codec,Spec spec,string presets,string values)
    {
        var speeds=Values(presets);
        var qs=spec.Mode==""?[0]:Values(values).Select(x=>int.TryParse(x,out int q)?q:-1).Distinct().ToArray();
        if(speeds.Length==0||qs.Length==0||speeds.Any(x=>!spec.Speeds.Contains(x))||qs.Any(q=>q<spec.Min||q>spec.Max))
            throw new ArgumentException("InvalidProfile");
        return (from speed in speeds from q in qs select new Profile(codec,speed,q)).ToArray();
    }

    public static Clip[] Intervals(Source source,string starts,int length)
    {
        int[] times=Values(starts).Select(t=>int.TryParse(t,out int n)?n:-1).Distinct().ToArray();
        if(times.Length==0||length<1||length>120||times.Any(t=>t<0||source.Seconds>0 && t>=source.Seconds))
            throw new ArgumentException("Range");
        return times.Select(t=>new Clip(t,source.Seconds>0?Math.Min(length,(int)Math.Ceiling(source.Seconds-t)):length)).ToArray();
    }
}
