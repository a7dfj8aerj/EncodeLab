using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using EncodeLab.Core;

namespace EncodeLab.Desktop;

public partial class MainWindow
{
    sealed class LiveJob(int index,Profile profile,Telemetry feed)
    {
        public string? Target {get;set;}
        public int Index {get;}=index;
        public Profile Profile {get;}=profile;
        public Telemetry Feed {get;}=feed;
        public Stopwatch Time {get;}=Stopwatch.StartNew();
        public bool IncludesQuality {get;init;}
        public QualityProgress? Scoring {get;set;}
        public double Fraction=>Complete?1:QualityProgress.JobFraction(IncludesQuality,Feed.Latest?.Fraction,
            Scoring==null?null:Scoring.Latest?.Fraction??0);
        public bool Complete {get;set;}
    }

    readonly DispatcherTimer refresh=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(500)};
    readonly Stopwatch wall=new();
    readonly Dictionary<int,LiveJob> running=new();
    int jobCount,finished;
    bool isBatch;
    LiveJob? last;
    QualityProgress? separateMeasurement;

    // Match quality and timeline plots have no fixed batch plan.
    async Task<TResult> MeasureLive<TResult>(QualityProgress progress,Func<Task<TResult>> run)
    {
        separateMeasurement=progress;
        refresh.Start();
        PaintLive();
        try{return await run();}
        finally{
            progress.Stop();
            refresh.Stop();
            separateMeasurement=null;
            LiveLines.Text="";
            LiveLines.Visibility=Visibility.Collapsed;
            Bar.IsIndeterminate=true;
        }
    }


    static string Clock(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<0||seconds>TimeSpan.MaxValue.TotalSeconds-1)return "—";
        var t=TimeSpan.FromSeconds(Math.Floor(seconds));
        return $"{(long)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    }
    void BeginRun(int count,bool batch)
    {
        jobCount=count;finished=0;isBatch=batch;
        wall.Restart();refresh.Start();
    }
    LiveJob Track(int index,Source s,Profile profile,Clip? clip,bool includesQuality=false)
    {
        var item=new LiveJob(index,profile,new Telemetry(s,clip)){IncludesQuality=includesQuality};
        running.Add(index,item);
        PaintLive();
        return item;
    }
    void Retire(LiveJob item,bool success)
    {
        item.Time.Stop();
        item.Scoring?.Stop();
        running.Remove(item.Index);
        last=item;
        if(success)finished++;
    }
    void ResetLive()
    {
        refresh.Stop();wall.Reset();running.Clear();last=null;jobCount=0;
        LiveLines.Text="";LiveLines.Visibility=Visibility.Collapsed;
    }
    void EndRun()
    {
        if(!wall.IsRunning)return;
        wall.Stop();refresh.Stop();
        PaintLive(true);
        running.Clear();
    }
    string MeasurementLine(QualityProgress progress,double encodedSeconds,bool final)
    {
        var report=progress.Latest;
        var parts=new List<string>{T(final?"QualityStage":"Scoring")};
        if(report?.Fraction is double fraction)parts.Add(fraction.ToString("P1"));
        long frame=report?.Frame??0;
        string total=progress.TotalFrames is long n && n>=frame?$" / {n:N0}":"";
        parts.Add($"{T("FrameCount")} {frame:N0}{total}");
        double elapsed=progress.Elapsed;
        parts.Add(T("ElapsedClock")+" "+Clock(encodedSeconds+elapsed));
        if(encodedSeconds>0)parts.Add(T("ScoringClock")+" "+Clock(elapsed));
        parts.Add(report?.Speed is double rate?BenchmarkPlan.SpeedLabel(rate):"—×");
        if(DetailsToggle.IsChecked==true && report!=null){
            if(report.Fps is double fps)parts.Add($"{fps:F1} fps");
            if(!final && report.Remaining(progress.Duration) is double eta)
                parts.Add(T("Remaining")+" ~"+Clock(eta));
        }
        return string.Join("   ·   ",parts);
    }
    string Line(LiveJob j,bool final)
    {
        var report=j.Feed.Latest;
        var bits=new List<string>();
        if(isBatch)
        {
            var p=j.Profile;
            if(j.Target!=null)bits.Add(System.IO.Path.GetFileName(j.Target));
            var mode=Spec.For(p.Encoder)?.Mode;
            bits.Add($"#{j.Index+1}/{jobCount}  {p.Preset}"+(string.IsNullOrEmpty(mode)?"":$" / {mode} {p.Crf}"));
        }
        if(j.Scoring is {} scoring){
            bits.Add(MeasurementLine(scoring,j.Time.Elapsed.TotalSeconds,final));
            return string.Join("   ·   ",bits);
        }
        if(!final && report?.Fraction is double f && isBatch)bits.Add(f.ToString("P1"));
        if(report?.Frame is long frame)
        {
            var total=j.Feed.TotalFrames;
            bits.Add(T("FrameCount")+" "+frame.ToString("N0")+(total>=frame?" / "+total.Value.ToString("N0"):""));
        }
        if(j.Feed.Duration<=0 && report?.MediaSeconds is double media)bits.Add(T("Processed")+" "+Clock(media));
        bits.Add(T("ElapsedClock")+" "+Clock(j.Time.Elapsed.TotalSeconds));
        double? rate=report?.Speed;
        if(!rate.HasValue && report?.MediaSeconds is >0 && j.Time.Elapsed.TotalSeconds>0)
            rate=report.MediaSeconds.Value/j.Time.Elapsed.TotalSeconds;
        if(rate.HasValue)bits.Add(BenchmarkPlan.SpeedLabel(rate.Value));
        if(DetailsToggle.IsChecked==true && report!=null)
        {
            if(report.Fps is double fps)bits.Add($"{fps:F1} fps");
            if(!final && report.Remaining(j.Feed.Duration) is double eta)
                bits.Add(T("Remaining")+" ~"+Clock(eta));
            if(report.Kbps is double kbps)bits.Add($"{kbps:N0} kb/s");
            if(report.Bytes is long bytes)bits.Add($"{bytes/1048576d:N2} MiB");
        }
        return string.Join("   ·   ",bits);
    }
    void PaintLive(bool final=false)
    {
        if(separateMeasurement is {} standalone){
            LiveLines.Text=MeasurementLine(standalone,0,false);
            LiveLines.Visibility=Visibility.Visible;
            if(standalone.Latest?.Fraction is double phase){
                Bar.IsIndeterminate=false;
                Bar.Value=Math.Min(.999,phase);
            }
            return;
        }
        if(jobCount==0 || (!wall.IsRunning && !final))return;
        double fraction=(finished+running.Values.Sum(j=>j.Fraction))/jobCount;
        if(!final)
        {
            Bar.Value=Math.Min(.999,fraction);
            Status.Text=isBatch ? $"{T("BatchPct")} {Bar.Value:P1}   ·   {finished}/{jobCount}   ·   {T("BatchTime")} {Clock(wall.Elapsed.TotalSeconds)}"
                :T("Working")+(Bar.IsIndeterminate?"":$"   {Bar.Value:P1}");
        }
        var lines=running.Values.OrderBy(j=>j.Index).Select(j=>Line(j,final)).ToList();
        if(lines.Count==0 && last!=null)lines.Add(Line(last,true));
        if(final && isBatch)lines.Add($"{T("BatchTime")} {Clock(wall.Elapsed.TotalSeconds)}   ·   {finished}/{jobCount}");
        LiveLines.Text=string.Join(Environment.NewLine,lines);
        LiveLines.Visibility=lines.Count==0?Visibility.Collapsed:Visibility.Visible;
    }
}
