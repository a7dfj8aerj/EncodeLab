using System.Windows;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EncodeLab.Core;
namespace EncodeLab.Desktop;
public partial class BenchmarkWindow : Window
{
    readonly Dictionary<string,Spec> specs;
    readonly Source? video;
    readonly Profile? active;
    readonly Func<string,string> T;
    readonly Func<string,bool> supported;
    bool ready;
    string extra="";
    public BenchmarkPlan? Plan {get;private set;}
    public BenchmarkWindow(Window owner,Dictionary<string,Spec> specs,Source? video,Profile? active,int start,
                           Func<string,string> translate,BenchmarkPlan? previous,Func<string,bool>? supported=null,Tools? tools=null)
    {
        this.supported=supported??(_=>true);
        T=translate;this.specs=specs;this.video=video is {Hdr:false}?video:null;this.active=active;
        InitializeComponent();Owner=owner;
        foreach(System.Collections.DictionaryEntry kv in owner.Resources)
            if(kv.Value is string)Resources[kv.Key]=kv.Value;
        previewTools=tools;
        Scene.ItemsSource=Enumerable.Range(0,9).Select(i=>T("Scene"+i)).ToArray();
        Scene.SelectedIndex=previous?.Pattern??0;
        Warm.IsChecked=previous?.Warm??true;
        Input.Items.Add(T("Pattern"));
        if(this.video!=null)Input.Items.Add(T("OpenedVideo"));
        Input.SelectedIndex=previous?.Video!=null && previous.Video.Path==this.video?.Path?1:0;
        SizePicker.ItemsSource=BenchmarkPlan.Sizes;SizePicker.SelectedItem=previous?.Resolution??"1280x720";
        Rate.ItemsSource=BenchmarkPlan.Rates;Rate.SelectedItem=previous?.Fps??30;
        bool diagnostic=Environment.GetCommandLineArgs().Contains("--benchmark-diagnostics");
        if(diagnostic){
            System.Windows.Controls.Grid.SetRow(OnlySupported,1);
            ModePanel.Visibility=Visibility.Visible;
            Mode.ItemsSource=new[]{T("SpeedOnly"),T("CompareDisplay")};
            Mode.SelectedIndex=previous?.CompareDetails==true?1:0;
            Footnote.Text=T("BenchDiagnosticNote");
        }
        Duration.Text=(previous?.Length??12).ToString();
        RepeatCount.ItemsSource=Enumerable.Range(1,10);RepeatCount.SelectedItem=previous?.Repeats??2;
        OffsetBox.Text=(Input.SelectedIndex==1?previous!.Start:start).ToString();
        ready=true;
        Populate(previous?.Profile??active);
    }
    void FilterChanged(object sender,RoutedEventArgs args)=>Populate(Plan?.Profile);
    void Populate(Profile? preferred){
        var names=specs.Keys.Where(k=>OnlySupported.IsChecked!=true||supported(k)).ToArray();
        Encoder.ItemsSource=names;
        UseCurrent.IsEnabled=active!=null&&names.Contains(active.Encoder);
        if(preferred!=null&&names.Contains(preferred.Encoder))SetProfile(preferred);
        else if(active!=null&&UseCurrent.IsEnabled)SetProfile(active);
        else Encoder.SelectedItem=names.Contains("libx264")?"libx264":names.FirstOrDefault();
        Changed(this,new RoutedEventArgs());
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
        PatternRow.Visibility=RatePanel.Visibility=PatternPanel.Visibility=file?Visibility.Collapsed:Visibility.Visible;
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
                (string)SizePicker.SelectedItem,(int)Rate.SelectedItem,file?video:null,start,Warm.IsChecked==true,Scene.SelectedIndex);
            plan.Validate(specs[codec]);
            Summary.Text=string.Format(T(plan.Warm?"BenchSummary":"ColdSummary"),plan.Timed,plan.Count*length);
            RunButton.IsEnabled=true;Plan=plan;
        }catch(ArgumentException e){Summary.Text=T(e.Message);}
    }
    readonly Tools? previewTools;
    void PreviewScene(object sender,RoutedEventArgs args)
    {
        if(previewTools==null||Scene.SelectedIndex<0)return;
        var view=new ContentControl{Content=T("PreviewWait"),HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        var window=new Window{Owner=this,Title=Scene.Text+"  ·  "+T("PreviewHint"),Content=view,Width=680,Height=420,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        using var stop=new CancellationTokenSource();
        var token=stop.Token;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1d/12)};
        window.Closed+=(_,_)=>{timer.Stop();stop.Cancel();};
        window.Loaded+=async (_,_)=>{
            try{
                var dir=Directory.CreateTempSubdirectory("EncodeLab-preview-");
                try{
                    var raw=Path.Combine(dir.FullName,"preview.raw");
                    int duration=Scene.SelectedIndex==8?8:4;
                    await Engine.Run(previewTools.FFmpeg,["-v","error","-nostdin","-f","lavfi","-i",BenchmarkPlan.Graph(Scene.SelectedIndex,"640x360",12,duration),"-frames:v",(12*duration).ToString(),"-pix_fmt","bgra","-threads","1","-f","rawvideo",raw],token);
                    var bytes=await File.ReadAllBytesAsync(raw,token);
                    token.ThrowIfCancellationRequested();
                    const int stride=640*4,length=stride*360;
                    if(bytes.Length!=length*12*duration)throw new InvalidDataException(T("TestFrames"));
                    var bitmap=new WriteableBitmap(640,360,96,96,PixelFormats.Bgra32,null);
                    view.Content=new Image{Source=bitmap};
                    int offset=0;
                    timer.Tick+=(_,_)=>{
                        bitmap.WritePixels(new Int32Rect(0,0,640,360),bytes,stride,offset);
                        offset=(offset+length)%bytes.Length;
                    };
                    timer.Start();
                }finally{dir.Delete(true);}
            }catch(Exception ex){if(!token.IsCancellationRequested)view.Content=new TextBlock{Text=ex.Message,TextWrapping=TextWrapping.Wrap};}
        };
        window.ShowDialog();
    }
    void Confirm(object sender,RoutedEventArgs args){if(Plan!=null)DialogResult=true;}
}
