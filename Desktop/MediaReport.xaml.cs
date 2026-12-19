using EncodeLab.Core;
using System.IO;
using System.Windows;

namespace EncodeLab.Desktop;

public partial class MediaReport : Window
{
    readonly Func<string,string> text;
    public MediaReport(string file,Func<string,string> translate)
    {
        InitializeComponent();
        text=translate;
        Title="MediaInfo · "+Path.GetFileName(file);
        FileTitle.Text=Path.GetFileName(file);
        SourcePath.Text=file;
        SourcePath.ToolTip=file;
        Dismiss.Content=text("CloseReport");
        SaveReport.Content=text("SaveReportText");
        CopyReport.Content=text("CopyReportText");
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-48);
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-48);
    }

    public async Task<bool> ShowReport(string exe,string file,Action<string> log)
    {
        using var stop=new CancellationTokenSource();
        void Cancel(object? sender,EventArgs args)=>stop.Cancel();
        Closed+=Cancel;
        try
        {
            Feedback.Text=text("Reading");
            Show();
            string content=await MediaInspector.Report(exe,file,stop.Token);
            if(stop.IsCancellationRequested)return false;
            if(content.Length==0)throw new InvalidDataException(text("NoMediaReport"));
            ReportText.Text=content;
            ReportText.ScrollToHome();
            Feedback.Text="MediaInfo CLI";
            Feedback.ToolTip=exe;
            SaveReport.IsEnabled=CopyReport.IsEnabled=true;
            return true;
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested){return false;}
        catch(Exception ex) when(IsVisible)
        {
            log(exe+Environment.NewLine+ex.Message);
            Feedback.Text=text("MediaFailure");
            ReportText.Text=ex.Message+Environment.NewLine+exe+Environment.NewLine+Environment.NewLine+text("ChangeMediaHint");
            return false;
        }
        finally{Closed-=Cancel;}
    }
    void DismissClick(object sender,RoutedEventArgs e)=>Close();
    void SaveClick(object sender,RoutedEventArgs e){
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Text (*.txt)|*.txt",FileName=Path.ChangeExtension(FileTitle.Text,".txt")};
        try{if(dialog.ShowDialog(this)==true)File.WriteAllText(dialog.FileName,ReportText.Text,System.Text.Encoding.UTF8);}
        catch(Exception ex){Feedback.Text=ex.Message;}
    }
    void CopyClick(object sender,RoutedEventArgs e)
    {
        try{Clipboard.SetText(ReportText.Text);Feedback.Text=text("ReportCopied");}
        catch(Exception ex){Feedback.Text=ex.Message;Feedback.ToolTip=ex.Message;}
    }
}
