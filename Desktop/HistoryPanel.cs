using EncodeLab.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
namespace EncodeLab.Desktop;

public partial class MainWindow
{
    readonly DispatcherTimer fitTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(130)};
    static readonly string[] MetricNames=["VMAF","SSIM","PSNR","VMAF P1","VMAF P5"];
    void LoadHistoryPanel()
    {
        fitTimer.Tick+=(_,_)=>{fitTimer.Stop();FitNow();};
        rows.CollectionChanged+=(_,_)=>ScheduleFit();
        FitColumns.IsChecked=prefs.AutoFit;
        RestoreWidths();
        Results.CanUserResizeColumns=!prefs.AutoFit;
        Results.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((_,e)=>{
            if(e.VerticalChange!=0 && Results.IsVisible)ScheduleFit();
        }));
    }
    void RestoreWidths()
    {
        if(!prefs.AutoFit && prefs.Widths is {} widths && widths.Length==Results.Columns.Count)
            for(int i=0;i<widths.Length;i++)Results.Columns[i].Width=Math.Clamp(widths[i],40,2000);
    }
    void StoreWidths()
    {
        if(!prefs.AutoFit) prefs=prefs with{Widths=Results.Columns.Select(c=>Math.Max(40,c.ActualWidth)).ToArray()};
    }
    void ChangeFit(object sender,RoutedEventArgs args)
    {
        if(initializing)return;
        StoreWidths();
        prefs=prefs with{AutoFit=FitColumns.IsChecked==true};
        Results.CanUserResizeColumns=!prefs.AutoFit;
        RestoreWidths();ScheduleFit();Save();
    }
    void GridReady(object sender,RoutedEventArgs args)=>ScheduleFit();
    void GridChanged(object sender,SizeChangedEventArgs args)=>ScheduleFit();
    void ScheduleFit()
    {
        if(initializing||!Results.IsLoaded)return;
        fitTimer.Stop();fitTimer.Start();
    }

    void FitNow()
    {
        if(!Results.IsVisible||Results.ActualWidth<100)return;
        var columns=Results.Columns;
        double dpi=VisualTreeHelper.GetDpi(Results).PixelsPerDip;
        var cell=new Typeface(Results.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
        var title=new Typeface(Results.FontFamily,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        var cache=new Dictionary<string,double>();
        double Width(string value,bool heading=false){
            if(!heading && cache.TryGetValue(value,out var length))return Math.Ceiling(length)+21;
            double size=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                heading?title:cell,heading?12:Results.FontSize,Brushes.Black,dpi).WidthIncludingTrailingWhitespace;
            if(!heading)cache[value]=size;
            return Math.Ceiling(size)+(heading?36:21);
        }
        double[] sizes=columns.Select(c=>Width(c.Header?.ToString()??"",true)).ToArray();
        for(int i=0;i<columns.Count;i++)columns[i].MinWidth=sizes[i];
        if(!prefs.AutoFit)return;
        // Measure the realized viewport plus a small leading sample. Avoid scanning years of history on resize.
        var panel=FindVisual<ScrollViewer>(Results);
        int start=panel?.CanContentScroll==true?(int)panel.VerticalOffset:(int)((panel?.VerticalOffset??0)/Results.RowHeight);
        int n=(int)Math.Ceiling(Results.ActualHeight/Results.RowHeight)+6;
        var ids=Enumerable.Range(0,Math.Min(100,Results.Items.Count)).Concat(
            Enumerable.Range(Math.Max(0,start-2),n).Where(i=>i<Results.Items.Count)).Distinct();
        foreach(int index in ids)
        {
            if(Results.Items[index] is not Entry row)continue;
            var values=Insights.Fields(row);
            values[0]=row.FileLabel;
            for(int i=0;i<14;i++)sizes[i]=Math.Max(sizes[i],Width(values[i]));
        }
        sizes[0]=Math.Clamp(sizes[0],Math.Max(115,columns[0].MinWidth),Math.Max(400,columns[0].MinWidth));
        sizes[14]=Math.Max(96,sizes[14]);
        sizes[15]=Math.Max(125,sizes[15]);
        double room=Results.ActualWidth-SystemParameters.VerticalScrollBarWidth-5-sizes.Sum();
        if(room<0)sizes[0]=Math.Max(Math.Max(110,columns[0].MinWidth),sizes[0]+room);
        else sizes[15]+=Math.Min(room,Math.Max(0,315-sizes[15]));
        for(int i=0;i<sizes.Length;i++)if(Math.Abs(columns[i].ActualWidth-sizes[i])>.5)columns[i].Width=sizes[i];
    }
    static TChild? FindVisual<TChild>(DependencyObject root) where TChild:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is TChild match)return match;
            if(FindVisual<TChild>(child) is {} hit)return hit;
        }
        return null;
    }
    Entry[] SelectedRows()
    {
        var picked=Results.SelectedItems.Cast<Entry>().ToHashSet();
        return Results.Items.Cast<Entry>().Where(picked.Contains).ToArray();
    }
    void ChooseExport(object sender,RoutedEventArgs args)
    {
        ExportAll.Header=$"{T("Filtered")} ({Results.Items.Count})";
        ExportSelected.Header=$"{T("Selection")} ({Results.SelectedItems.Count})";
        ExportSelected.IsEnabled=Results.SelectedItems.Count>0;
        ExportAll.IsEnabled=Results.Items.Count>0;
        ExportButton.ContextMenu.PlacementTarget=ExportButton;
        ExportButton.ContextMenu.Placement=PlacementMode.Bottom;
        ExportButton.ContextMenu.IsOpen=true;
    }
    void ExportHistory(object sender,RoutedEventArgs args)
    {
        Entry[] data=sender==ExportSelected?SelectedRows():Results.Items.Cast<Entry>().ToArray();
        if(data.Length==0)return;
        var dialog=new SaveFileDialog{Title=T("Export"),Filter=T("TextFiles")+"|*.txt",DefaultExt=".txt",AddExtension=true,
            FileName="EncodeLab-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",OverwritePrompt=true};
        if(dialog.ShowDialog(this)!=true)return;
        try{
            if(!dialog.FileName.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))throw new IOException(T("TextFiles"));
            File.WriteAllText(dialog.FileName,Insights.Text(data,Results.Columns.Select(c=>c.Header.ToString()??"")),new UTF8Encoding(true));
            Status.Text=T("Exported")+"  "+dialog.FileName;
        }catch(Exception ex){Log(ex.Message);Status.Text=T("Failed");}
    }
}
