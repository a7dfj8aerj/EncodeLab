using EncodeLab.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace EncodeLab.Desktop;
public partial class MainWindow
{
    async Task<bool> EnsureTools()
    {
        if(current!=null)return false;
        if(tools!=null&&File.Exists(tools.FFmpeg)&&File.Exists(tools.FFprobe))return true;
        var select=new OpenFileDialog{Title=T("Tools"),Filter="FFmpeg|ffmpeg.exe"};
        if(select.ShowDialog(this)!=true)return false;
        var previous=tools;
        await LoadTools(select.FileName);
        return !ReferenceEquals(previous,tools) && tools?.FFmpeg==select.FileName && File.Exists(tools.FFprobe);
    }
    async void OpenMediaInfo(object sender,RoutedEventArgs args)
    {
        if(source==null||!File.Exists(source.Path)){Status.Text=T("NoPath");return;}
        string file=source.Path;
        try{
            bool pick=sender!=MediaInfo || System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift);
            var exe=pick?null:new[]{prefs.MediaInfoPath,Path.Combine(Root,"Tools","MediaInfo.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"MediaInfo","MediaInfo.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"MediaInfo","MediaInfo.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","MediaInfo","MediaInfo.exe")}
                .FirstOrDefault(path=>Path.IsPathFullyQualified(path??"")&&File.Exists(path));
            if(exe==null){
                var choose=new OpenFileDialog{Title=T("PickMedia"),Filter="MediaInfo|MediaInfo.exe|Windows (*.exe)|*.exe"};
                if(choose.ShowDialog(this)!=true)return;
                exe=choose.FileName;
            }
            if(MediaInspector.IsConsole(exe)){
                var report=new MediaReport(file,T){Owner=this};
                if(!await report.ShowReport(exe,file,Log))return;
            }else{
                var launch=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)!};
                launch.ArgumentList.Add(file);
                using var viewer=Process.Start(launch)??throw new IOException(T("MediaFailure"));
                // An existing GUI instance may accept the file and let the launcher exit successfully.
                using var grace=new CancellationTokenSource(750);
                try{
                    await viewer.WaitForExitAsync(grace.Token);
                    if(viewer.ExitCode!=0)throw new IOException($"MediaInfo.exe ({viewer.ExitCode})");
                }catch(OperationCanceledException) when(grace.IsCancellationRequested){}
            }
            if(IsLoaded){prefs=prefs with{MediaInfoPath=exe};Save();}
        }catch(Exception ex){
            Log(ex.Message);
            if(IsLoaded)MessageBox.Show(this,ex.Message+Environment.NewLine+T("ChangeMediaHint"),
                T("MediaFailure"),MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }
    void SourceResized(object sender,SizeChangedEventArgs args)
    {
        if(!initializing&&args.WidthChanged)RenderMetadata();
    }
    void RenderMetadata()
    {
        if(source is not {} s)return;
        var meta=s.Info;
        List<string> main=[$"{s.Width} × {s.Height}",s.Codec.ToUpperInvariant(),$"{s.Rate} fps",
            TimeSpan.FromSeconds(Math.Min(s.Seconds,315360000)).ToString("g")];
        var extra=new List<string>();
        if(meta?.FileBytes is long bytes)extra.Add(bytes>=1073741824?$"{bytes/1073741824d:N2} GiB":$"{bytes/1048576d:N1} MiB");
        if(meta?.VideoBps is long bps)extra.Add($"{bps/1000d:N0} kb/s");
        if(meta?.Depth is int depth)extra.Add($"{depth}-bit");
        if(meta?.Dar is string dar)extra.Add("DAR "+dar);
        if(meta?.Sar is string sar)extra.Add("SAR "+sar);
        if(meta?.Scan is string scan)extra.Add(scan=="progressive"?T("Progressive"):T("Interlaced")+" "+scan.ToUpperInvariant());
        extra.Add(s.Hdr?"HDR · "+s.Transfer:s.Transfer=="—"?"":s.Transfer=="bt709"?"SDR · BT.709":s.Transfer);
        if(meta?.AudioCodec is string audio)extra.Add(audio.ToUpperInvariant()+(meta.Channels is int n?$" {n} ch":""));
        extra.Add(s.PixelFormat);
        extra.Add($"{s.Audio} {T("Audio")}");extra.Add($"{s.Subs} {T("Subs")}");
        string text=string.Join("  ·  ",main);
        var type=new Typeface(Details.FontFamily,Details.FontStyle,Details.FontWeight,Details.FontStretch);
        foreach(string item in extra.Where(x=>x.Length>0)){
            string next=text+"  ·  "+item;
            double width=new FormattedText(next,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,type,
                Details.FontSize,Brushes.Black,VisualTreeHelper.GetDpi(Details).PixelsPerDip).Width;
            if(width<Details.ActualWidth-6)text=next;
        }
        Details.Text=text;
        Details.ToolTip=string.Join("  ·  ",main.Concat(extra).Where(x=>x.Length>0));
    }
}
