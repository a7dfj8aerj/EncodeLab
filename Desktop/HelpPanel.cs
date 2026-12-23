using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EncodeLab.Core;
namespace EncodeLab.Desktop;
public partial class MainWindow
{
    const string Repo="https://github.com/a7dfj8aerj/EncodeLab";
    static string VersionTag=>"v"+typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
    static string GuideUrl=>Repo+"/blob/"+VersionTag+"/GUIDE.md";
    static readonly string[] Topics=["filter-and-compare-samples","profiles-and-options","queue","match-quality","comparing-samples","activity-log","encoder-details","audio"];
    void SetupHelp(){
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.F1){e.Handled=true;DisplayHelp(Keyboard.FocusedElement as FrameworkElement);}
            if(e.Key==Key.Escape&&HelpPane.IsVisible){e.Handled=true;CloseHelp(this,e);}
        };
        Tabs.SelectionChanged+=(_,e)=>{
            if(e.OriginalSource==Tabs&&HelpPane.IsVisible)DisplayHelp(null);
        };
        Tabs.LayoutUpdated+=(_,_)=>{
            if(!Tabs.IsVisible)return;
            var headers=Tabs.Items.Cast<TabItem>();
            bool fits=headers.All(h=>h.IsVisible&&h.TranslatePoint(new Point(h.ActualWidth,0),Tabs).X<Tabs.ActualWidth-48);
            var state=fits?Visibility.Visible:Visibility.Collapsed;
            if(InfoButton.Visibility!=state)InfoButton.Visibility=state;
        };
    }
    void DisplayHelp(FrameworkElement? focus){
        int i=Tabs.SelectedIndex;
        if(i<0||i>=Topics.Length)return;
        HelpTitle.Text=((TabItem)Tabs.SelectedItem).Header.ToString();
        string extra=i switch{0=>T("MetricTip"),4=>T("CacheTip"),7=>T("AudioTip"),_=>""};
        if(focus?.ToolTip is string tip&&focus is ComboBox or TextBox or Button)extra=tip;
        HelpBody.Text=T("Topic"+i)+" "+extra;
        HelpPane.Visibility=Visibility.Visible;
    }
    void CloseHelp(object sender,RoutedEventArgs e)=>HelpPane.Visibility=Visibility.Collapsed;
    void ToggleHelp(object sender,RoutedEventArgs e){
        if(HelpPane.IsVisible)CloseHelp(sender,e);else DisplayHelp(null);
    }
    void OpenLink(string url){
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception error){Status.Text=error.Message;}
    }
    void TopicGuide(object sender,RoutedEventArgs e)=>OpenLink(GuideUrl+"#"+Topics[Math.Max(0,Tabs.SelectedIndex)]);
    void ShowHelpMenu(object sender,RoutedEventArgs e){
        var menu=new ContextMenu{PlacementTarget=(Button)sender};
        void Add(string key,Action action){
            var option=new MenuItem{Header=T(key)};
            option.Click+=(_,_)=>action();
            menu.Items.Add(option);
        }
        Add("CurrentHelp",()=>DisplayHelp(null));
        Add("FirstGuide",()=>OpenLink(GuideUrl+"#first-comparison"));
        Add("OnlineGuide",()=>OpenLink(GuideUrl));
        Add("OfflineGuide",()=>{
            try{
                var guide=Path.Combine(Root,"GUIDE.md");
                if(!File.Exists(guide)){Status.Text=T("GuideMissing");return;}
                new Window{Title=T("OfflineGuide"),Owner=this,Width=820,Height=590,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    Content=new TextBox{Text=File.ReadAllText(guide),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(16),VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}.Show();
            }catch(Exception ex){Status.Text=ex.Message;}
        });
        menu.Items.Add(new Separator());
        Add("GithubHome",()=>OpenLink(Repo));
        Add("NotesLink",()=>OpenLink(Repo+"/releases/tag/"+VersionTag));
        Add("IssueLink",()=>OpenLink(Repo+"/issues/new"));
        Add("SvtGuide",()=>OpenLink("https://ffmpeg.party/guides/av1/"));
        menu.IsOpen=true;
    }
    void HistoryMenu(object sender,MouseButtonEventArgs e){
        if(e.OriginalSource is not DependencyObject hit||ItemsControl.ContainerFromElement(Results,hit) is not DataGridRow {Item:Entry row})return;
        e.Handled=true;
        if(!Results.SelectedItems.Contains(row))Results.SelectedItem=row;
        var menu=new ContextMenu{PlacementTarget=Results};
        var plot=new MenuItem{Header=T("PlotContext"),IsEnabled=PlotButton.IsEnabled};
        plot.Click+=(_,args)=>{
            if(current!=null)return;
            Tabs.SelectedItem=ChartsTab;
            MakePlot(PlotButton,args);
        };
        menu.Items.Add(plot);
        if(row.Full && row.Profile.VideoMode=="Copy"){
            var audit=new MenuItem{Header=T("CheckDv"),IsEnabled=current==null&&tools!=null};
            audit.Click+=async (_,_)=>await Work("Reading",async token=>{
                var count=await DolbyAudit.Check(tools!,row.Source,row.FileName,token,new Progress<string>(Log));
                MessageBox.Show(this,T("DvSuccess")+" · "+count,Title);
            });
            menu.Items.Add(audit);
        }
        if(row.Full && row.Profile.VideoMode!="SDR"){
            var score=new MenuItem{Header=T("ScoreFull"),IsEnabled=current==null&&tools!=null};
            score.Click+=async (_,_)=>await Work("Scoring",token=>ScoreFull(row,token));
            menu.Items.Add(score);
        }
        menu.IsOpen=true;
    }
}
