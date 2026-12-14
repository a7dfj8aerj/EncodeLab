using System.Windows;
using EncodeLab.Core;
namespace EncodeLab.Desktop;
public partial class BenchmarkWindow : Window
{
    readonly Dictionary<string,Spec> specs;
    readonly Source? video;
    readonly Profile? active;
    readonly Func<string,string> T;
    bool ready;
    string extra="";
    public BenchmarkPlan? Plan {get;private set;}
    public BenchmarkWindow(Window owner,Dictionary<string,Spec> specs,Source? video,Profile? active,int start,
                           Func<string,string> translate,BenchmarkPlan? previous)
    {
        T=translate;this.specs=specs;this.video=video is {Hdr:false}?video:null;this.active=active;
        InitializeComponent();Owner=owner;
        foreach(System.Collections.DictionaryEntry kv in owner.Resources)
            if(kv.Value is string)Resources[kv.Key]=kv.Value;
        Input.Items.Add(T("Pattern"));
        if(this.video!=null)Input.Items.Add(T("OpenedVideo"));
        Input.SelectedIndex=previous?.Video!=null && previous.Video.Path==this.video?.Path?1:0;
        SizePicker.ItemsSource=BenchmarkPlan.Sizes;SizePicker.SelectedItem=previous?.Resolution??"1280x720";
        Rate.ItemsSource=BenchmarkPlan.Rates;Rate.SelectedItem=previous?.Fps??30;
        Mode.ItemsSource=new[]{T("SpeedOnly"),T("CompareDisplay")};
        Mode.SelectedIndex=previous?.CompareDetails==true?1:0;
        Duration.Text=(previous?.Length??12).ToString();
        RepeatCount.ItemsSource=Enumerable.Range(1,10);RepeatCount.SelectedItem=previous?.Repeats??2;
        OffsetBox.Text=(Input.SelectedIndex==1?previous!.Start:start).ToString();
        UseCurrent.IsEnabled=active!=null;
        Encoder.ItemsSource=specs.Keys.ToArray();
        Encoder.SelectedItem=previous?.Profile.Encoder??active?.Encoder??(specs.ContainsKey("libx264")?"libx264":specs.Keys.First());
        ready=true;
        if(previous!=null)SetProfile(previous.Profile);
        else if(active!=null)SetProfile(active);
        else Changed(this,new RoutedEventArgs());
    }
    void ChangeEncoder(object sender,RoutedEventArgs args)
    {
        if(Encoder.SelectedItem is not string codec)return;
        var s=specs[codec];
        extra="";
        PresetPanel.Visibility=s.Speeds.Length>1?Visibility.Visible:Visibility.Collapsed;
        LevelPanel.Visibility=s.Mode.Length>0?Visibility.Visible:Visibility.Collapsed;
        PresetTitle.Text=T(codec=="prores_ks"?"Profile":"Preset");
        LevelTitle.Text=$"{s.Mode} ({s.Min}–{s.Max})";
        Preset.ItemsSource=s.Speeds;Preset.SelectedItem=s.Speed;
        Level.Text=s.Default.ToString();
        Changed(sender,args);
    }
    void SetProfile(Profile profile)
    {
        Encoder.SelectedItem=profile.Encoder;
        Preset.SelectedItem=profile.Preset;
        Level.Text=profile.Crf.ToString();
        extra=profile.Extra;
        Changed(this,new RoutedEventArgs());
    }
    void Import(object sender,RoutedEventArgs args){if(active!=null)SetProfile(active);}
    void Changed(object sender,RoutedEventArgs args)
    {
        if(!ready)return;
        Plan=null;RunButton.IsEnabled=false;
        bool file=Input.SelectedIndex==1;
        RatePanel.Visibility=PatternPanel.Visibility=file?Visibility.Collapsed:Visibility.Visible;
        StartPanel.Visibility=file?Visibility.Visible:Visibility.Collapsed;
        ExtraLabel.Text=extra;ExtraLabel.Visibility=string.IsNullOrWhiteSpace(extra)?Visibility.Collapsed:Visibility.Visible;
        SourceLabel.Text=file?$"{video!.Width} × {video.Height}  ·  {video.Rate} fps  ·  {video.Path}":T("PatternHint");
        SourceLabel.ToolTip=SourceLabel.Text;
        int start=0;
        if(!int.TryParse(Duration.Text,out var length)||(file&&!int.TryParse(OffsetBox.Text,out start)))
        {Summary.Text=T("BenchRange");return;}
        if(Encoder.SelectedItem is not string codec||Preset.SelectedItem is not string speed||!int.TryParse(Level.Text,out var q))
        {Summary.Text=T("InvalidProfile");return;}
        try{
            var plan=new BenchmarkPlan(new(codec,speed,q,extra),length,(int)RepeatCount.SelectedItem,Mode.SelectedIndex==1,
                (string)SizePicker.SelectedItem,(int)Rate.SelectedItem,file?video:null,start);
            plan.Validate(specs[codec]);
            Summary.Text=string.Format(T("BenchSummary"),plan.Count-1,plan.Count*length);
            RunButton.IsEnabled=true;Plan=plan;
        }catch(ArgumentException e){Summary.Text=T(e.Message);}
    }
    void Confirm(object sender,RoutedEventArgs args){if(Plan!=null)DialogResult=true;}
}
