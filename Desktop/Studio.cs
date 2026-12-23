using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using EncodeLab.Core;
using static EncodeLab.Core.Engine;

namespace EncodeLab.Desktop;

public partial class MainWindow
{
    async void Compare(object sender,RoutedEventArgs args)
    {
        if(Results.SelectedItem is not Entry r || tools==null)return;
        if(!File.Exists(r.FileName)||!File.Exists(r.Source)){Status.Text=T("NotHere");return;}
        if(!specs.ContainsKey("ffv1")){Status.Text=T("NoRef");return;}
        string viewer=File.Exists(prefs.ComparePath)?prefs.ComparePath:"";
        if(!File.Exists(viewer))
        {
            var dialog=new Microsoft.Win32.OpenFileDialog {Title=T("CompareSelect"),Filter="Video Compare|video-compare.exe"};
            if(dialog.ShowDialog(this)!=true)return;
            viewer=dialog.FileName;
            prefs=prefs with {ComparePath=viewer}; Save();
        }
        await Work("Reference",async token=>{
            var log=new Progress<string>(Log);
            var original=await HdrTags.Probe(tools,r.Source,token,log);
            var temp=Directory.CreateTempSubdirectory("EncodeLab-compare-");
            string reference=Path.Combine(temp.FullName,"reference.mkv");
            try
            {
                await HdrTags.Reference(tools,original,r.Clip,reference,token,log);
                string right=await ComparisonSample(tools,r.FileName,Path.Combine(temp.FullName,"sample.mkv"),token,log);
                token.ThrowIfCancellationRequested();
                var launch=new ProcessStartInfo(viewer){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(viewer)!};
                launch.ArgumentList.Add(reference);
                launch.ArgumentList.Add(right);
                Status.Text=T("Compare");
                using var child=Process.Start(launch)??throw new IOException("CompareError");
                using var cancel=token.Register(()=>{try{child.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
                await child.WaitForExitAsync();
                token.ThrowIfCancellationRequested();
                if(child.ExitCode!=0)throw new IOException("CompareError");
            }
            finally{temp.Delete(true);}
        });
    }

    void SetOutput(string path)
    {
        updateName=true;
        Output.Text=path;
        updateName=false;
    }
    void OutputEdited(object sender,TextChangedEventArgs args)
    {
        if(!initializing&&!updateName)manualName=true;
    }
    void ResetName(object sender,RoutedEventArgs args){manualName=false;RefreshPlan();}
    void Edited(object sender,TextChangedEventArgs args)=>RefreshPlan();
    void IntervalsEdited(object sender,TextChangedEventArgs args)
    {
        if(!populating&&!initializing){reason="Manual";RefreshPlan();}
    }
    void SettingChanged(object sender,SelectionChangedEventArgs args)
    {
        if(sender==Speed&&!initializing&&!populating && Speed.SelectedItem is string value && !MultiPreset)
            TestSpeeds.Text=value;
        RefreshPlan();
    }
    Profile[] Profiles(bool batch)
    {
        if(VideoMode=="Copy")return [new("copy","—",0,VideoMode:"Copy")];
        if(Codec.SelectedItem is not string encoder||spec==null)throw new ArgumentException("InvalidProfile");
        var result=Plan.Matrix(encoder,spec,batch?TestSpeeds.Text:Speed.SelectedItem as string??"",batch?TestValues.Text:Crf.Text);
        if(!batch&&result.Length!=1)throw new ArgumentException("InvalidProfile");
        Advanced.Parse(Extra.Text,definitions[encoder]);
        if(source?.Hdr==true&&!CanEncode())throw new ArgumentException("Hdr");
        return result.Select(p=>p with {Extra=Extra.Text.Trim(),VideoMode=VideoMode}).ToArray();
    }
    Clip[] Clips()=>Plan.Intervals(source!,Offset.Text,int.TryParse(Seconds.Text,out var n)?n:0);
    void RefreshPlan()
    {
        if(initializing||populating)return;
        Reason.Text=T(reason)+(string.IsNullOrWhiteSpace(Extra.Text)?"":"   ·   "+T("WithExtra"));
        if(spec==null)return;
        var codec=Codec.SelectedItem as string;
        if(source?.Hdr==true){Describe();RefreshButtons();}
        Codec.IsEnabled=SpeedArea.IsEnabled=QualityArea.IsEnabled=VideoMode!="Copy";
        if(MultiPreset)UpdateSpeedCaption();
        StartButton.IsEnabled=current==null && source!=null && CanEncode();
        SpeedLabel.Text=T(codec=="prores_ks"?"Profile":"Preset");
        QualityLabel.Text=spec.Mode==""?"—":$"{spec.Mode} ({spec.Min}–{spec.Max})";
        TestLabel.Text=spec.Mode==""?"—":T("Quality")+" · "+spec.Mode;
        EncoderInfo.Text=T("Configured")+Environment.NewLine+
            string.Join(Environment.NewLine,specs.Select(k=>$"{k.Key,-18} {k.Value.Mode,-4}  "+string.Join(", ",k.Value.Speeds)))+
            Environment.NewLine+Environment.NewLine+T("Other")+Environment.NewLine+inventory;
        TestSpeeds.ToolTip=T("Allowed")+"  "+string.Join(", ",spec.Speeds);
        if(source==null)return;
        SingleButton.IsEnabled=BatchButton.IsEnabled=false;
        try
        {
            var p=Profiles(false)[0];
            if(!manualName)
            {
                var dir=Path.GetDirectoryName(Output.Text);
                if(string.IsNullOrEmpty(dir))dir=Path.GetDirectoryName(source.Path)!;
                SetOutput(Path.Combine(dir,Plan.Filename(source.Path,p)));
            }
            if(VideoMode=="Copy"){Workload.Text=T("FullOnly");return;}
            var clips=Clips();
            SingleButton.IsEnabled=clips.Length<=120;
            var matrix=Profiles(true);
            int total=matrix.Length*clips.Length;
            int seconds=clips.Sum(c=>c.Length)*matrix.Length;
            BatchButton.IsEnabled=total<=120;
            Workload.Text=total>120?T("TooMany"):$"{matrix.Length} × {clips.Length} {T("Clips")}\n{total} {T("Tests")}  ·  {seconds}s";
        }
        catch(ArgumentException ex){Workload.Text=T(ex.Message);}
    }

    bool Filter(object obj)
    {
        if(obj is not Entry r || !PassesRanges(r)||!PassesChoices(r)||selectedClips!=null&&!selectedClips.Contains((r.Source,r.Clip)))return false;
        string text=$"{r.Source} {r.SampleName} {r.Profile.Encoder} {r.Profile.Preset} {r.Setting} {r.Stamp} {r.Build} {r.Interval} {r.RunId}";
        return SearchBox.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(word=>text.Contains(word,StringComparison.OrdinalIgnoreCase));
    }
    void SearchChanged(object sender,TextChangedEventArgs args)
    {
        if(!initializing)RefreshHistoryView();
    }
    void ClearHistory(object sender,RoutedEventArgs args)
    {
        if(MessageBox.Show(this,T("Confirm"),Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{File.Delete(Store);rows.Clear();RefreshButtons();Summarize();}
        catch(Exception e){Log(e.Message);Status.Text=T("Access");}
    }
    void MetricChanged(object sender,SelectionChangedEventArgs args)
    {
        Threshold.Text=ScoreName switch{"SSIM"=>"0.98","PSNR"=>"38","VMAF P1"=>"85","VMAF P5"=>"90",MetricOptions.Name or "SSIMULACRA2 P1" or "SSIMULACRA2 P5"=>"80",_=>"95"};
        ScheduleFit();
        Summarize();
    }
    void Summarize()
    {
        if(Results.SelectedItems.Count>1){Summary.Text=$"{Results.SelectedItems.Count} {T("MultiPicked")}";return;}
        if(Results.SelectedItem is not Entry r){Summary.Text=T("SampleHint");return;}
        var points=rows.Where(x=>x.RunId==r.RunId && x.Profile==r.Profile && x.Metric(ScoreName)!=null).ToArray();
        if(points.Length==0){Summary.Text=T("NoScores");return;}
        var low=points.MinBy(x=>x.Metric(ScoreName))!;
        Summary.Text=$"{T("Average")} {points.Average(x=>x.Metric(ScoreName)):G5}  ·  {T("Weakest")} {low.Metric(ScoreName):G5} @ {low.Clip.Start}s";
    }
    void Recommend(object sender,RoutedEventArgs e)
    {
        if(Results.SelectedItem is not Entry selected){Status.Text=T("SelectRow");return;}
        if(!double.TryParse(Threshold.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double limit)||!double.IsFinite(limit)||!MetricOptions.ValidTarget(ScoreName,limit))
        {Status.Text=T("ScoreInput");return;}
        bool single=SingleClip.IsChecked==true;
        var group=Results.Items.Cast<Entry>().Where(x=>x.RunId==selected.RunId && x.Build==selected.Build
            && x.Source==selected.Source && (x.Scorer??x.Build)==(selected.Scorer??selected.Build)
            && (!single || x.Clip==selected.Clip)).ToArray();
        int count=single?1:selected.PlannedClips;
        var choice=History.Recommend(group,count,ScoreName,limit);
        string scope=single?selected.Interval:string.Format(T("AllClips"),count);
        if(choice==null){Status.Text=scope+" · "+T("NoMatch");return;}
        var total=group.Where(x=>x.Profile==choice.Profile).Sum(x=>x.MiB);
        Results.SelectedItem=choice;
        Results.ScrollIntoView(choice);
        Status.Text=$"{scope} · {choice.Profile.Encoder} / {choice.Profile.Preset} · {choice.Setting} · {total:F3} MiB · {T("Weakest")} {ScoreName} {choice.Metric(ScoreName):G6} ≥ {limit} · {selected.RunId}";
    }

    Task Execute(int mode)=>Work("Working",async token=>{
        var s=source!;
        var pair=tools!;
        var target=Output.Text.Trim();
        var dir=Path.GetDirectoryName(target);
        if(!Path.IsPathFullyQualified(target)||!Directory.Exists(dir)||!target.EndsWith(".mkv",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("InvalidOutput");
        if(!CanEncode())throw new InvalidDataException("Hdr");
        var profiles=Profiles(mode==2);
        var log=new Progress<string>(Log);
        if(!ConfirmLoss(VideoMode))throw new OperationCanceledException();
        if(VideoMode!="Copy" && spec!.Hardware)
        {
            Status.Text=T("Testing");
            try{await Spec.CheckHardware(pair,profiles[0],token,log);}
            catch(IOException ex){Log(ex.Message);throw new InvalidDataException("HardwareError");}
        }
        if(mode==0)
        {
            Bar.IsIndeterminate=s.Seconds<=0;Status.Text=T("Working");
            BeginRun(1,false);
            var full=Track(0,s,profiles[0],null);
            try {
                string? command=null;
                var tracks=ReadAudio();
                await Encode(pair,s,profiles[0],null,target,token,log,full.Feed,tracks,value=>command=value);
                var result=RecordFull(s,pair,profiles[0],target,full,1,tracks,command);
                full.Complete=true;
                await OfferScores([result],token);
            } finally {Retire(full,full.Complete);}
            Log(T("Finished")+"   "+target);
            return;
        }
        var clips=Clips();
        var audio=ReadAudio();
        var tests=(from p in profiles from c in clips select (p,c)).ToArray();
        if(tests.Length>120)throw new InvalidDataException("TooMany");
        var runId=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8];
        var folder=Directory.CreateDirectory(Path.Combine(dir,"EncodeLab-"+runId));
        var when=DateTime.Now;
        int jobs=Math.Min(tests.Length,Jobs.SelectedIndex+1);
        Log(folder.FullName); Tabs.SelectedIndex=0; SearchBox.Clear();
        Bar.IsIndeterminate=false;
        BeginRun(tests.Length,true);
        bool failed=false,lost=false,missing=false;
        using var gate=new SemaphoreSlim(jobs);
        // The UI synchronization context serializes all updates to history and progress.
        async Task ProcessTest(int index)
        {
            await gate.WaitAsync(token);
            LiveJob? item=null;
            bool recorded=false;
            try
            {
                token.ThrowIfCancellationRequested();
                var (p,c)=tests[index];
                string path=Path.Combine(folder.FullName,Plan.Filename(s.Path,p,c));
                bool scoring=Scoring.Supported(pair,s.Hdr).Any && (s.CanMeasure||s.Hdr&&p.VideoMode!="SDR") && p.Encoder!="prores_ks";
                item=Track(index,s,p,c,scoring);
                string? command=null;await Encode(pair,s,p,c,path,token,log,item.Feed,audio,capture:value=>command=value);
                item.Time.Stop();
                Quality? quality=null;
                if(scoring)
                {
                    item.Scoring=new QualityProgress(item.Feed.Duration,item.Feed.Latest?.Frame);
                    PaintLive();
                    try{quality=await Score(pair,s,c,path,token,log,item.Scoring,Scoring);}
                    catch(Exception ex) when(ex is IOException or InvalidDataException)
                    {missing=true;Log(T("Metric")+" "+ex.Message);}
                    finally{item.Scoring.Stop();}
                }
                var row=new Entry(runId,when,s.Path,pair.FFmpeg,c,p,path,await VideoBytes(pair,path,token),item.Time.Elapsed.TotalSeconds,quality,jobs,clips.Length,BuildVersion:pair.Version,EncodeCommand:command,Audio:audio,HdrMetrics:s.Hdr&&p.VideoMode!="SDR");
                try{History.Append(Store,row);}catch(Exception e){lost=true;Log(e.Message);}
                rows.Insert(0,row);
                if(Results.Items.Contains(row))Results.SelectedItem=row;
                recorded=true;
            }
            catch(Exception ex) when(ex is not OperationCanceledException)
            {failed=true;Log(ex.ToString());}
            finally {
                if(item!=null)Retire(item,recorded);
                gate.Release();
            }
        }
        await Task.WhenAll(Enumerable.Range(0,tests.Length).Select(ProcessTest));
        token.ThrowIfCancellationRequested();
        if(lost)throw new IOException("LostHistory");
        if(failed)throw new IOException("Failed");
        if(missing)throw new InvalidDataException("Metric");
    });
}
