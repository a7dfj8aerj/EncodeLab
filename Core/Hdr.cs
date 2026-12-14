using System.Globalization;
using System.Text.Json;

namespace EncodeLab.Core;

public sealed record HdrTags(string Primaries,string Matrix,string Range,string? Master=null,string? Light=null,bool Dynamic=false)
{
    public bool Supported=>!Dynamic && Primaries=="bt2020" && Matrix=="bt2020nc" && Range is "tv" or "pc";
    public static HdrTags Read(JsonElement el,HdrTags? previous=null)
    {
        string Field(string k,string? fallback)=>el.TryGetProperty(k,out var v)?v.ToString():fallback??"";
        string? master=previous?.Master,light=previous?.Light;
        bool dynamic=previous?.Dynamic??false;
        if(el.TryGetProperty("side_data_list",out var side))
        foreach(var data in side.EnumerateArray())
        {
            if(!data.TryGetProperty("side_data_type",out var kind))continue;
            var label=kind.ToString().ToLowerInvariant();
            if(label.Contains("dovi")||label.Contains("dolby vision")||label.Contains("dynamic")||label.Contains("2094")||label.Contains("hdr10+"))dynamic=true;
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
                if(master!=null&&master!=display)dynamic=true;
                master=display;
            }
            if(label.Contains("content light level")){
                string value=$"{data.GetProperty("max_content").GetInt32()},{data.GetProperty("max_average").GetInt32()}";
                if(light!=null&&light!=value)dynamic=true;
                light=value;
            }
        }
        return new(Field("color_primaries",previous?.Primaries),Field("color_space",previous?.Matrix),
                   Field("color_range",previous?.Range),master,light,dynamic);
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
    public static string[] Args(Source src,Profile p)
    {
        if(!src.Hdr)return [];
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
