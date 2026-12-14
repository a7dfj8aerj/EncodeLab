using EncodeLab.Core;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path=System.IO.Path;

namespace EncodeLab.Desktop;
public partial class MainWindow
{
    sealed record Trace(string Label,string Detail,PointScore[] Values,Entry[] Samples,Brush Color)
    {
        public TextBlock ScoreText {get;}=new(){FontSize=12,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap};
        public Ellipse Cursor {get;}=new(){Width=9,Height=9,Fill=Color,Stroke=Brushes.White,StrokeThickness=1,IsHitTestVisible=false};
    }
    readonly List<Trace> traces=new();
    readonly List<(Point Position,Entry Row)> hits=new();
    string plotted="",axis="",chartSummary="";
    bool switchingPlot;
    int seriesVersion;
    double chartLeft,chartWidth,xMin,xMax,yMin,yMax,chartHeight;
    Entry? winner;
    readonly HashSet<Entry> knees=new();
    double? goal;
    bool BySize=>PlotMode.SelectedIndex>0;
    bool ByRate=>PlotMode.SelectedIndex==2;
    static Brush Ink(int index)
    {
        // Golden-angle rotation keeps adjacent series distinguishable on the dark plot.
        double h=(index*137.508+168)%360/60;
        double m=1-Math.Abs(h%2-1);
        (double r,double g,double b)=h switch{
            <1=>(1d,m,0d),<2=>(m,1d,0d),<3=>(0d,1d,m),<4=>(0d,m,1d),<5=>(m,0d,1d),_=>(1d,0d,m)};
        var ink=new SolidColorBrush(Color.FromRgb((byte)(95+160*r),(byte)(95+160*g),(byte)(95+160*b)));
        ink.Freeze();return ink;
    }
    void PlotOption(object sender,SelectionChangedEventArgs e)
    {
        if(initializing||switchingPlot)return;
        SyncPlot();
    }
    void SyncPlot()
    {
        switchingPlot=true;
        try{
            string metric=PlotMetric.SelectedItem as string??"VMAF";
            var names=BySize?MetricNames:MetricNames[..3];
            PlotMetric.ItemsSource=names;
            PlotMetric.SelectedItem=names.Contains(metric)?metric:"VMAF";
            FloorPanel.Visibility=BySize?Visibility.Visible:Visibility.Collapsed;
            PlotFloor.Text=PlotMetric.SelectedItem as string==ScoreName?Threshold.Text:(PlotMetric.SelectedItem as string) switch{
                "PSNR"=>"38","SSIM"=>"0.98","VMAF P1"=>"85","VMAF P5"=>"90",_=>"95"};
        }finally{switchingPlot=false;}
        ResetCurve();RefreshButtons();
    }
    void FloorChanged(object sender,TextChangedEventArgs e)
    {
        if(!initializing&&!switchingPlot&&BySize)ResetCurve();
    }
    void ResetCurve()
    {
        seriesVersion++;
        traces.Clear();hits.Clear();Legend.Children.Clear();Chart.Children.Clear();
        winner=null;knees.Clear();goal=null;
        Readout.Text="";PlotWarning.Visibility=Visibility.Collapsed;
        int count=Results.SelectedItems.Count;
        PlotHint.Text=count==0?T("PlotTip"):BySize&&count==1?T("AutoClip"):$"{count} {T("Picked")}";
    }
    void Warning(string message)
    {
        if(PlotWarning.Visibility==Visibility.Visible)PlotWarning.Text+="   ·   "+message;
        else { PlotWarning.Text=message; PlotWarning.Visibility=Visibility.Visible; }
    }
    static string Label(Entry r)=>$"{r.Profile.Encoder}  /  {r.Profile.Preset}";
    static string DescribeSample(Entry r)=>$"{r.Source}\n{r.Interval}   {Label(r)}   {r.Setting}   {r.Profile.Extra}\n{r.Build}\n{r.Stamp}";
    async void MakePlot(object sender,RoutedEventArgs e)
    {
        Entry[] anchors=SelectedRows();
        if(anchors.Length==0)return;
        ResetCurve();
        plotted=(string)PlotMetric.SelectedItem;
        if(BySize){SizePlot(anchors);return;}
        if(tools==null)return;
        if(plotted=="VMAF"&&!tools.Vmaf){Warning(T("NoVmaf"));return;}
        int version=seriesVersion;
        bool mixed=anchors.Any(row=>!Insights.SameFootage(row,anchors[0]));
        if(mixed)Warning(T("Mixed"));
        axis=T(mixed?"RelativeTime":"SourceTime");
        var log=new Progress<string>(Log);
        await Work("Scoring",async token=>{
            int missing=0;
            for(int i=0;i<anchors.Length;i++)
            {
                var row=anchors[i];
                token.ThrowIfCancellationRequested();
                Status.Text=$"{T("Scoring")}  {i+1}/{anchors.Length}";
                if(!File.Exists(row.Source)||!File.Exists(row.FileName)||row.Scores==null){missing++;continue;}
                PointScore[] values;
                var progress=new QualityProgress(row.Clip.Length);
                try{values=await MeasureLive(progress,()=>Analysis.Curve(tools,row,plotted,token,log,progress));}
                catch(Exception ex) when(ex is not OperationCanceledException){missing++;Log(ex.Message);continue;}
                if(version!=seriesVersion)return;
                if(mixed)for(int j=0;j<values.Length;j++)values[j]=values[j] with{Time=values[j].Time-row.Clip.Start};
                var caption=$"{Label(row)} · {row.Setting} · {row.Interval}"+(mixed?" · "+row.FileLabel:"");
                traces.Add(new Trace(caption,DescribeSample(row),values,[row],Ink(i)));
            }
            if(version!=seriesVersion)return;
            if(missing>0)Warning($"{missing}  {T("Skipped")}");
            if(traces.Count==0)return;
            PlotHint.Text=$"{traces.Count}  ·  {anchors[0].FileLabel}";
            var lowest=traces.SelectMany(t=>t.Values).MinBy(p=>p.Score)!;
            chartSummary=$"{plotted}    {T("Weakest")} {lowest.Score:G6} @ {lowest.Time:F3}s";
            PrepareChart();
        });
    }
    void SizePlot(Entry[] selected)
    {
        if(!double.TryParse(PlotFloor.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out var threshold)||
           !double.IsFinite(threshold)||threshold<0||plotted=="SSIM"&&threshold>1||plotted.StartsWith("VMAF")&&threshold>100)
        {Warning(T("ScoreInput"));return;}
        goal=threshold;
        var anchor=selected[0];
        if(selected.Any(r=>!Insights.SameFootage(r,anchor))){Warning(T("OnlySame"));return;}
        var pool=selected.Length>1?selected:Results.Items.Cast<Entry>().Where(r=>Insights.SameFootage(r,anchor)).ToArray();
        var valid=pool.Where(r=>r.Bytes>0 && r.Metric(plotted) is double value && double.IsFinite(value)).ToArray();
        if(valid.Length==0){Warning(T("NoPoints"));return;}
        if(valid.Length<pool.Length)Warning($"{pool.Length-valid.Length}  {T("Unscored")}");
        if(valid.Select(r=>r.Scorer??r.Build).Distinct(StringComparer.OrdinalIgnoreCase).Count()>1)Warning(T("ScorerWarning"));
        axis=ByRate?T("SampleRate"):T("Size");
        winner=Insights.Smallest(valid,plotted,threshold);
        foreach(var group in valid.GroupBy(r=>(r.Profile.Encoder,r.Profile.Preset,r.Profile.Extra,r.Build,r.Scorer)))
        {
            var samples=group.OrderBy(r=>r.Bytes).ToArray();
            var knee=Insights.Knee(samples,plotted);
            if(knee!=null)knees.Add(knee);
            var row=samples[0];
            traces.Add(new Trace(Label(row)+"  ·  "+samples.Length+" "+T("Points"),
                row.Build+"\n"+row.Profile.Extra+"\n"+row.Interval,
                samples.Select(r=>new PointScore(Insights.Size(r,ByRate),r.Metric(plotted)!.Value)).ToArray(),samples,Ink(traces.Count)));
        }
        PlotHint.Text=$"{anchor.FileLabel} · {anchor.Interval}";
        chartSummary=(winner==null?T("NoMatch"):$"{T("BestSize")}  {Label(winner)}  {winner.Setting}  ·  {winner.MiB:F3} MiB  ·  {plotted} {winner.Metric(plotted):G6}")+
            "    |    "+(knees.Count>0?T("KneeKey"):T("NoKnee"));
        PrepareChart();
    }
    void PrepareChart()
    {
        foreach(var t in traces)
        {
            var item=new StackPanel{Margin=new Thickness(3,3,6,9),ToolTip=t.Detail};
            item.Children.Add(new TextBlock{Text="●  "+t.Label,Foreground=t.Color,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
            if(BySize){
                var k=t.Samples.FirstOrDefault(knees.Contains);
                t.ScoreText.Text=k==null?string.Join(", ",t.Samples.Select(r=>r.Setting)):$"{T("Knee")}   {k.Setting}   ·   {k.MiB:F3} MiB";
            }else{
                t.ScoreText.Text=$"{T("Average")} {t.Values.Average(p=>p.Score):G6}   ·   {T("Weakest")} {t.Values.Min(v=>v.Score):G6}";
            }
            item.Children.Add(t.ScoreText);Legend.Children.Add(item);
        }
        Readout.Text=chartSummary;
        DrawCurve();
    }
    void ResizePlot(object sender,SizeChangedEventArgs e)=>DrawCurve();
    double X(double x)=>chartLeft+(x-xMin)*chartWidth/(xMax-xMin);
    double Y(double y)=>22+(double.IsFinite(y)?(yMax-y)*chartHeight/(yMax-yMin):0);
    void DrawCurve()
    {
        if(Chart==null||traces.Count==0)return;
        Chart.Children.Clear();hits.Clear();
        chartLeft=72;chartWidth=Chart.ActualWidth-112;chartHeight=Chart.ActualHeight-66;
        if(chartWidth<35||chartHeight<10)return;
        var all=traces.SelectMany(t=>t.Values);
        xMin=all.Min(p=>p.Time);xMax=all.Max(p=>p.Time);
        if(xMin==xMax){var pad=Math.Max(.01,xMin*.05);xMin-=pad;xMax+=pad;}
        else if(BySize){double pad=(xMax-xMin)*.04;xMax+=pad;xMin-=pad;}
        var scores=all.Select(p=>p.Score).Where(double.IsFinite);
        yMin=scores.DefaultIfEmpty(0).Min();yMax=scores.DefaultIfEmpty(1).Max();
        double margin=Math.Max(.0001,(yMax-yMin)*.08);
        yMax+=margin;yMin-=margin;
        void TextAt(string value,double x,double y,Brush? ink=null){
            var label=new TextBlock{Foreground=ink??Brushes.White,FontSize=11,Text=value,IsHitTestVisible=false};
            Canvas.SetLeft(label,x);Canvas.SetTop(label,y);Chart.Children.Add(label);
        }
        TextAt(plotted,2,0,Brushes.Turquoise);TextAt(axis,chartLeft+chartWidth/2-35,Chart.ActualHeight-16);
        int ticks=chartHeight>=110?4:2;
        for(int i=0;i<=ticks;i++){
            double part=(double)i/ticks,y=22+part*chartHeight;
            Chart.Children.Add(new Line{X1=chartLeft,X2=chartLeft+chartWidth,Y1=y,Y2=y,Stroke=Brushes.SlateGray,Opacity=.46});
            TextAt(scores.Any()?(yMax-part*(yMax-yMin)).ToString("G6"):(i==0?"∞":""),2,y-8);
        }
        for(int i=0;i<=4;i++)TextAt((xMin+(xMax-xMin)*i/4).ToString("G5"),chartLeft+chartWidth*i/4-15,chartHeight+28);
        if(goal is double floor&&floor>=yMin&&floor<=yMax)
            Chart.Children.Add(new Line{X1=chartLeft,X2=chartLeft+chartWidth,Y1=Y(floor),Y2=Y(floor),Stroke=Brushes.Gold,StrokeDashArray=new DoubleCollection{4,4}});
        foreach(var t in traces)
        {
            var path=new PointCollection(t.Values.Length);
            foreach(var v in t.Values)path.Add(new Point(X(v.Time),Y(v.Score)));
            path.Freeze();
            Chart.Children.Add(new Polyline{Stroke=t.Color,StrokeThickness=1.6,Points=path,IsHitTestVisible=false});
            if(!BySize){
                Chart.Children.Add(t.Cursor);
                var low=t.Values.MinBy(a=>a.Score)!;
                Move(t.Cursor,X(low.Time),Y(low.Score));continue;
            }
            for(int i=0;i<t.Samples.Length;i++){
                var row=t.Samples[i];var pt=path[i];bool best=winner==row;
                hits.Add((pt,row));
                var dot=new Ellipse{Width=best?14:9,Height=best?14:9,Fill=t.Color,Stroke=best?Brushes.Gold:Brushes.White,StrokeThickness=best?3:1};
                Move(dot,pt.X,pt.Y);Chart.Children.Add(dot);
                if(knees.Contains(row))TextAt("◆",pt.X-5,pt.Y-20,Brushes.Gold);
            }
        }
    }
    static void Move(Ellipse dot,double x,double y){Canvas.SetLeft(dot,x-dot.Width/2);Canvas.SetTop(dot,y-dot.Height/2);}
    void InspectPoint(object sender,MouseEventArgs e)
    {
        if(traces.Count==0||chartWidth<=0||chartHeight<=0)return;
        var mouse=e.GetPosition(Chart);
        if(BySize){
            if(hits.Count==0)return;
            var hit=hits.MinBy(h=>(h.Position-mouse).LengthSquared);
            var r=hit.Row;
            Readout.Text=(mouse-hit.Position).Length>22?chartSummary:
                $"{Label(r)}   ·   {r.Setting}   ·   {plotted} {r.Metric(plotted):G6}   ·   {r.MiB:F3} MiB   ·   ~{Insights.Size(r,true):N1} kb/s   ·   {r.Seconds:F2}s    {r.Profile.Extra}";
            return;
        }
        double time=xMin+(xMax-xMin)*Math.Clamp((mouse.X-chartLeft)/chartWidth,0,1);
        Readout.Text=$"{time:F3}s    |    {chartSummary}";
        foreach(var trace in traces)
        {
            var v=trace.Values;
            if(time<v[0].Time-1e-6||time>v[^1].Time+1e-6){trace.ScoreText.Text="—";trace.Cursor.Visibility=Visibility.Hidden;continue;}
            int lo=0,hi=v.Length-1;
            while(lo<hi){int m=(lo+hi)/2;if(v[m].Time<time)lo=m+1;else hi=m;}
            if(lo>0&&Math.Abs(v[lo-1].Time-time)<Math.Abs(v[lo].Time-time))lo--;
            trace.ScoreText.Text=$"#{lo+1}   ·   {plotted}  {v[lo].Score:G6}   ·   {v[lo].Time:F3}s";
            trace.Cursor.Visibility=Visibility.Visible;
            Move(trace.Cursor,X(v[lo].Time),Y(v[lo].Score));
        }
    }
}
