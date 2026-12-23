using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using EncodeLab.Core;
using static EncodeLab.Core.Engine;

namespace EncodeLab.Desktop;

public record Language(string language,string locale,Dictionary<string,string> strings);
public record Preferences(string Locale="en-US",string Tool="",int Theme=0,string[]? Builds=null,string ComparePath="",string MediaInfoPath="",bool AutoFit=true,double[]? Widths=null,
    string[]? HiddenHistory=null, string[]? HiddenBenchmark=null, double[]? BenchmarkWidths=null, bool ColorScale=false,int ColumnSchema=0,MetricOptions? Metrics=null);

public partial class MainWindow : Window
{
    static readonly string Root=AppContext.BaseDirectory;
    static string Settings=>Path.Combine(Local,"preferences.json");
    readonly Language english;
    Preferences prefs=new();
    Tools? tools;
    Source? source;
    CancellationTokenSource? current;
    bool ready,initializing=true,updateName,manualName,changingBuild,populating;
    string reason="NoSource";
    static readonly string Store=Path.Combine(Root,"Settings","history.jsonl");
    readonly System.Collections.ObjectModel.ObservableCollection<Entry> rows=new();
    readonly Dictionary<string,Spec> specs=new();
    string inventory="";
    Spec? spec;
    string ScoreName=>Metric.SelectedItem as string??"VMAF";
    string T(string key)=>Resources[key] as string ?? key;
    void Log(string text)
    {
        Activity.AppendText(text+Environment.NewLine);
        if(Activity.Text.Length>180000) Activity.Text=Activity.Text[^120000..];
        Activity.ScrollToEnd();
    }

    public MainWindow()
    {
        using var stream=typeof(MainWindow).Assembly.GetManifestResourceStream("English")!;
        english=JsonSerializer.Deserialize<Language>(stream)!;
        InitializeComponent();
        DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(()=>{ScheduleFit();DrawCurve();if(source!=null)RenderMetadata();});
        Activated+=(_,_)=>RefreshPalette();
        AudioMode.SelectedIndex=0;
        refresh.Tick+=(_,_)=>PaintLive();
        try { var previous=Path.Combine(Root,"Settings","preferences.json");
            if(File.Exists(Settings))prefs=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Settings))??new();
            else if(File.Exists(previous)){
                prefs=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(previous))??new();
                if(new Uri(Root).IsUnc||new DriveInfo(Path.GetPathRoot(Root)!).DriveType==DriveType.Network)
                    prefs=prefs with{Tool="",Builds=null,MediaInfoPath="",ComparePath=""};
            }
            if(File.Exists(MapFile))mappings=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(MapFile))??new(); }
        catch(Exception ex){Log(ex.Message);}
        var packs=new Dictionary<string,Language>(StringComparer.OrdinalIgnoreCase) {["en-US"]=english};
        var folder=Path.Combine(Root,"Languages");
        try {
            if(Directory.Exists(folder))
            foreach(var file in Directory.GetFiles(folder,"*.json"))
            {
                try {
                    var pack=JsonSerializer.Deserialize<Language>(File.ReadAllText(file));
                    if(pack?.strings!=null && !string.IsNullOrWhiteSpace(pack.locale) &&
                        !string.IsNullOrWhiteSpace(pack.language)) packs[pack.locale]=pack;
                } catch(Exception ex){Log(ex.Message);}
            }
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Log(ex.Message);}
        ThemePicker.SelectedIndex=Math.Clamp(prefs.Theme,0,2);
        Languages.ItemsSource=packs.Values.ToList();
        Languages.SelectedItem=packs.GetValueOrDefault(prefs.Locale??"",packs["en-US"]);
        Jobs.ItemsSource=new[]{1,2,3,4}; Jobs.SelectedIndex=0;
        Metric.ItemsSource=MetricNames;
        Metric.SelectedIndex=0;
        Results.ItemsSource=new System.Windows.Data.ListCollectionView(rows) { Filter=Filter };
        try { foreach(var row in History.Read(Store).Reverse())rows.Add(Resolve(row)); }
        catch(Exception ex){Log(ex.Message);}
        RestoreWorkspace();
        PlotMode.ItemsSource=new[]{T("Timeline"),T("QualitySize"),T("QualityRate")};
        PlotMode.SelectedIndex=0;
        if(prefs.ColumnSchema<1&&prefs.HiddenHistory!=null)
            prefs=prefs with{HiddenHistory=prefs.HiddenHistory.Concat(["BuildVersion","EncodeCommand"]).Distinct().ToArray()};
        prefs=prefs with{ColumnSchema=1};
        if(prefs.ColumnSchema<2)
            prefs=prefs with{ColumnSchema=2,HiddenHistory=(prefs.HiddenHistory??["Build","BuildVersion","EncodeCommand"]).Concat(SsimFields).Distinct().ToArray()};
        InitializeColumns();
        LoadHistoryPanel();
        initializing=false;
        RefreshPlan();
        InitializeHistoryTools();
        SetupHelp();
        SyncPlot();
        RefreshButtons();
    }
    (bool Dark,bool Contrast)? activePalette;
    void RefreshPalette()
    {
        bool dark=prefs.Theme==2;
        if(prefs.Theme==0){
            try{dark=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;}
            catch(System.Security.SecurityException){dark=false;}
        }
        bool contrast=SystemParameters.HighContrast;
        if(activePalette==(dark,contrast))return;
        activePalette=(dark,contrast);
        void Set(string key,string light,string night,System.Windows.Media.Brush fallback){
            Resources[key]=contrast?fallback:new System.Windows.Media.BrushConverter().ConvertFromString(dark?night:light)!;
        }
        var paper=SystemColors.WindowBrush;
        Set("PageSurface","#EDF3F9","#1B1E23",paper);
        Set("PanelSurface","#FFFFFF","#252A31",paper);
        Set("PanelEdge","#BDCDDD","#454E5A",SystemColors.WindowTextBrush);
        Set("GridHeading","#D8E6F4","#343E49",paper);
        Set("BodyInk","#172F49","#F1F5FA",SystemColors.WindowTextBrush);
        Set("RestTab","#DDE8F3","#303843",paper);
        Set("HoverTab","#C4DAF0","#43546A",paper);
        Set("ChosenTab","#14599C","#154E6A",SystemColors.HighlightBrush);
        Set("ChosenInk","#FFFFFF","#FFFFFF",SystemColors.HighlightTextBrush);
        Set("AccentEdge","#083A71","#53D5EE",SystemColors.HighlightTextBrush);
    }
    void ChangeTheme(object sender,SelectionChangedEventArgs e)
    {
        if(ThemePicker.SelectedIndex<0)return;
        prefs=prefs with {Theme=ThemePicker.SelectedIndex};
#pragma warning disable WPF0001
        Application.Current.ThemeMode=prefs.Theme switch {1=>System.Windows.ThemeMode.Light,2=>System.Windows.ThemeMode.Dark,_=>System.Windows.ThemeMode.System};
#pragma warning restore WPF0001
        RefreshPalette();
        if(ready)Save();
    }
    void Save()
    {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Settings)!);
            File.WriteAllText(Settings,JsonSerializer.Serialize(prefs));
        } catch(Exception e){Log(T("Access")+" "+e.Message);}
    }
    void ChangeLanguage(object sender,SelectionChangedEventArgs e)
    {
        if(Languages.SelectedItem is not Language pack) return;
        foreach(var (key,fallback) in english.strings)
            Resources[key]=pack.strings.TryGetValue(key,out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;
        MediaPickItem.Header=T("PickMedia");
        BenchmarkLanguage();
        GpuGrid.Columns[0].Header=T("Encoder");GpuGrid.Columns[1].Header=T("SupportState");GpuGrid.Columns[2].Header=T("ProbeDetails");
        string[] keys=["Source","Interval","Encoder","PresetShort","Quality","MeanHeader","P1","P5","SsimHeader","PsnrHeader","Size","Elapsed","Jobs","When","Build","Path","SampleName","BuildVersion","EncodeCommand","Ssim2Mean","Ssim2P5","Ssim2P1"];
        if(ready){
            int mode=PlotMode.SelectedIndex;
            PlotMode.ItemsSource=new[]{T("Timeline"),T("QualitySize"),T("QualityRate")};
            PlotMode.SelectedIndex=Math.Max(mode,0);ScheduleFit();
        }
        for(int i=0;i<keys.Length;i++)if(keys[i]!="")Results.Columns[i].Header=T(keys[i]);
        RefreshPlan();
        prefs=prefs with {Locale=pack.locale};
        if(ready){Save();Summarize();RefreshQueue();}
        Describe();
        Status.Text=T(tools==null?"Missing":source?.Hdr==true?(source.HdrReady?"HdrReady":"HdrBlocked"):"Idle");
    }
    void Describe()
    {
        Capabilities.Text=source?.Hdr==true?(source.HdrReady?T("HdrReady"):T("HdrBlocked")):Codec.SelectedItem as string=="prores_ks"?T("NoScores"):source is {CanMeasure:false}?T("Unsupported"):tools==null?"—":
            MetricSummary(tools,false);
        if(source is not {} s) return;
        FileName.Text=Path.GetFileName(s.Path);
        FileName.ToolTip=s.Path+(s.Hdr?Environment.NewLine+s.Tags:"");
        if(s.Hdr && s.Tags is {} t){
            string mode=VideoMode;
            string kind=t.DvProfile!=null?$"Dolby Vision P{t.DvProfile} L{t.Level} · BL {t.Base} EL {t.Enhancement} RPU {t.Rpu} · compatibility {t.Compatibility}":"";
            if(t.Plus)kind+=" HDR10+";
            bool valid=s.HdrReady||HdrTags.CanExtract(s);
            string notes=mode=="SDR"?T("MapSdr"):mode=="Copy"?T("FullOnly"):valid?T("HdrReady"):T("HdrBlocked");
            Capabilities.Text=(kind+" "+notes).Trim();
            Capabilities.ToolTip=$"{s.PixelFormat} · {s.Transfer} · {t.Primaries} · {t.Matrix} · {t.Range}\n{t}\n"+T("HdrHint");
        }else Capabilities.ToolTip=null;
        RenderMetadata();
    }
    void RefreshButtons()
    {
        bool idle=current==null;
        MetricSetup.IsEnabled=idle;
        AudioPane.IsEnabled=idle && source?.Audio>0; Toolbar.IsEnabled=HdrChoice.IsEnabled=idle;
        Options.IsEnabled=idle && spec!=null && source!=null;
        StartButton.IsEnabled=Options.IsEnabled && CanEncode();
        ProfilesPane.IsEnabled=QueuePane.IsEnabled=MatchPane.IsEnabled=TestPane.IsEnabled=idle;
        bool one=Results.SelectedItems.Count==1;
        foreach(var (control,key) in new (Button,string)[]{(StartButton,"HelpFull"),(SingleButton,"SingleTip"),(BatchButton,"BatchTip"),(AddQueueTop,"HelpEnqueue"),(MediaInfo,"ChangeMediaHint"),(CompareButton,"CompareTip"),(ApplyButton,"HelpApply"),(SuggestButton,"How"),(RevealButton,"HelpReveal"),(PlotButton,"HelpMakePlot")}){
            bool history=control==CompareButton||control==ApplyButton||control==SuggestButton||control==RevealButton||control==PlotButton;
            string why=!idle?T("Working"):history?(Results.SelectedItems.Count==0?T("SelectRow"):""):
                source==null?T("NoSource"):source.Hdr&&!CanEncode()?T("Hdr"):"";
            control.ToolTip=T(key)+(why.Length>0?"\n"+why:"");
        }
        MediaInfo.IsEnabled=idle && source!=null;
        ExportButton.IsEnabled=idle && Results.Items.Count>0;
        PlotButton.IsEnabled=idle && (PlotMode.SelectedIndex>0||tools!=null) && Results.SelectedItems.Count>0;
        PlotMode.IsEnabled=PlotFloor.IsEnabled=idle;
        Results.IsEnabled=idle||Tabs.SelectedIndex==0;
        PlotMetric.IsEnabled=idle;
        if(!idle)PickSpeeds.IsOpen=false;
        OutputPanel.IsEnabled=idle && source!=null;
        StopButton.IsEnabled=!idle;
        ApplyButton.IsEnabled=idle && one && Results.SelectedItem is Entry en && Codec.Items.Contains(en.Profile.Encoder);
        CompareButton.IsEnabled=idle && one && tools!=null && Results.SelectedItem is Entry;
        RevealButton.IsEnabled=idle && one && Results.SelectedItem is Entry;
        ClearButton.IsEnabled=idle && rows.Count>0;
        SuggestButton.IsEnabled=idle && one && Results.SelectedItem is Entry;
    }
    async Task Work(string title,Func<CancellationToken,Task> task)
    {
        if(current!=null) return;
        using var job=new CancellationTokenSource();
        ResetLive();
        current=job;
        RefreshButtons();
        Status.Text=T(title); Bar.Value=0; Bar.IsIndeterminate=true;
        try {
            await task(job.Token);
            Status.Text=T(title=="Working"?"Finished":source?.Hdr==true?(source.HdrReady?"HdrReady":"HdrBlocked"):"Idle");
            Bar.Value=title=="Working"?1:0;
        } catch(OperationCanceledException) {Status.Text=T("Stopped");Bar.Value=0;}
        catch(Exception ex)
        {
            Log(T("Failed")+" "+T(ex.Message));
            Status.Text=english.strings.ContainsKey(ex.Message)?T(ex.Message):T("Failed");
            Tabs.SelectedItem=LogTab;
        }
        finally {EndRun();current=null;Bar.IsIndeterminate=false;RefreshButtons();}
    }
    async void OnLoaded(object sender,RoutedEventArgs e)
    {
        if(ready)return;
        if(Environment.GetCommandLineArgs().Contains("--check-layout")){await CheckLayout();return;}
        ready=true;
        try{await FindTools(Path.GetDirectoryName(prefs.Tool),true);}catch(Exception ex){Status.Text=ex.Message;}
    }
    async void SwitchBuild(object sender,SelectionChangedEventArgs e)
    {
        if(!ready || changingBuild || current!=null || Builds.SelectedItem is not string exe)return;
        await LoadTools(exe);
        if(tools?.FFmpeg!=exe){changingBuild=true; Builds.SelectedItem=tools?.FFmpeg; changingBuild=false;}
    }
    Task LoadTools(string exe)=>Work("Checking",async token=>{
        var folder=Path.GetDirectoryName(exe)!;
        if(!File.Exists(Path.Combine(folder,"ffprobe.exe")))throw new IOException("Missing");
        var pair=await Inspect(exe,Path.Combine(folder,"ffprobe.exe"),token);
        var found=new Dictionary<string,Spec>();
        var parsed=new Dictionary<string,Dictionary<string,OptionDef>>();
        foreach(string name in pair.Encoders.Where(x=>Spec.For(x)!=null))
        {
            string help=await Run(exe,["-hide_banner","-h","encoder="+name],token);
            parsed[name]=Advanced.Read(help);
            if(Spec.For(name,help) is {} known)found[name]=name=="libsvtav1"?await Spec.CheckAliases(pair,known,token):known;
        }
        if(found.Count==0){Log(string.Join(", ",pair.Encoders));throw new InvalidDataException("NoCodec");}
        var previous=Codec.SelectedItem as string;
        Codec.ItemsSource=null;
        tools=pair;
        SetReport("");
        definitions=parsed;
        specs.Clear();
        foreach(var item in found)specs.Add(item.Key,item.Value);
        inventory=string.Join(", ",pair.Encoders.Except(specs.Keys));
        Codec.ItemsSource=specs.Keys.ToArray();
        Codec.SelectedItem=previous!=null && specs.ContainsKey(previous)?previous:specs.Keys.First();
        changingBuild=true;
        var builds=(prefs.Builds??[]).Prepend(exe).Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToArray();
        Builds.ItemsSource=builds;Builds.SelectedItem=exe;
        changingBuild=false;
        prefs=prefs with {Tool=exe,Builds=builds};
        Metric.SelectedItem=Scoring.Supported(pair,false).Names().FirstOrDefault()??(pair.Vmaf?"VMAF":"SSIM");
        PlotMetric.SelectedIndex=MatchMetric.SelectedIndex=Metric.SelectedIndex;
        SetupAudio(pair);Save();await FindTools(folder,false); Describe(); RefreshPlan();await ScanDevices(token,false);
        Log(exe+"   "+string.Join(", ",specs.Keys)+"   "+Capabilities.Text);
    });
    async void PickTools(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFileDialog {Title=T("Tools"),Filter="FFmpeg|ffmpeg.exe"};
        if(dialog.ShowDialog(this)==true) await LoadTools(dialog.FileName);
    }
    void CodecChanged(object sender,SelectionChangedEventArgs e)
    {
        if(Codec.SelectedItem is not string name || !specs.TryGetValue(name,out spec))return;
        populating=true;
        Speed.ItemsSource=spec.Speeds;Speed.SelectedItem=spec.Speed;
        TestSpeeds.Text=spec.Speed;
        Extra.Clear();
        ConfigureOptions(name);
        Crf.Text=spec.Mode==""?"":spec.Default.ToString();
        TestValues.Text=spec.Mode==""?"":$"{spec.Default-3}, {spec.Default}, {spec.Default+3}";
        Crf.IsEnabled=TestValues.IsEnabled=spec.Mode!="";
        TestSpeeds.IsEnabled=Speed.IsEnabled=spec.Speeds.Length>1;
        populating=false;
        Describe();RefreshPlan();RefreshButtons();
    }
    async void PickSource(object sender,RoutedEventArgs e)
    {
        if(!await EnsureTools())return;
        var dialog=new OpenFileDialog {Title=T("Open"),Filter=T("Videos")+"|*.mkv;*.mp4;*.mov;*.avi;*.webm;*.m4v;*.ts;*.m2ts;*.mpg;*.wmv|"+T("All")+"|*.*"};
        if(dialog.ShowDialog(this)==true) await LoadSource(dialog.FileName);
    }
    void Dragging(object sender,DragEventArgs e)
    {
        if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
        e.Effects=current==null?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
    }
    async void Dropped(object sender,DragEventArgs e)
    {
        if(current!=null||e.Data.GetData(DataFormats.FileDrop) is not string[] {Length:>0} paths || !File.Exists(paths[0]))return;
        string dropped=paths[0];
        e.Handled=true;
        if(Path.GetExtension(dropped).Equals(".exe",StringComparison.OrdinalIgnoreCase)){await DroppedTool(dropped);return;}
        if(await EnsureTools())await LoadSource(dropped);
    }
    Task LoadSource(string path)=>Work("Reading",async token=>{
        if(tools==null)throw new InvalidOperationException("Missing");
        var next=await HdrTags.Probe(tools,path,token,new Progress<string>(Log));
        source=next; ResetTracks(next);
        HdrChoice.Visibility=next.Hdr?Visibility.Visible:Visibility.Collapsed;
        HdrChoice.SelectedIndex=0;
        ((ComboBoxItem)HdrChoice.Items[2]).IsEnabled=HdrTags.CanExtract(next);
        ((ComboBoxItem)HdrChoice.Items[3]).IsEnabled=next.HdrReady; Tracks.Text=next.Audio+" "+T("AudioTab")+"\n"+string.Join("\n",next.AudioTracks??[]);
        Codec.IsEnabled=true;
        if(next.Hdr && specs.ContainsKey("libx265")){ Codec.SelectedItem="libx265"; Extra.Clear(); }
        if(next.Hdr)Log(next.Transfer+" "+next.Tags);
        manualName=false;
        Tabs.SelectedIndex=0;
        SetOutput(Path.Combine(Path.GetDirectoryName(path)!,"output.mkv"));
        Describe();
        SetSuggestion(Sampling.Fallback(next.Seconds));
        if(!next.Hdr)await Scan(token);
    });
    void SetSuggestion(Suggestion suggested)
    {
        populating=true;
        Offset.Text=string.Join(", ",suggested.Starts);
        Seconds.Text=suggested.Length.ToString();
        reason=source?.Seconds==0?"NoDuration":suggested.Reason;
        populating=false;
        RefreshPlan();
    }
    async Task Scan(CancellationToken token)
    {
        Status.Text=T("Scanning");
        try { SetSuggestion(await Sampling.Suggest(tools!,source!,token)); }
        catch(Exception e) when(e is not OperationCanceledException){Log(e.Message);SetSuggestion(Sampling.Fallback(source!.Seconds));}
    }
    async void Rescan(object sender,RoutedEventArgs e){
        if(current!=null||source==null)return;
        bool selected=false;
        await Work("Scanning",async token=>{await Scan(token);selected=reason!="NoDuration"&&!token.IsCancellationRequested;});
        if(selected)Status.Text=T("SelectedClips")+" "+Plan.Values(Offset.Text).Length;
    }
    void Browse(object sender,RoutedEventArgs e)
    {
        var box=new SaveFileDialog {Filter="Matroska|*.mkv",FileName=Path.GetFileName(Output.Text),
            InitialDirectory=Path.GetDirectoryName(source!.Path),OverwritePrompt=false};
        if(box.ShowDialog(this)==true)Output.Text=box.FileName;
    }
    void Selected(object sender,SelectionChangedEventArgs e){if(!initializing){RefreshButtons();Summarize();ResetCurve();}}
    void Apply(object sender,RoutedEventArgs e)
    {
        if(Results.SelectedItem is not Entry r || !specs.TryGetValue(r.Profile.Encoder,out var selected) ||
            !selected.Speeds.Contains(r.Profile.Preset)){Status.Text=T("BuildError");return;}
        if(source?.Hdr==true)HdrChoice.SelectedIndex=r.Profile.VideoMode switch{"Base" when HdrTags.CanExtract(source)=>2,"SDR" when source.HdrReady=>3,_=>0};
        Codec.SelectedItem=r.Profile.Encoder;Speed.SelectedItem=r.Profile.Preset;
        Crf.Text=selected.Mode==""?"":r.Profile.Crf.ToString();
        Extra.Text=r.Profile.Extra??"";
        Status.Text=T(r.Build==tools?.FFmpeg?"Changed":"SelectedBuild");
    }
    void Reveal(object sender,RoutedEventArgs e)
    {
        if(Results.SelectedItem is not Entry r)return;
        RevealSample(r);
    }
    async void RevealSample(Entry r)
    {
        try {
            if(!await CheckLocation(r.FileName))return;
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                "/select,\""+r.FileName+"\""){UseShellExecute=false});
        } catch(Exception ex){Log(ex.Message);Status.Text=T("Failed");}
    }
    void Copy(object sender,RoutedEventArgs e)
    {
        try {Clipboard.SetText(Activity.Text);}catch(Exception ex){Log(ex.Message);}
    }
    void Stop(object sender,RoutedEventArgs e)=>current?.Cancel();
    void ClosingWindow(object? sender,CancelEventArgs e)
    {
        if(current!=null){e.Cancel=true;Status.Text=T("Busy");return;}
        if(ready){StoreWidths();Save();}
    }
    async void Full(object sender,RoutedEventArgs e)=>await Execute(0);
    async void Single(object sender,RoutedEventArgs e)=>await Execute(1);
    async void Batch(object sender,RoutedEventArgs e)=>await Execute(2);
}
