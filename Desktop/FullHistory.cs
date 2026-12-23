using EncodeLab.Core;
using System.IO;
using System.Windows;
namespace EncodeLab.Desktop;

public partial class MainWindow
{
    Entry RecordFull(Source input,Tools pair,Profile p,string path,LiveJob job,int slots,AudioPlan? audio,string? command){
        job.Time.Stop();
        var row=new Entry(Guid.NewGuid().ToString("N"),DateTime.Now,input.Path,pair.FFmpeg,
            new(0,(int)Math.Ceiling(input.Seconds)),p,path,new FileInfo(path).Length,job.Time.Elapsed.TotalSeconds,
            null,slots,BuildVersion:pair.Version,EncodeCommand:command,Full:true,Audio:audio,HdrMetrics:input.Hdr&&p.VideoMode!="SDR");
        History.Append(Store,row);
        rows.Insert(0,row);
        return row;
    }
    async Task OfferScores(List<Entry> completed,CancellationToken token){
        completed.RemoveAll(r=>r.Profile.VideoMode=="SDR" || tools==null || !Scoring.Supported(tools,r.HdrMetrics).Any);
        if(completed.Count==0)return;
        if(MessageBox.Show(this,T("AskScores"),Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        bool failed=false;
        foreach(var row in completed){
            token.ThrowIfCancellationRequested();
            try{await ScoreFull(row,token);}
            catch(Exception ex) when(ex is not OperationCanceledException){Log(row.FileName+" "+ex.Message);failed=true;}
        }
        if(failed)throw new InvalidDataException("Metric");
    }
    async Task ScoreFull(Entry row,CancellationToken token){
        var pair=tools??throw new InvalidDataException("Missing");
        var log=new Progress<string>(Log);
        var input=await HdrTags.Probe(pair,row.Source,token,log);
        if(input.Seconds<=0||row.Clip.Length<=0)throw new InvalidDataException("NoDuration");
        if(input.Hdr && (!row.HdrMetrics||row.Profile.VideoMode=="SDR"))throw new InvalidDataException("Unsupported");
        var meter=new QualityProgress(input.Seconds,input.Frames);
        var score=await MeasureLive(meter,()=>Engine.Score(pair,input,row.Clip,row.FileName,token,log,meter,Scoring));
        var updated=row with {Scores=score,Scorer=pair.FFmpeg};
        History.UpdateScore(Store,updated);
        rows[rows.IndexOf(row)]=updated;
    }
}
