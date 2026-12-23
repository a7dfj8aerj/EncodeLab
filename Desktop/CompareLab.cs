using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using EncodeLab.Core;
using static EncodeLab.Core.Engine;
using Path=System.IO.Path;

namespace EncodeLab.Desktop;

public partial class MainWindow
{
    readonly ObservableCollection<Candidate> contest=new();
    void UpdateMatchAction()
    {
        MatchAction.IsEnabled=contest.Count>0;
        MatchAction.SetResourceReference(ContentControl.ContentProperty,contest.Count>1?"RunMatch":"FindQuality");
        MatchAction.SetResourceReference(FrameworkElement.ToolTipProperty,contest.Count==0?"NeedCandidate":"HelpRunMatch");
    }
    void MatchMetricChanged(object sender,SelectionChangedEventArgs e)
    {
        if(MatchTarget!=null)MatchTarget.Text=MatchMetric.SelectedIndex switch {1=>"0.98",2=>"38",3=>"80",_=>"95"};
    }
    void AddCandidate(object sender,RoutedEventArgs e)=>Edit(()=>{
        if(tools==null||spec==null||source==null)throw new ArgumentException("NoSource");
        if(!source.CanMeasure||spec.Mode=="")throw new ArgumentException("MatchSDR");
        var profiles=Profiles(true);
        if(profiles.Select(p=>p.Preset).Distinct().Count()==1)
        {
            var active=Profiles(false)[0];
            profiles=profiles.Select(p=>p with {Preset=active.Preset}).ToArray();
        }
        var additions=HistoryTools.NewCandidates(tools,profiles,contest);
        foreach(var candidate in additions)contest.Add(candidate);
        if(additions.Length>0) Candidates.SelectedItem=additions[^1];
        Status.Text=string.Format(T("AddedCandidates"),additions.Length,contest.Count);
    });
    void RemoveCandidate(object sender,RoutedEventArgs e)=>Edit(()=>{
        if(Candidates.SelectedItem is Candidate item)contest.Remove(item);
    });
    async void RunMatch(object sender,RoutedEventArgs e)
    {
        await Work("Working",async token=>{
            if(contest.Count==0)throw new ArgumentException("NeedCandidate");
            if(source is not {CanMeasure:true} s || tools==null)throw new ArgumentException("MatchSDR");
            var scorer=tools;
            string metric=(string)MatchMetric.SelectedItem;
            if(metric=="VMAF"&&!scorer.Vmaf)throw new InvalidDataException("NoVmaf");
            if(!double.TryParse(MatchTarget.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out var floor)
                || !MetricOptions.ValidTarget(metric,floor))throw new ArgumentException("ScoreInput");
            if(metric==MetricOptions.Name&&!MetricOptions.Available)throw new InvalidDataException("NeedSsim2");
            var clips=Clips();
            if(clips.Length>12||contest.Count>10)throw new ArgumentException("ManyCandidates");
            var dir=Path.GetDirectoryName(Output.Text.Trim());
            if(!Path.IsPathFullyQualified(Output.Text.Trim())||!Directory.Exists(dir))throw new ArgumentException("InvalidOutput");
            var root=Directory.CreateDirectory(Path.Combine(dir,"EncodeLab-match-"+Guid.NewGuid().ToString("N")[..10])).FullName;
            var log=new Progress<string>(Log);
            Report.Text=$"{s.Path}  ·  {metric} ≥ {floor}  ·  {T("Scorer")} {scorer.FFmpeg}\n"+T("MatchHelp")+"\n";
            bool failed=false;
            int index=0;
            foreach(var candidate in contest)
            {
                token.ThrowIfCancellationRequested();
                Candidates.SelectedItem=candidate;
                int currentIndex=++index;
                string dirName=Directory.CreateDirectory(Path.Combine(root,currentIndex.ToString())).FullName;
                string runId=Guid.NewGuid().ToString("N");
                var when=DateTime.Now;
                Report.AppendText($"\n{currentIndex}. {candidate.Label}\n");
                try
                {
                    await Spec.CheckHardware(candidate.Tools,candidate.Profile,token,log);
                    var best=await Matcher.Find(candidate,clips,metric,floor,async (p,c)=>{
                        var path=Path.Combine(dirName,Plan.Filename(s.Path,p,c));
                        string label=$"{currentIndex}/{contest.Count}  ·  {p.Encoder} {p.Preset} / {p.Crf}  ·  {c.Start}s";
                        Status.Text=T("Working")+"  "+label;
                        var feed=new Telemetry(s,c);
                        var timer=Stopwatch.StartNew();
                        string? command=null;await Encode(candidate.Tools,s,p,c,path,token,log,feed,capture:value=>command=value);
                        timer.Stop();
                        Status.Text=T("Scoring")+"  "+label;
                        var progress=new QualityProgress(feed.Duration,feed.Latest?.Frame);
                        var scores=await MeasureLive(progress,()=>Score(scorer,s,c,path,token,log,progress,Scoring.Include(metric)));
                        var item=new Entry(runId,when,s.Path,candidate.Tools.FFmpeg,c,p,path,new FileInfo(path).Length,
                            timer.Elapsed.TotalSeconds,scores,1,clips.Length,scorer.FFmpeg,BuildVersion:candidate.Tools.Version,EncodeCommand:command);
                        History.Append(Store,item);rows.Insert(0,item);
                        return item;
                    },token);
                    if(best==null)Report.AppendText(T("MatchUnreached")+"\n");
                    else{
                        string label=best.Minimum-floor<=(metric=="SSIM"?.002:metric=="PSNR"?.25:.5)?T("InBand"):T("Above");
                        Report.AppendText($"{label}  ·  {best.Weakest.Setting}  ·  {T("Weakest")} {best.Minimum:G6}  ·  {T("Average")} {best.Mean:G6}  ·  {best.MiB:N3} MiB  ·  {best.Seconds:N2} s\n");
                    }
                }catch(Exception ex) when(ex is not OperationCanceledException){
                    failed=true;Log(ex.ToString());Report.AppendText(T(ex.Message)+"\n");
                }
                Report.ScrollToEnd();
            }
            Log(root);
            if(failed)throw new InvalidDataException("MatchFailed");
        });
    }

}
