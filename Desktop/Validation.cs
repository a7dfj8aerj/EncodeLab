using EncodeLab.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static EncodeLab.Core.Engine;

namespace EncodeLab.Desktop;
public partial class MainWindow
{
    async void HardwareTest(object sender,RoutedEventArgs args)
    {
        if(tools==null){Status.Text=T("Missing");return;}
        await Work("Testing",async token=>{
            var log=new Progress<string>(Log);
            SetReport(T("TestHardware")+Environment.NewLine);
            var hardware=specs.Where(x=>x.Value.Hardware).ToList();
            if(hardware.Count==0)ValidationReport.AppendText(T("NoHardware"));
            foreach(var (codec,settings) in hardware){
            var passed=new List<string>();var failed=new List<string>();
            foreach(var test in settings.Speeds.Select(speed=>new Profile(codec,speed,settings.Default))
                .Append(new(codec,settings.Speed,settings.Min)).Append(new(codec,settings.Speed,settings.Max)).Distinct())
            {
                token.ThrowIfCancellationRequested();
                string key=$"{codec} / {test.Preset} / {settings.Mode} {test.Crf}";
                Status.Text=T("Testing")+"  "+key;
                try
                {
                    await Spec.CheckHardware(tools,test,token,log);
                    passed.Add(key);ValidationReport.AppendText("✓  "+key+Environment.NewLine);
                }
                catch(IOException error)
                {
                    ValidationReport.AppendText("×  "+key+"  ·  "+T("HardwareError")+Environment.NewLine);
                    Log(error.Message);failed.Add(key+" "+error.Message);
                }
                ValidationReport.ScrollToEnd();
            }
            probes[codec]=new(passed.Count==0?"RetryGpu":failed.Count>0?"PartialGpu":"OkGpu",string.Join("\n",passed.Concat(failed)));
            }
            ReportDevices();
        });
    }
    BenchmarkPlan? previousBenchmark;
    string? previousBuild;
    async void Benchmark(object sender,RoutedEventArgs e)
    {
        if(tools==null||specs.Count==0){Status.Text=T("Missing");return;}
        Profile? active=null;
        if(source is {Hdr:false})
            try {active=Profiles(false).Single();}catch(ArgumentException){ /* An independent selection is still possible. */ }
        int.TryParse(Plan.Values(Offset.Text).FirstOrDefault(),out int start);
        var previous=previousBuild==tools.FFmpeg?previousBenchmark:null;
        var dialog=new BenchmarkWindow(this,specs,source,active,Math.Max(0,start),T,previous,SupportedEncoder,tools);
        if(dialog.ShowDialog()!=true||dialog.Plan is not {} plan)return;
        previousBenchmark=plan;previousBuild=tools.FFmpeg;
        await Work("Working",async token=>{
            var dir=Directory.CreateTempSubdirectory("EncodeLab-benchmark-");
            bool initial=DetailsToggle.IsChecked==true;
            DetailsToggle.IsEnabled=false;
            var p=plan.Profile;
            try
            {
                StartBenchmarkReport(plan,tools.FFmpeg);
                var input=await plan.Prepare(tools,dir.FullName,token,new Progress<string>(Log));
                long? reference=plan.Video==null?(long)plan.Fps*plan.Length:null;
                double duration=plan.Length;
                Bar.IsIndeterminate=false;
                BeginRun(plan.Count,true);
                int i=0;
                foreach(bool detail in plan.Schedule(initial))
                {
                    token.ThrowIfCancellationRequested();
                    DetailsToggle.IsChecked=detail;
                    var target=Path.Combine(dir.FullName,i+".mkv");
                    var job=Track(i,input,p,plan.Segment);
                    try{
                        await Encode(tools,input,p,plan.Segment,target,token,null,job.Feed);
                        job.Time.Stop();
                        if(job.Feed.Latest?.Frame is not long frames||frames<=0||(reference.HasValue&&reference.Value!=frames))
                            throw new InvalidDataException("TestFrames");
                        if(i==0){
                            reference=frames;
                            if(plan.Video!=null){
                                var sample=Parse(target,await Run(tools.FFprobe,ProbeArgs(target),token));
                                if(sample.Seconds>0)duration=sample.Seconds;
                            }
                            measuredFrames=frames;measuredLength=duration;
                            benchmarkState="";
                            BenchStatus.Text=StatusDescription();
                        }
                        if(!plan.Warm||i>0){
                            var reading=new BenchMeasurement(job.Time.Elapsed.TotalSeconds,frames,duration,new FileInfo(target).Length);
                            AddBenchmarkRun(plan.Warm?i:i+1,detail,reading);
                        }
                        job.Complete=true;
                    }finally{Retire(job,job.Complete);}
                    File.Delete(target);i++;
                }
                FinishBenchmarkReport("Finished");
                Log(BenchmarkText());
            }
            catch(Exception ex){
                FinishBenchmarkReport(ex is OperationCanceledException?"Stopped":"Failed");
                throw;
            }
            finally{DetailsToggle.IsChecked=initial;DetailsToggle.IsEnabled=true;dir.Delete(true);}
        });
    }
    // Isolated UI checks for the Windows workflow. No user video or profile files are required.
    async Task CheckLayout()
    {
        int exitCode=0;
        try
        {
            if(Icon==null)throw new Exception("Window icon missing");
            if(MatchAction.IsEnabled)throw new Exception("Empty quality search");
            var single=new Candidate(new Tools("ffmpeg","ffprobe",[],true),new Profile("libsvtav1","4",27),20,35);
            contest.Add(single);
            if(!MatchAction.IsEnabled || !Equals(MatchAction.Content,T("FindQuality")))throw new Exception("Single quality search");
            contest.Add(single with {Profile=single.Profile with {Preset="5"}});
            if(!Equals(MatchAction.Content,T("RunMatch")))throw new Exception("Compare candidates");
            contest.RemoveAt(1);
            if(!Equals(MatchAction.Content,T("FindQuality")))throw new Exception("Return to single quality search");
            contest.Clear();
            // Hosted Windows desktops can clamp the native window to the display size.
            // Exercise the real WPF content at explicit client sizes, including the scroll viewer.
            var client=(FrameworkElement)Content;
            async Task ResizeClient(double width,double height=1000)
            {
                client.Width=width;
                client.Height=height;
                client.UpdateLayout();
                await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                client.UpdateLayout();
                if(Math.Abs(client.ActualWidth-width)>2 || Math.Abs(client.ActualHeight-height)>2)
                    throw new Exception($"Expected client {width}x{height}, got {client.ActualWidth}x{client.ActualHeight}");
            }
            foreach(int theme in new[]{1,2,0}){
                ThemePicker.SelectedIndex=theme;
                await ResizeClient(1100,760);
                double small=Results.ActualHeight;
                double smallViewport=BodyScroll.ViewportHeight;
                await ResizeClient(1440);
                if(small<60||Results.ActualHeight<=small+80)throw new Exception($"History height {small} -> {Results.ActualHeight}, viewport {smallViewport} -> {BodyScroll.ViewportHeight}");
            }
            var demo=new Source("demo.mkv",15,"h264",1440,1080,"yuv420p","25/1","bt709",1,0);
            BeginRun(2,true);
            var job=Track(0,demo,new Profile("libsvtav1","3",27),new Clip(0,15),true);
            var other=Track(1,demo,new Profile("libsvtav1","2",30),new Clip(0,15),true);
            foreach(string value in new[]{"frame=375","out_time_us=15000000","speed=1.90x","progress=end"})job.Feed.Accept(value);
            foreach(string value in new[]{"frame=47","speed=0.64x","progress=continue"})other.Feed.Accept(value);
            job.Time.Stop();
            job.Scoring=new QualityProgress(job.Feed.Duration,job.Feed.Latest?.Frame);
            PaintLive();
            if(!LiveLines.Text.Contains("0 / 375")||LiveLines.Text.Contains("1.90×")||!LiveLines.Text.Contains("0.64×"))
                throw new Exception("Stale or mixed encoding values during quality analysis");
            foreach(string value in new[]{"frame=125","progress=continue"})job.Scoring.Accept(value);
            // Wait for the dispatcher to render a positive analysis time on busy runners.
            var deadline=Stopwatch.StartNew();
            bool ProgressRendered()
            {
                string label=T("ScoringClock")+" ";
                int start=LiveLines.Text.IndexOf(label,StringComparison.Ordinal);
                if(start<0)return false;
                string elapsed=LiveLines.Text[(start+label.Length)..].Split(' ')[0];
                return TimeSpan.TryParse(elapsed,out var time) && time>=TimeSpan.FromSeconds(1)
                    && LiveLines.Text.Contains("125 / 375") && Math.Abs(Bar.Value-1d/3)<=.001;
            }
            while(!ProgressRendered() && deadline.Elapsed<TimeSpan.FromSeconds(10))
                await Task.Delay(100);
            if(!ProgressRendered())
                throw new Exception($"Quality progress failed at {Bar.Value}: {LiveLines.Text}");
            Retire(job,true);Retire(other,false);EndRun();ResetLive();
            specs["libsvtav1"]=Spec.For("libsvtav1")!;
            specs["ffv1"]=Spec.For("ffv1")!;
            definitions["libsvtav1"]=new();definitions["ffv1"]=new();
            Codec.ItemsSource=specs.Keys.ToArray();Codec.SelectedIndex=0;
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if(SpeedMenu.ActualWidth<SpeedArea.ActualWidth-4)throw new Exception("AV1 menu does not fill its column");
            OpenSpeeds(this,new RoutedEventArgs());
            if(SpeedList.Children.Count!=spec!.Speeds.Length||TestSpeeds.Visibility!=Visibility.Collapsed)
                throw new Exception("AV1 preset controls");
            PickSpeeds.IsOpen=false;
            Codec.SelectedIndex=1;
            if(QualityArea.Visibility!=Visibility.Collapsed)throw new Exception("Lossless controls");
            specs["libx265"]=Spec.For("libx265")!;
            definitions["libx265"]=new();
            Codec.ItemsSource=specs.Keys.ToArray();Codec.SelectedItem="libx265";
            OpenSpeeds(this,new RoutedEventArgs());
            if(SpeedList.Children.Count!=spec!.Speeds.Length||TestSpeeds.Visibility!=Visibility.Collapsed)
                throw new Exception("H.265 preset controls");
            PickSpeeds.IsOpen=false;
            Codec.SelectedIndex=0;
            var bench=new BenchmarkWindow(this,specs,null,null,0,T,null);
            if(bench.Plan?.Profile.Encoder!="libsvtav1")throw new Exception("Benchmark encoder setup");
            bench.Close();
            for(int i=0;i<4;i++)
            {
                rows.Add(new Entry("ui",DateTime.Now,@"C:\samples\demo.mp4", @"C:\Tools\ffmpeg.exe",new Clip(90,15),
                    new Profile("libsvtav1","4",24+i),@"C:\demo"+i+".mkv",5000000-i*1000000,10,
                    new Quality(98-i,.99,40,92-i,95-i),1));
            }
            if(SupportedOnly.IsChecked!=true||Results.Columns.Count!=22||
               Results.Columns.Skip(17).Any(c=>c.Visibility!=Visibility.Collapsed))throw new Exception("Default encoder or metadata visibility");
            if(Scoring.Ssim2||!MatchMetric.Items.Contains(MetricOptions.Name))throw new Exception("SSIMULACRA2 defaults");
            SetScoring(new(Ssim2:true));
            if(Results.Columns.Skip(19).Any(c=>c.Visibility!=Visibility.Visible||!NumericFields.Contains(c.SortMemberPath)))
                throw new Exception("SSIMULACRA2 columns");
            SetScoring(new());
            ApplyVisibility(Results,DefaultHidden());
            PersistColumns(Results);
            var fields=Results.Columns.OrderBy(c=>c.DisplayIndex).Select(c=>c.SortMemberPath).ToList();
            if(!fields.Skip(fields.IndexOf("Scores.Vmaf")).Take(3).SequenceEqual(new[]{"Scores.Vmaf","Scores.P5","Scores.P1"}))
                throw new Exception("VMAF column order");
            if(InfoButton.Content is not Grid icon || icon.Width+InfoButton.Padding.Left+InfoButton.Padding.Right>InfoButton.Width)
                throw new Exception("Info icon does not fit");
            choices["Profile.Encoder"]=new(){"libsvtav1"};
            choices["Profile.Preset"]=new(){"3"};
            RefreshHistoryView();
            if(Results.Items.Count!=0)throw new Exception("Preset filter");
            choices["Profile.Preset"]=new(){"3","4"};
            limits["Scores.Vmaf"]=new Bounds(96,null);
            limits["MiB"]=new Bounds(null,3);
            RefreshHistoryView();
            if(Results.Items.Count!=1 || ((Entry)Results.Items[0]).Profile.Crf!=26)
                throw new Exception($"Combined VMAF and size filters returned {Results.Items.Count} of {rows.Count} rows. Predicate matches {rows.Count(Filter)}.");
            ColorToggle.IsChecked=true;
            ClearAllFilters(this,new RoutedEventArgs());
            if(Results.Items.Count!=4 || Results.Tag==null)throw new Exception("Color scale and filter reset");
            ColorToggle.IsChecked=false;
            Results.SelectAll();
            if(SelectedRows().Length<4)throw new Exception("Multiple sample selection");
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            FitNow();
            if(Results.Columns[14].ActualWidth>135)throw new Exception("FFmpeg column not compact");
            StartManualSizing(Results);
            if (prefs.AutoFit || FitColumns.IsChecked == true)
                throw new Exception("Manual sizing did not disable automatic fitting");
            ApplyVisibility(Results, ["Build","FileName"]);
            PersistColumns(Results);
            ApplyVisibility(Results, null);
            ApplyVisibility(Results, prefs.HiddenHistory);
            if (Results.Columns[14].Visibility != Visibility.Collapsed ||
                Results.Columns[15].Visibility != Visibility.Collapsed ||
                Results.Columns[0].Visibility != Visibility.Visible)
                throw new Exception("History visibility was not restored");
            ApplyVisibility(Results, null);
            var manualColumn=Results.Columns[5];
            if(!Results.CanUserResizeColumns || manualColumn.MinWidth!=ManualColumnMinimum)
                throw new Exception("Manual history sizing still constrained by auto-fit");
            manualColumn.Width=52;
            Results.UpdateLayout();
            FitNow();
            if(Math.Abs(manualColumn.ActualWidth-52)>1)
                throw new Exception("Auto-fit overwrote manual history width");
            FitColumns.IsChecked=true;
            FitNow();
            FitColumns.IsChecked=false;
            Results.UpdateLayout();
            if(Math.Abs(manualColumn.ActualWidth-52)>1)
                throw new Exception("Manual history width was not restored");
            FitColumns.IsChecked=true;
            Tabs.SelectedItem=ChartsTab;
            PlotMode.SelectedIndex=1;
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            plotted="VMAF";SizePlot(rows.TakeLast(4).ToArray());
            if(traces.Count!=1 || winner==null)throw new Exception("Quality vs Size graph");
            if(Pan.IsEnabled)throw new Exception("Timeline enabled at fit");
            LegendSwitch.IsChecked=false;ToggleLegend(this,new RoutedEventArgs());
            if(LegendPane.Visibility!=Visibility.Collapsed)throw new Exception("Legend remained open");
            LegendSwitch.IsChecked=true;ToggleLegend(this,new RoutedEventArgs());
            Tabs.SelectedItem=EncoderTab;
            inventory=string.Join(", ",Enumerable.Range(1,180).Select(i=>$"test_encoder_{i:000}"));
            RefreshPlan();
            async Task<int> Lines(double width)
            {
                await ResizeClient(width);
                if(EncoderInfo.HorizontalScrollBarVisibility!=ScrollBarVisibility.Disabled ||
                   EncoderInfo.TextWrapping!=TextWrapping.Wrap || EncoderInfo.ExtentWidth>EncoderInfo.ViewportWidth+2)
                    throw new Exception("Encoder inventory overflows horizontally");
                return EncoderInfo.LineCount;
            }
            int narrow=await Lines(980);
            int wide=await Lines(1520);
            double fullWidth=EncoderInfo.ActualWidth;
            if(narrow<=wide || wide<3)throw new Exception("Encoder list did not reflow");
            SetReport("Diagnostic output");
            int split=await Lines(1520);
            if(split<=wide || !ValidationReport.IsVisible)throw new Exception("Split view did not reflow");
            ReportToggle.IsChecked=false;
            await Lines(1520);
            if(Math.Abs(EncoderInfo.ActualWidth-fullWidth)>2 || ValidationReport.IsVisible)
                throw new Exception("Full width was not restored");
            var demonstration=new BenchmarkPlan(new("libsvtav1","2",27),12,1,true,"1920x1080",30);
            StartBenchmarkReport(demonstration,@"C:\Tools\ffmpeg.exe");
            measuredLength=12;measuredFrames=360;benchmarkState="";
            AddBenchmarkRun(1,false,new(10,360,12,10485760));
            AddBenchmarkRun(2,true,new(2,360,12,10485760));
            FinishBenchmarkReport("Finished");
            await ResizeClient(980);
            if(EncoderInfo.IsVisible||ValidationReport.IsVisible||!BenchmarkTable.IsVisible||
                BenchmarkTable.Items.Count!=2||BenchMedians.Items.Count!=2||BenchDelta.Text.Length==0||
                BenchmarkTable.ActualHeight<96||BenchmarkTable.ActualWidth<760)
                throw new Exception("Compact benchmark table layout");
            StartManualSizing(BenchmarkTable);
            BenchmarkTable.Columns[2].Width=88;
            ApplyVisibility(BenchmarkTable, ["Entry.MiB"]);
            PersistColumns(BenchmarkTable);
            if (prefs.BenchmarkWidths?[2] != 88 || BenchmarkTable.Columns[5].Visibility != Visibility.Collapsed ||
                Results.Columns[5].Visibility != Visibility.Visible)
                throw new Exception("Independent benchmark column layout failed");
            ApplyVisibility(BenchmarkTable, null);
            BenchmarkTable.Items.SortDescriptions.Add(new System.ComponentModel.SortDescription(
                BenchmarkTable.Columns[2].SortMemberPath,System.ComponentModel.ListSortDirection.Ascending));
            if(((RunDisplay)BenchmarkTable.Items[0]).Entry.Number!=2||
                !BenchmarkText().Contains("2\t"+T("Detailed")+"\t"))
                throw new Exception("Benchmark sort or report text");
            await ResizeClient(1520);
            if(!EncoderInfo.IsVisible||BenchmarkTable.ActualWidth<740||!BenchmarkTable.IsVisible)
                throw new Exception("Wide benchmark layout");
            ReportToggle.IsChecked=false;
            await Lines(1520);
            if(BenchmarkTable.IsVisible||Math.Abs(EncoderInfo.ActualWidth-fullWidth)>2)
                throw new Exception("Could not hide benchmark");
            ReportToggle.IsChecked=true;
            if(BenchmarkTable.Items.Count!=2)throw new Exception("Lost benchmark rows");
            StartBenchmarkReport(demonstration,@"C:\Tools\ffmpeg.exe");
            AddBenchmarkRun(1,false,new(10,360,12,10485760));
            FinishBenchmarkReport("Stopped");
            if(BenchMedians.Items.Count!=0||BenchDelta.Text.Length!=0||BenchmarkTable.Items.Count!=1)
                throw new Exception("Stale benchmark summary");
            SetReport("GPU diagnostics");
            await Lines(1520);
            if(BenchmarkTable.IsVisible||!ValidationReport.IsVisible)throw new Exception("GPU report hidden");
            SetReport("");
            for(int i=0;i<Tabs.Items.Count;i++){
                Tabs.SelectedIndex=i;await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
        }catch(Exception ex){exitCode=1;File.WriteAllText(Path.Combine(Root,"layout-error.log"),ex.ToString());}
        Application.Current.Shutdown(exitCode);
    }
}
