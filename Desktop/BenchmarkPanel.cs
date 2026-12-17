using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using EncodeLab.Core;

namespace EncodeLab.Desktop;

public partial class MainWindow
{
    sealed record RunDisplay(BenchRow Entry,string Display);
    sealed record MedianDisplay(string Label,string Elapsed,string Fps,string Speed,string Size);
    readonly ObservableCollection<RunDisplay> benchmarkRows=new();
    static readonly string[] benchHeaders=["Run","BenchDisplay","Elapsed","BenchFps","BenchSpeedHeader","Size"];
    BenchmarkPlan? displayedPlan;
    string displayedBuild="",benchmarkState="Warmup";
    double? measuredLength;
    long? measuredFrames;
    BenchRow[] medians=[];

    void ToggleReport(object sender,RoutedEventArgs e)=>LayoutReport();
    void ReportSizeChanged(object sender,SizeChangedEventArgs e)
    {
        if(e.WidthChanged)LayoutReport();
    }
    void LayoutReport()
    {
        bool shown=ReportToggle.IsChecked==true;
        bool benchmark=shown && displayedPlan!=null;
        bool split=benchmark && EncoderWorkspace.ActualWidth>=1280;
        EncoderInfo.Visibility=benchmark && !split?Visibility.Collapsed:Visibility.Visible;
        GpuGrid.Visibility=shown && !benchmark && GpuGrid.ItemsSource!=null?Visibility.Visible:Visibility.Collapsed;
        ValidationReport.Visibility=shown && !benchmark && GpuGrid.ItemsSource==null?Visibility.Visible:Visibility.Collapsed;
        BenchmarkPanel.Visibility=benchmark?Visibility.Visible:Visibility.Collapsed;
        Grid.SetColumnSpan(EncoderInfo,shown?1:2);
        Grid.SetColumn(BenchmarkPanel,split?1:0);
        Grid.SetColumnSpan(BenchmarkPanel,split?1:2);
        BenchmarkPanel.Margin=new Thickness(split?14:0,0,0,0);
        InventoryColumn.Width=new GridLength(split?2:3,GridUnitType.Star);
        ReportColumn.Width=new GridLength(split?3:2,GridUnitType.Star);
    }
    void SetReport(string text)
    {
        displayedPlan=null;
        benchmarkRows.Clear();
        BenchMedians.ItemsSource=null;
        GpuGrid.ItemsSource=null;ValidationReport.Text=text;
        ReportToggle.Visibility=text.Length>0?Visibility.Visible:Visibility.Collapsed;
        ReportToggle.IsChecked=text.Length>0;
        LayoutReport();
    }
    void StartBenchmarkReport(BenchmarkPlan plan,string build)
    {
        displayedPlan=plan;displayedBuild=build;
        measuredLength=null;measuredFrames=null;medians=[];
        benchmarkState=plan.Warm?"Warmup":"Working";
        ValidationReport.Clear();
        benchmarkRows.Clear();
        BenchmarkTable.ItemsSource=benchmarkRows;
        BenchmarkTable.Items.SortDescriptions.Clear();
        foreach(var column in BenchmarkTable.Columns)column.SortDirection=null;
        ReportToggle.Visibility=Visibility.Visible;
        ReportToggle.IsChecked=true;
        LayoutReport();
        RenderBenchmark();
    }
    string DisplayMode(bool detailed)=>T(detailed?"Detailed":"Basic");
    void BenchmarkLanguage()
    {
        for(int i=0;i<benchHeaders.Length;i++)BenchmarkTable.Columns[i].Header=T(benchHeaders[i]);
        if(displayedPlan==null)return;
        for(int i=0;i<benchmarkRows.Count;i++){
            var row=benchmarkRows[i].Entry;
            benchmarkRows[i]=new(row,DisplayMode(row.Detailed));
        }
        RenderBenchmark();
    }
    void RenderBenchmark()
    {
        if(displayedPlan is not {} plan)return;
        var p=plan.Profile;
        var spec=Spec.For(p.Encoder)!;
        string preset=spec.Speeds.Length>1?$"   ·   {T(p.Encoder=="prores_ks"?"Profile":"PresetShort")} {p.Preset}":"";
        string quality=spec.Mode==""?"":$"   ·   {spec.Mode} {p.Crf}";
        string extra=string.IsNullOrWhiteSpace(p.Extra)?"":"   ·   "+p.Extra;
        BenchProfile.Text=p.Encoder+preset+quality+extra;
        var description=plan.Video is {} video
            ? $"{Path.GetFileName(video.Path)}   ·   {video.Width} × {video.Height}   ·   {video.Rate} fps   ·   {plan.Start}s + {plan.Length}s"
            : $"{T("Scene"+plan.Pattern)}   ·   {plan.Resolution.Replace("x"," × ")}   ·   {plan.Fps} fps   ·   {plan.Length}s";
        BenchSourceLine.Text=description;
        BenchSourceLine.ToolTip=description+Environment.NewLine+displayedBuild;
        BenchProfile.ToolTip=BenchProfile.Text+Environment.NewLine+displayedBuild;
        BenchStatus.Text=StatusDescription();
        BenchMedians.ItemsSource=medians.Select(r=>new MedianDisplay(
            string.Format(T("BenchMedian"),DisplayMode(r.Detailed)),r.TimeText+" s",r.FpsText+" fps",r.SpeedText,r.SizeText+" MiB")).ToArray();
        BenchDelta.Text=BenchRow.ElapsedChange(medians) is double change?
            $"{T("BenchDeltaLabel")}   {change:+0.00;-0.00;0.00}%":"";
        CopyBenchmark.IsEnabled=benchmarkRows.Count>0;
    }
    string StatusDescription()
    {
        if(displayedPlan==null)return "";
        var state=benchmarkState==""?"":T(benchmarkState);
        if(measuredFrames is not long frames)return state;
        var count=string.Format(T("BenchCount"),benchmarkRows.Count,displayedPlan.Timed);
        return (state==""?"":state+"   ·   ")+count+$"   ·   {T(displayedPlan.Warm?"WarmDone":"ColdDone")}   ·   {frames:N0} {T("FrameCount")}   ·   {measuredLength:F3} s";
    }
    void AddBenchmarkRun(int number,bool detailed,BenchMeasurement reading)
    {
        var row=new RunDisplay(BenchRow.Timed(number,detailed,reading),DisplayMode(detailed));
        benchmarkRows.Add(row);
        BenchStatus.Text=StatusDescription();
        CopyBenchmark.IsEnabled=true;
        if(BenchmarkTable.IsVisible && BenchmarkTable.Items.SortDescriptions.Count==0)BenchmarkTable.ScrollIntoView(row);
    }
    void FinishBenchmarkReport(string state)
    {
        benchmarkState=state;
        if(state=="Finished")medians=BenchRow.Medians(benchmarkRows.Select(r=>r.Entry));
        RenderBenchmark();
    }
    string BenchmarkText()
    {
        var lines=new List<string>{BenchProfile.Text,BenchSourceLine.Text,displayedBuild,BenchStatus.Text,
            string.Join('\t',benchHeaders.Select(T))};
        foreach(RunDisplay row in BenchmarkTable.Items)lines.Add(row.Entry.TabSeparated(row.Display,T("Median")));
        foreach(var row in medians)lines.Add(row.TabSeparated(DisplayMode(row.Detailed),T("Median")));
        if(BenchDelta.Text.Length>0)lines.Add(BenchDelta.Text);
        if(benchmarkState=="Finished")lines.Add(T("Repeat"));
        return string.Join(Environment.NewLine,lines);
    }
    void CopyBenchmarkClick(object sender,RoutedEventArgs e)
    {
        try{Clipboard.SetText(BenchmarkText());if(current==null)Status.Text=T("ReportCopied");}
        catch(Exception error){Log(error.Message);if(current==null)Status.Text=T("Failed");}
    }
}
