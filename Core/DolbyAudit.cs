using System.Globalization;
namespace EncodeLab.Core;

public static class DolbyAudit
{
    // Compare display order relative to each container's first timestamp.
    // Presence and timing cannot prove that the metadata content matches.
    public static async Task<int> Check(Tools tools,string source,string output,CancellationToken token,IProgress<string>? log=null)
    {
        var original=new List<double>();
        foreach(string path in new[]{source,output}){
            var info=await HdrTags.Probe(tools,path,token,log);
            if(info.Tags?.DvProfile==null || !info.Tags.Rpu)throw new InvalidDataException("DvMismatch");
            int index=0;
            double first=0,previous=-1;
            string? error=null;
            await Engine.Run(tools.FFprobe,["-v","error","-select_streams","V:0",
                "-show_entries","frame=best_effort_timestamp_time:frame_side_data=side_data_type",
                "-of","compact",path],token,log,line=>{
                if(error!=null||!line.StartsWith("frame|"))return;
                var field=line.Split('|').FirstOrDefault(f=>f.StartsWith("best_effort_timestamp_time="))?.Split('=');
                if(field?.Length!=2||!double.TryParse(field[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var pts)
                    ||!double.IsFinite(pts)||!line.Contains("Dolby Vision RPU Data")){
                    error=$"{path} · frame {index+1} · missing RPU or timestamp";return;
                }
                if(index==0)first=pts;
                double time=pts-first;
                if(time<=previous || path==output && (index>=original.Count||Math.Abs(original[index]-time)>.0011)){
                    error=$"{path} · frame {index+1} · timestamp {time}";return;
                }
                if(path==source)original.Add(time);
                previous=time;
                index++;
            });
            if(error!=null||index==0||index!=original.Count){
                log?.Report(error??$"{path} · {index}/{original.Count}");
                throw new InvalidDataException("DvMismatch");
            }
        }
        return original.Count;
    }
}
