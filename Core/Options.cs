using System.Text.RegularExpressions;
using System.Globalization;

namespace EncodeLab.Core;

public sealed record OptionDef(string Name,int? Min,int? Max,string[] Choices,string Help);
public static class Advanced
{
    static readonly HashSet<string> Keys=new(StringComparer.Ordinal) {
        "g","bf","threads","pix_fmt","tune","aq-mode","aq-strength","aq_mode","aq_strength",
        "row-mt","tile-columns","tile-rows","tiles","lag-in-frames","rc-lookahead","look_ahead",
        "spatial-aq","temporal-aq","spatial_aq","temporal_aq","multipass","b_ref_mode","weighted_pred",
        "forced-idr","forced_idr","low_power","async_depth","tile_cols","tile_rows","film-grain",
        "svtav1-params","x265-params","x264-params","rav1e-params","slices","slicecrc","coder","context",
        "cpu-used","speed","preset","crf","cq","qp","quality","qp_i","qp_p"
    };
    static readonly HashSet<string> Managed=["cpu-used","speed","preset","crf","cq","qp","quality","qp_i","qp_p"];
    static readonly HashSet<string> Native=["film-grain","film-grain-denoise","enable-tf","enable-qm","qm-min","qm-max",
        "tune","scd","keyint","min-keyint","aq-mode","aq-strength","rc-lookahead","bframes","ref","deblock","sao","pools",
        "frame-threads","psy-rd","psy-rdoq","rd","subme","me","merange","cutree","strong-intra-smoothing","lookahead-threads"];
    public static Dictionary<string,OptionDef> Read(string help)
    {
        var map=new Dictionary<string,OptionDef>();
        foreach(var (name,min,max) in new[]{("threads",1,256),("g",1,100000),("bf",0,16)})
            map[name]=new(name,min,max,[], $"{min} … {max}");
        var formats=Regex.Match(help,@"Supported pixel formats:\s*([^\r\n]+)").Groups[1].Value.Split(' ',StringSplitOptions.RemoveEmptyEntries)
            .Where(x=>x.StartsWith("yuv")||x is "nv12" or "p010le").ToArray();
        if(formats.Length>0)map["pix_fmt"]=new("pix_fmt",null,null,formats,string.Join(" ",formats));
        var lines=help.Split('\n');
        for(int i=0;i<lines.Length;i++)
        {
            var m=Regex.Match(lines[i],@"^\s+-(?<key>[\w-]+)\s+<(?<type>\w+)>\s+\S+\s+(?<text>.*)$");
            string key=m.Groups["key"].Value;
            if(!m.Success||!Keys.Contains(key))continue;
            string desc=m.Groups["text"].Value.Trim();
            var limits=Regex.Match(desc,@"\(from (-?\d+) to ([^ )]+)");
            int? Bound(int n)=>int.TryParse(limits.Groups[n].Value,out var k)?k:null;
            List<string> names=[];
            for(int j=i+1;j<lines.Length;j++){
                var v=Regex.Match(lines[j],@"^\s+([\w-]+)\s+-?\d+\s+[A-Z.]{5,}");
                if(!v.Success)break;
                names.Add(v.Groups[1].Value);
            }
            map[key]=new(key,Bound(1),Bound(2),names.ToArray(),desc);
        }
        return map;
    }
    public static bool Custom(string key)=>Keys.Contains(key)&&!Managed.Contains(key);
    public static string[] Parse(string? text,Dictionary<string,OptionDef>? defs=null)
    {
        List<string> args=[];
        HashSet<string> used=[];
        foreach(var field in (text??"").Split([';','\n','\r'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            int sep=field.IndexOf('=');
            if(sep<1)throw new ArgumentException("BadExtra");
            string key=field[..sep].Trim(),value=field[(sep+1)..].Trim();
            if(!Custom(key)||!used.Add(key)||!Regex.IsMatch(value,@"^[A-Za-z0-9_.,:=+\-]{1,384}$"))throw new ArgumentException("BadExtra");
            if(key.EndsWith("-params"))
            {
                foreach(var pair in value.Split(':')){
                    var part=pair.Split('=');
                    if(part.Length!=2||!Native.Contains(part[0])||part[1].Length==0)throw new ArgumentException("BadExtra");
                }
            }
            else if(value.Contains('=')||value.Contains(':')||value.StartsWith("--"))throw new ArgumentException("BadExtra");
            if(defs!=null){
                if(!defs.TryGetValue(key,out var def))throw new ArgumentException("BadExtra");
                bool named=def.Choices.Contains(value);
                if(!named && double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double number)){
                    if(!double.IsFinite(number)||number<def.Min||number>def.Max||key=="pix_fmt")throw new ArgumentException("BadExtra");
                }else if(!named && (def.Choices.Length>0||def.Min.HasValue||def.Max.HasValue))throw new ArgumentException("BadExtra");
            }
            args.Add(key is "threads" or "g" or "bf"?"-"+key+":v":"-"+key);
            args.Add(value);
        }
        return args.ToArray();
    }
    public static Spec? Refine(string name,Spec spec,string help)
    {
        if(help.Length==0)return spec;
        var options=Read(help);
        var speed=name switch {"libaom-av1" or "libvpx-vp9"=>"cpu-used","librav1e"=>"speed",_ when name.EndsWith("_amf")=>"quality",_=>"preset"};
        var q=spec.Mode switch{"QP" when spec.Hardware=>"qp_i",_=>spec.Mode.ToLowerInvariant()};
        if(options.TryGetValue(q,out var quality)){
            var lo=Math.Max(spec.Min,quality.Min??spec.Min);
            var hi=Math.Min(spec.Max,quality.Max??spec.Max);
            if(lo>hi)return null;
            spec=spec with {Min=lo,Max=hi,Default=Math.Clamp(spec.Default,lo,hi)};
        }
        if(options.TryGetValue(speed,out var speeds)){
            var allowed=spec.Speeds.Where(x=>int.TryParse(x,out int n)?!(n<speeds.Min || n>speeds.Max):speeds.Choices.Length==0||speeds.Choices.Contains(x)).ToArray();
            if(allowed.Length==0)return null;
            spec=spec with {Speeds=allowed,Speed=allowed.Contains(spec.Speed)?spec.Speed:allowed[0]};
        }
        return spec;
    }
}
