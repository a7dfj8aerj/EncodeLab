using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace EncodeLab.Core;

public static class FrameCache
{
    static string Stamp(string path){
        var f=new FileInfo(path);
        return $"{f.Length}-{f.LastWriteTimeUtc.Ticks}";
    }
    static string Key(Tools tools,string source,string sample,Clip clip,string metric)=>
        $"v1|{Stamp(tools.FFmpeg)}|{Stamp(source)}|{Stamp(sample)}|{clip.Start}|{clip.Length}|{metric}";
    static string Name(string file,string metric)=>file+".el-"+metric+".dat";
    public static PointScore[]? Read(Tools tools,Entry r,string metric){
        try{
            using var input=new BinaryReader(File.OpenRead(Name(r.FileName,metric)));
            if(input.ReadString()!=Key(tools,r.Source,r.FileName,r.Clip,metric))return null;
            int count=input.ReadInt32();
            if(count<=0||count>5000000||input.BaseStream.Length-input.BaseStream.Position!=16L*count)return null;
            var data=new PointScore[count];
            for(int i=0;i<count;i++){
                double t=input.ReadDouble(),v=input.ReadDouble();
                if(!double.IsFinite(t)||double.IsNaN(v)||i>0&&t<data[i-1].Time)return null;
                data[i]=new(t,v);
            }
            return data;
        }catch(Exception){return null;}
    }
    public static void Save(Tools tools,string source,string sample,Clip clip,string metric,PointScore[] data){
        var path=Name(sample,metric);
        var temp=path+Guid.NewGuid()+".tmp";
        try{
            using(var output=new BinaryWriter(File.Create(temp))){
                output.Write(Key(tools,source,sample,clip,metric));output.Write(data.Length);
                foreach(var p in data){output.Write(p.Time);output.Write(p.Score);}
            }
            File.Move(temp,path,true);
        }finally{File.Delete(temp);}
    }
    public static async Task Capture(Tools tools,string source,string sample,Clip clip,string dir,CancellationToken token,MetricOptions options,List<double> ssim2){
        var stamps=new List<double>();
        await Engine.Run(tools.FFprobe,["-v","error","-select_streams","V:0","-show_packets","-show_entries","packet=pts_time","-of","csv=p=0",sample],
            token,progress:line=>{if(double.TryParse(line.Split(',')[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var t))stamps.Add(t);}).ConfigureAwait(false);
        var times=stamps.Order().ToArray();
        foreach(var metric in options.Names()){
            double[] values;
            if(metric==MetricOptions.Name)values=ssim2.ToArray();
            else if(metric=="VMAF"){
                if(!tools.Vmaf)continue;
                using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"scores.json")));
                values=json.RootElement.GetProperty("frames").EnumerateArray().Select(f=>f.GetProperty("metrics").GetProperty("vmaf").GetDouble()).ToArray();
            }else{
                var regex=new Regex((metric=="SSIM"?"All:":"psnr_avg:")+@"\s*(inf|-?[0-9.]+)");
                values=File.ReadLines(Path.Combine(dir,metric.ToLowerInvariant()+".txt")).Select(s=>regex.Match(s).Groups[1].Value)
                    .Select(x=>x=="inf"?double.PositiveInfinity:double.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            }
            if(values.Length>0&&values.Length==times.Length)
                Save(tools,source,sample,clip,metric,values.Select((v,i)=>new PointScore(clip.Start+times[i]-times[0],v)).ToArray());
        }
    }
}
