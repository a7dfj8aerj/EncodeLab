using System.Globalization;
using System.Text.Json;

namespace EncodeLab.Core;

public sealed record HdrTags(string Primaries,string Matrix,string Range,string? Master=null,string? Light=null,bool Dynamic=false)
{
    public int? DvProfile {get;init;}
    public int? Level {get;init;}
    public int? Compatibility {get;init;}
    public bool Base {get;init;}
    public bool Enhancement {get;init;}
    public bool Rpu {get;init;}
    public bool Plus {get;init;}
    public bool UnknownDynamic {get;init;}
    public bool Supported=>!Dynamic && Primaries=="bt2020" && Matrix=="bt2020nc" && Range is "tv" or "pc";
    public static HdrTags Read(JsonElement el,HdrTags? previous=null)
    {
        string Field(string k,string? fallback)=>el.TryGetProperty(k,out var v)?v.ToString():fallback??"";
        string? master=previous?.Master,light=previous?.Light;
        var meta=previous??new HdrTags("","","");
        bool dynamic=previous?.Dynamic??false;
        if(el.TryGetProperty("side_data_list",out var side))
        foreach(var data in side.EnumerateArray())
        {
            if(!data.TryGetProperty("side_data_type",out var kind))continue;
            var label=kind.ToString().ToLowerInvariant();
            if(label.Contains("dovi")||label.Contains("dolby vision")||label.Contains("dynamic")||label.Contains("2094")||label.Contains("hdr10+"))dynamic=true;
            int? Number(string k,int? old)=>data.TryGetProperty(k,out var v)&&int.TryParse(v.ToString(),out int n)?n:old;
            if(label.Contains("dovi")||label.Contains("dolby vision"))
                meta=meta with{DvProfile=Number("dv_profile",meta.DvProfile),Level=Number("dv_level",meta.Level),
                    Compatibility=Number("dv_bl_signal_compatibility_id",meta.Compatibility),
                    Base=Number("bl_present_flag",meta.Base?1:0)==1,Enhancement=Number("el_present_flag",meta.Enhancement?1:0)==1,
                    Rpu=Number("rpu_present_flag",meta.Rpu?1:0)==1};
            else if(label.Contains("2094-40")||label.Contains("hdr10+"))meta=meta with{Plus=true};
            else if(label.Contains("dynamic")||label.Contains("2094"))meta=meta with{UnknownDynamic=true};
            if(label.Contains("mastering display"))
            {
                int N(string key,double factor=50000){
                    var parts=data.GetProperty(key).ToString().Split('/');
                    var num=double.Parse(parts[0],CultureInfo.InvariantCulture);
                    var den=parts.Length>1?double.Parse(parts[1],CultureInfo.InvariantCulture):1;
                    return checked((int)Math.Round(num*factor/den));
                }
                string Pair(string key)=>$"({N(key+"_x")},{N(key+"_y")})";
                string display=$"G{Pair("green")}B{Pair("blue")}R{Pair("red")}WP{Pair("white_point")}L({N("max_luminance",10000)},{N("min_luminance",10000)})";
                if(master!=null&&master!=display){dynamic=true;meta=meta with{UnknownDynamic=true};}
                master=display;
            }
            if(label.Contains("content light level")){
                string value=$"{data.GetProperty("max_content").GetInt32()},{data.GetProperty("max_average").GetInt32()}";
                if(light!=null&&light!=value){dynamic=true;meta=meta with{UnknownDynamic=true};}
                light=value;
            }
        }
        return meta with{Primaries=Field("color_primaries",previous?.Primaries),Matrix=Field("color_space",previous?.Matrix),
                   Range=Field("color_range",previous?.Range),Master=master,Light=light,Dynamic=dynamic};
    }
    public static async Task<Source> Probe(Tools tools,string path,CancellationToken token,IProgress<string>? log=null)
    {
        var src=Engine.Parse(path,await Engine.Run(tools.FFprobe,Engine.ProbeArgs(path),token,log));
        if(!src.Hdr)return src;
        var json=await Engine.Run(tools.FFprobe,["-v","error","-select_streams","V:0","-read_intervals","%+#24","-show_frames","-of","json",path],token,log);
        using var doc=JsonDocument.Parse(json);
        var tags=src.Tags;
        var frames=doc.RootElement.GetProperty("frames");
        if(frames.GetArrayLength()==0)throw new InvalidDataException("HdrMismatch");
        foreach(var frame in frames.EnumerateArray())tags=Read(frame,tags);
        return src with {Tags=tags,Verified=true};
    }
    public static bool CanExtract(Source s)=>s.Verified && s.Codec=="hevc" && s.Transfer=="smpte2084" &&
        s.PixelFormat=="yuv420p10le" && s.Tags is {DvProfile:7,Base:true,Enhancement:true,Rpu:true,
        Compatibility:6,Plus:false,UnknownDynamic:false,Primaries:"bt2020",Matrix:"bt2020nc",Range:"tv",Master:not null};
    static Source BaseSource(Source s)=>s with{Tags=new("bt2020","bt2020nc","tv",s.Tags!.Master,s.Tags.Light)};
    const string StripDv="sidedata=mode=delete:type=DOVI_RPU_BUFFER,sidedata=mode=delete:type=DOVI_METADATA";
    public const string Tone="zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=mobius:desat=2,zscale=t=bt709:m=bt709:r=limited,format=yuv420p";
    public static Task Reference(Tools tools,Source source,Clip clip,string file,CancellationToken token,IProgress<string>? log=null)
        =>Engine.Encode(tools,source,new Profile("ffv1","—",0,VideoMode:source.Hdr?"Reference":"Auto"),clip,file,token,log);

    public static void CheckOutput(Source src,Source output,Profile p){
        bool ok=p.VideoMode switch{
            "Reference"=>output.HdrReady && output.Codec=="ffv1" && src.Transfer==output.Transfer &&
                src.Tags!.Range==output.Tags!.Range,
            "Copy"=>src.Tags==output.Tags&&src.Transfer==output.Transfer&&src.PixelFormat==output.PixelFormat&&src.Codec==output.Codec,
            "SDR"=>!output.Hdr&&output.Transfer=="bt709"&&output.PixelFormat=="yuv420p"&&output.Tags is {Primaries:"bt709",Matrix:"bt709",Range:"tv"},
            _=>true
        };
        if(!ok||src.Width!=output.Width||src.Height!=output.Height)throw new InvalidDataException("HdrMismatch");
        if(p.VideoMode is "Auto" or "Base")Verify(p.VideoMode=="Base"?BaseSource(src):src,output);
    }
    public static string[] Args(Source src,Profile p)
    {
        if(!src.Hdr)return p.VideoMode=="Auto"?[]:throw new InvalidDataException("Hdr");
        if(p.VideoMode=="Reference" && p.Encoder=="ffv1" && string.IsNullOrEmpty(p.Extra) &&
           (src.HdrReady||CanExtract(src)))
            return ["-vf",StripDv,"-pix_fmt","yuv420p10le","-color_primaries","bt2020","-colorspace","bt2020nc",
                "-color_trc",src.Transfer,"-color_range",src.Tags!.Range];
        if(p.Encoder!="libx265"||!string.IsNullOrWhiteSpace(p.Extra))throw new InvalidDataException("Hdr");
        if(p.VideoMode=="Base"&&CanExtract(src))return ["-vf",StripDv,..Args(BaseSource(src),p with{VideoMode="Auto"})];
        if(p.VideoMode=="SDR"&&src.HdrReady)return ["-vf",Tone+",sidedata=mode=delete:type=MASTERING_DISPLAY_METADATA,sidedata=mode=delete:type=CONTENT_LIGHT_LEVEL",
            "-color_primaries","bt709","-colorspace","bt709","-color_trc","bt709","-color_range","tv"];
        if(p.VideoMode!="Auto")throw new InvalidDataException("Hdr");
        if(!src.HdrReady||p.Encoder!="libx265"||!string.IsNullOrWhiteSpace(p.Extra))throw new InvalidDataException("Hdr");
        var tags=src.Tags!;
        string value=$"colorprim=bt2020:transfer={src.Transfer}:colormatrix=bt2020nc:range={(tags.Range=="tv"?"limited":"full")}";
        if(tags.Master!=null)value+=":master-display="+tags.Master;
        if(tags.Light!=null)value+=":max-cll="+tags.Light;
        return ["-pix_fmt","yuv420p10le","-color_primaries","bt2020","-color_trc",src.Transfer,"-colorspace","bt2020nc",
            "-color_range",tags.Range,"-x265-params",value];
    }
    public static void Verify(Source src,Source output)
    {
        if(!output.HdrReady || src.Transfer!=output.Transfer || output.Tags!=src.Tags ||
           src.Width!=output.Width||src.Height!=output.Height)throw new InvalidDataException("HdrMismatch");
    }
}
