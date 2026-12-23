using System.Windows.Documents;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using EncodeLab.Core;

namespace EncodeLab.Desktop;

public sealed class ResultColor : IMultiValueConverter
{
    static readonly Brush[] Ramp=Enumerable.Range(0,101).Select(index=>{
        Color color=index<=50
            ? Color.FromArgb(89,235,(byte)(65+index*3),60)
            : Color.FromArgb(89,(byte)(235-4*(index-50)),(byte)(215-(index-50)),76);
        var brush=new SolidColorBrush(color);
        brush.Freeze();
        return (Brush)brush;
    }).ToArray();

    public object Convert(object[] values,Type type,object parameter,CultureInfo culture)
    {
        if(values is [Entry row, string field, false, Dictionary<string,(double Low,double High)> ranges]
            && ranges.TryGetValue(field,out var range)
            && HistoryTools.Value(row,field) is double value
            && HistoryTools.Rank(field,value,range.Low,range.High) is double rank)
            return Ramp[(int)Math.Round(rank*100)];
        return Brushes.Transparent;
    }
    public object[] ConvertBack(object value,Type[] types,object parameter,CultureInfo culture)
        =>throw new NotSupportedException();
}

public partial class MainWindow
{
    static readonly string[] ColoredFields=["Scores.Vmaf","Scores.P1","Scores.P5","Scores.Ssim","Scores.Psnr",..SsimFields,"MiB","Seconds"];
    static readonly string[] NumericFields=[..ColoredFields,"Profile.Crf","Jobs"];
    readonly Dictionary<string,Bounds> limits=new();
    readonly Dictionary<string,Button> filters=new();
    bool historyReady;

    void InitializeHistoryTools()
    {
        // Keep storage and export indices stable for older lists and width preferences.
        Results.Columns[7].DisplayIndex=6;
        Results.Columns[16].DisplayIndex=1;
        for(int i=0;i<3;i++)Results.Columns[19+i].DisplayIndex=9+i;
        Results.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(SampleReleased),true);
        ColorToggle.IsChecked=prefs.ColorScale;
        historyReady=true;
        rows.CollectionChanged+=(_,_)=>UpdateColors();
        UpdateColors();
    }

    void ColorChanged(object sender,RoutedEventArgs e)
    {
        if(!historyReady)return;
        prefs=prefs with{ColorScale=ColorToggle.IsChecked==true};
        UpdateColors();
        if(ready)Save();
    }

    void UpdateColors()
    {
        if(!prefs.ColorScale){Results.Tag=null;return;}
        var ranges=new Dictionary<string,(double Low,double High)>();
        foreach(Entry row in Results.Items)
        foreach(var field in ColoredFields)
        {
            if(HistoryTools.Value(row,field) is not double value || !double.IsFinite(value))continue;
            ranges[field]=ranges.TryGetValue(field,out var range)
                ? (Math.Min(value,range.Low),Math.Max(value,range.High)) : (value,value);
        }
        Results.Tag=ranges;
    }

    bool PassesRanges(Entry row)=>limits.All(pair=>pair.Value.Includes(HistoryTools.Value(row,pair.Key)));

    void RefreshHistoryView()
    {
        ((System.ComponentModel.ICollectionView)Results.ItemsSource).Refresh();
        foreach(var (key,button) in filters)
        {
            bool active=choices.ContainsKey(key)||limits.ContainsKey(key)||key=="Clip.Start"&&selectedClips!=null;
            button.Background=active?new SolidColorBrush(Color.FromRgb(19,96,170)):Brushes.Transparent;
            button.Foreground=active?Brushes.White:Results.Foreground;
        }
        ClearFilters.Visibility=choices.Count>0||selectedClips!=null||limits.Count>0 || SearchBox.Text.Length>0 ? Visibility.Visible:Visibility.Collapsed;
        UpdateColors();
        ScheduleFit();
        RefreshButtons();
        Summarize();
        ResetCurve();
    }

    void ClearAllFilters(object sender,RoutedEventArgs e)
    {
        choices.Clear();limits.Clear();selectedClips=null;
        if(SearchBox.Text.Length==0)RefreshHistoryView();
        else SearchBox.Clear();
    }

    void FilterLoaded(object sender,RoutedEventArgs e)
    {
        var button=(Button)sender;
        if(button.TemplatedParent is not DataGridColumnHeader {Column:{} column} ||
            !Results.Columns.Contains(column) || (column.SortMemberPath is not ("Clip.Start" or "Profile.Encoder" or "Profile.Preset")&&!NumericFields.Contains(column.SortMemberPath)))return;
        string key=column.SortMemberPath;
        if(button.TemplatedParent is DataGridColumnHeader header&&key.StartsWith("Scores."))header.ToolTip=T("MetricTip");
        filters[key]=button;
        button.Tag=key;
        button.Visibility=Visibility.Visible;
        button.ToolTip=T("FilterValues")+" · "+column.Header;
        if(limits.ContainsKey(key)||choices.ContainsKey(key)||key=="Clip.Start"&&selectedClips!=null){button.Background=new SolidColorBrush(Color.FromRgb(19,96,170));button.Foreground=Brushes.White;}
    }

    readonly Dictionary<string,HashSet<string>> choices=new();
    static string Choice(Entry row,string key)=>key=="Profile.Encoder"?row.Profile.Encoder:row.Profile.Preset;
    bool PassesChoices(Entry r)=>choices.All(pair=>pair.Value.Contains(Choice(r,pair.Key)));
    void ChooseValues(Button button,string key){
        var menu=new ContextMenu{PlacementTarget=button};
        var values=rows.Select(r=>Choice(r,key)).Distinct().OrderBy(s=>s).ToArray();
        var selected=new HashSet<string>(choices.GetValueOrDefault(key)??new HashSet<string>(values));
        var checks=new List<MenuItem>();
        void Apply(){
            if(selected.Count==values.Length)choices.Remove(key);else choices[key]=selected;
            foreach(var check in checks)check.IsChecked=selected.Contains((string)check.Tag);
            RefreshHistoryView();
        }
        foreach(var label in new[]{"ClipAll","ClearClips","ResetFilter"}){
            var option=new MenuItem{Header=T(label),StaysOpenOnClick=label!="ResetFilter"};
            option.Click+=(_,_)=>{selected.Clear();if(label!="ClearClips")selected.UnionWith(values);Apply();};
            menu.Items.Add(option);
        }
        foreach(var value in values){
            var check=new MenuItem{Header=value.Replace("_","__"),Tag=value,IsCheckable=true,IsChecked=selected.Contains(value),StaysOpenOnClick=true};
            check.Click+=(_,_)=>{if(check.IsChecked)selected.Add(value);else selected.Remove(value);Apply();};
            menu.Items.Add(check);checks.Add(check);
        }
        menu.IsOpen=true;
    }
    void OpenRange(object sender,RoutedEventArgs e)
    {
        e.Handled=true;
        var button=(Button)sender;
        if(button.Tag is not string key)return;
        if(key is "Profile.Encoder" or "Profile.Preset"){ChooseValues(button,key);return;}
        if(key=="Clip.Start"){ChooseClips(button);return;}
        var values=rows.Select(r=>HistoryTools.Value(r,key)).OfType<double>().Where(double.IsFinite).ToArray();
        var old=limits.GetValueOrDefault(key,new Bounds(null,null));
        double min=Math.Min(values.DefaultIfEmpty(0).Min(),old.Low??double.PositiveInfinity);
        double max=Math.Max(values.DefaultIfEmpty(0).Max(),old.High??double.NegativeInfinity);
        int precision=HistoryTools.Precision(key);
        var panel=new StackPanel {Width=290};
        var popup=new Popup {PlacementTarget=button,Placement=PlacementMode.Bottom,StaysOpen=false,
            Child=new Border {Child=panel,Background=SystemColors.WindowBrush,BorderBrush=SystemColors.ActiveBorderBrush,
                BorderThickness=new Thickness(1),Padding=new Thickness(14)}};
        TextElement.SetForeground(panel,SystemColors.WindowTextBrush);
        panel.Children.Add(new TextBlock {Text=button.ToolTip.ToString(),FontWeight=FontWeights.SemiBold});
        var labels=new DockPanel{Margin=new Thickness(0,10,0,4)};
        var lowLabel=new TextBlock();
        var highLabel=new TextBlock{TextAlignment=TextAlignment.Right};
        labels.Children.Add(lowLabel);
        labels.Children.Add(highLabel);
        panel.Children.Add(labels);
        const double travel=264;
        var track=new Canvas{Height=36,Background=Brushes.Transparent};
        var rail=new Border{Height=5,Width=travel,Background=Brushes.LightGray};
        var fill=new Border{Height=5,Background=Brushes.SteelBlue};
        Canvas.SetLeft(rail,13);
        Canvas.SetTop(rail,15);
        Canvas.SetTop(fill,15);
        track.Children.Add(rail);
        track.Children.Add(fill);
        panel.Children.Add(track);
        double low=old.Low??min,high=old.High??max;
        double Position(double v)=>max==min?0:travel*(v-min)/(max-min);
        Thumb Handle()
        {
            var thumb=new Thumb{Width=13,Height=25,Cursor=Cursors.SizeWE,Background=Brushes.SteelBlue};
            Canvas.SetTop(thumb,5);
            track.Children.Add(thumb);
            return thumb;
        }
        var left=Handle();
        var right=Handle();
        void Draw()
        {
            Canvas.SetLeft(left,Position(low));
            Canvas.SetLeft(right,13+Position(high));
            Canvas.SetLeft(fill,13+Position(low));
            fill.Width=Position(high)-Position(low);
            lowLabel.Text=T("Minimum")+" "+low.ToString("F"+precision);
            highLabel.Text=T("Maximum")+" "+high.ToString("F"+precision);
        }
        void Move(bool lower,double x)
        {
            if(max<=min)return;
            double value=Math.Round(min+Math.Clamp(x/travel,0,1)*(max-min),precision);
            if(lower)low=Math.Min(value,high);
            else high=Math.Max(value,low);
            Draw();
            if(low==min && high==max)limits.Remove(key);
            else limits[key]=new Bounds(low==min?null:low,high==max?null:high);
            RefreshHistoryView();
        }
        left.DragDelta+=(_,_)=>Move(true,Mouse.GetPosition(track).X-6.5);
        right.DragDelta+=(_,_)=>Move(false,Mouse.GetPosition(track).X-19.5);
        Draw();
        var reset=new Button{Content=T("ResetFilter"),Margin=new Thickness(0,6,0,0)};
        reset.Click+=(_,_)=>{limits.Remove(key);popup.IsOpen=false;RefreshHistoryView();};
        panel.Children.Add(reset);
        popup.IsOpen=true;
    }

    TextBlock? pressedLink;
    Point pressedAt;
    void SamplePressed(object sender,MouseButtonEventArgs e)
    {
        pressedLink=Keyboard.Modifiers==ModifierKeys.None && e.ClickCount==1 ? (TextBlock)sender : null;
        pressedAt=e.GetPosition(Results);
    }

    void SampleReleased(object sender,MouseButtonEventArgs e)
    {
        var link=pressedLink;
        pressedLink=null;
        if(e.ChangedButton!=MouseButton.Left || Keyboard.Modifiers!=ModifierKeys.None ||
            link is not TextBlock {DataContext:Entry row} text)return;
        Point point=e.GetPosition(Results);
        if((point-pressedAt).Length>SystemParameters.MinimumHorizontalDragDistance ||
            !ReferenceEquals(Results.InputHitTest(point),text))return;
        Dispatcher.InvokeAsync(()=>OpenSample(row,text.Tag as string=="folder"));
    }

    async void OpenSample(Entry row,bool folder)
    {
        if(folder){RevealSample(row);return;}
        if(!await CheckLocation(row.FileName))return;
        if(!Path.GetExtension(row.FileName).Equals(".mkv",StringComparison.OrdinalIgnoreCase))
        {Status.Text=T("NoPath");return;}
        try{using var player=Process.Start(new ProcessStartInfo(row.FileName){UseShellExecute=true});}
        catch(Exception error){Log(error.Message);Status.Text=T("Failed");}
    }
}
