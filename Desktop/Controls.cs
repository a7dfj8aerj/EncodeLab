using EncodeLab.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.ObjectModel;
using static EncodeLab.Core.Engine;

namespace EncodeLab.Desktop;

public partial class MainWindow
{
    readonly ObservableCollection<QueueItem> queue=new();
    readonly ObservableCollection<Preset> saved=new();
    static string StatePath=>Path.Combine(Root,"Settings","workspace.json");
    Dictionary<string,Dictionary<string,OptionDef>> definitions=new();
    bool Av1Mode=>Codec.SelectedItem is string name && (name is "libsvtav1" or "librav1e" or "libaom-av1" || name.StartsWith("av1_"));
    bool CanEncode()=>source!=null && (!source.Hdr ||
        source.HdrReady && Codec.SelectedItem as string=="libx265" && string.IsNullOrWhiteSpace(Extra.Text));

    void ConfigureOptions(string name)
    {
        if(spec==null)return;
        var show=Visibility.Visible;var hide=Visibility.Collapsed;
        SpeedArea.Visibility=TestArea.Visibility=spec.Speeds.Length>1?show:hide;
        ValuesArea.Visibility=QualityArea.Visibility=spec.Mode==""?hide:show;
        Speed.Visibility=TestSpeeds.Visibility=Av1Mode?hide:show;
        SpeedMenu.Visibility=SpeedSummary.Visibility=Av1Mode?show:hide;
        HelpText.Text=string.Join(Environment.NewLine,definitions[name].Values.Where(o=>Advanced.Custom(o.Name)).Select(o=>
            o.Name+"   "+o.Help+(o.Choices.Length>0&&o.Name!="pix_fmt"?"   ["+string.Join(", ",o.Choices)+"]":"")));
    }
    void UpdateSpeedCaption()
    {
        PresetName.Text=Speed.SelectedItem as string??"—";
        SpeedSummary.Text=TestSpeeds.Text.Length==0?"—":TestSpeeds.Text;
    }
    void OpenSpeeds(object sender,RoutedEventArgs e)
    {
        if(spec==null)return;
        SpeedList.Children.Clear();
        var selected=Plan.Values(TestSpeeds.Text).ToHashSet();
        foreach(string v in spec.Speeds)
        {
            var panel=new Grid{Margin=new Thickness(2,3,2,3)};
            panel.ColumnDefinitions.Add(new ColumnDefinition());
            panel.ColumnDefinitions.Add(new ColumnDefinition());
            var radio=new RadioButton{Content=v,Foreground=Brushes.White,IsChecked=Equals(Speed.SelectedItem,v),GroupName="SingleSpeed",
                VerticalAlignment=VerticalAlignment.Center,ToolTip=T("SingleTip")};
            var tick=new CheckBox{Content=v,Foreground=Brushes.White,IsChecked=selected.Contains(v),VerticalAlignment=VerticalAlignment.Center,
                ToolTip=T("BatchTip")};
            radio.Checked+=(_,_)=>Speed.SelectedItem=v;
            tick.Click+=(_,_)=>{
                if(tick.IsChecked==true)selected.Add(v);else selected.Remove(v);
                TestSpeeds.Text=string.Join(", ",spec.Speeds.Where(selected.Contains));
            };
            Grid.SetColumn(tick,1);
            panel.Children.Add(radio);panel.Children.Add(tick);SpeedList.Children.Add(panel);
        }
        PickSpeeds.IsOpen=true;
    }
    void CloseSpeeds(object sender,RoutedEventArgs e)=>PickSpeeds.IsOpen=false;
    void RestoreWorkspace()
    {
        Saved.ItemsSource=saved;
        QueueList.ItemsSource=queue;
        Candidates.ItemsSource=contest;
        PlotMetric.ItemsSource=MatchMetric.ItemsSource=new[]{"VMAF","SSIM","PSNR"};
        PlotMetric.SelectedIndex=MatchMetric.SelectedIndex=0;
        try{
            var state=WorkspaceState.Read(StatePath);
            foreach(var p in state.Profiles)saved.Add(p);
            foreach(var q in state.Queue)queue.Add(q);
            Saved.SelectedIndex=saved.Count>0?0:-1;
        }catch(Exception ex){Log(ex.Message);Status.Text=T("WorkspaceError");}
        RefreshQueue();
    }
    void RefreshQueue()
    {
        QueueCount.Text=queue.Count+" "+T("Waiting");
        QueueTab.Header=$"{T("Queue")} ({queue.Count})";
    }
    void Persist()
    {
        RefreshQueue();
        new WorkspaceState(saved.ToList(),queue.ToList()).Save(StatePath);
    }
    void Edit(Action change)
    {
        if(current!=null)return;
        try{change();}
        catch(Exception ex){Status.Text=english.strings.ContainsKey(ex.Message)?T(ex.Message):T("Failed");Log(ex.Message);}
    }
    void SaveProfile(object sender,RoutedEventArgs e)=>Edit(()=>{
        string name=ProfileName.Text.Trim();
        if(name.Length==0)throw new ArgumentException("NameTip");
        var p=Profiles(false).Single();
        Profiles(true);
        var item=new Preset(name,p,TestSpeeds.Text,TestValues.Text);
        var existing=saved.FirstOrDefault(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
        if(existing!=null){
            if(MessageBox.Show(this,T("ReplaceProfile"),Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            saved[saved.IndexOf(existing)]=item;
        }else saved.Add(item);
        Saved.SelectedItem=item;
        Persist();
        Status.Text=T("ProfileStored");
    });
    void DeleteProfile(object sender,RoutedEventArgs e)=>Edit(()=>{
        if(Saved.SelectedItem is Preset item && MessageBox.Show(this,T("DeleteConfirm"),Title,MessageBoxButton.YesNo)==MessageBoxResult.Yes){
            saved.Remove(item);Persist();
        }
    });
    void LoadProfile(object sender,RoutedEventArgs e)=>Edit(()=>{
        if(Saved.SelectedItem is not Preset item)return;
        var p=item.Settings;
        if(!Codec.Items.Contains(p.Encoder)||!specs.TryGetValue(p.Encoder,out var limits))throw new ArgumentException("BuildError");
        Plan.Matrix(p.Encoder,limits,item.BatchSpeeds,item.BatchQualities);
        Plan.Matrix(p.Encoder,limits,p.Preset,p.Crf.ToString());
        Advanced.Parse(p.Extra,definitions[p.Encoder]);
        Codec.SelectedItem=p.Encoder;
        Speed.SelectedItem=p.Preset;Crf.Text=limits.Mode==""?"":p.Crf.ToString();
        Extra.Text=p.Extra;TestSpeeds.Text=item.BatchSpeeds;TestValues.Text=item.BatchQualities;
        ProfileName.Text=item.Name;
        RefreshPlan();Status.Text=T("Changed");
    });

    void Enqueue(object sender,RoutedEventArgs e)=>Edit(()=>{
        if(source==null||tools==null)throw new ArgumentException("NoSource");
        var item=QueueItem.Create(source.Path,Output.Text.Trim(),tools.FFmpeg,Profiles(false).Single(),queue) with {Audio=ReadAudio()};
        queue.Add(item);QueueList.SelectedItem=item;Persist();Tabs.SelectedItem=QueueTab;Status.Text=T("Added");
    });
    void MoveJob(int n)=>Edit(()=>{
        int index=QueueList.SelectedIndex;
        if(index<0||index+n<0||index+n>=queue.Count)return;
        queue.Move(index,index+n);QueueList.SelectedIndex=index+n;Persist();
    });
    void MoveUp(object sender,RoutedEventArgs e)=>MoveJob(-1);
    void MoveDown(object sender,RoutedEventArgs e)=>MoveJob(1);
    void RemoveJob(object sender,RoutedEventArgs e)=>Edit(()=>{
        if(QueueList.SelectedItem is QueueItem q){queue.Remove(q);Persist();}
    });
    async void RunQueue(object sender,RoutedEventArgs e)
    {
        if(queue.Count==0){Status.Text=T("EmptyQueue");return;}
        await Work("Working",async token=>{
            var log=new Progress<string>(Log);
            BeginRun(queue.Count,true);
            int index=0;
            var builds=new Dictionary<string,Tools>();
            while(queue.Count>0){
                token.ThrowIfCancellationRequested();
                var item=queue[0];QueueList.SelectedItem=item;QueueList.ScrollIntoView(item);item.Check();
                if(!File.Exists(item.Build)||!Path.GetFileName(item.Build).Equals("ffmpeg.exe",StringComparison.OrdinalIgnoreCase)||
                   !Path.IsPathFullyQualified(item.Target)||!item.Target.EndsWith(".mkv",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("BuildError");
                if(!builds.TryGetValue(item.Build,out var pair)){
                    pair=await Inspect(item.Build,Path.Combine(Path.GetDirectoryName(item.Build)!,"ffprobe.exe"),token);
                    builds[item.Build]=pair;
                }
                var p=item.Settings;
                if(!pair.Encoders.Contains(p.Encoder))throw new InvalidDataException("BuildError");
                string help=await Run(pair.FFmpeg,["-hide_banner","-h","encoder="+p.Encoder],token);
                var limits=Spec.For(p.Encoder,help)??throw new InvalidDataException("BuildError");
                Plan.Matrix(p.Encoder,limits,p.Preset,p.Crf.ToString());
                Advanced.Parse(p.Extra,Advanced.Read(help));
                var input=await HdrTags.Probe(pair,item.SourcePath,token,log);
                await Spec.CheckHardware(pair,p,token,log);
                Bar.IsIndeterminate=input.Seconds<=0;
                var job=Track(index++,input,p,null);
                try{
                    await Encode(pair,input,p,null,item.Target,token,log,job.Feed,item.Audio);
                    job.Complete=true;Log(T("Finished")+"  "+item.Target);
                    queue.RemoveAt(0);Persist();
                }finally{Retire(job,job.Complete);}
            }
        });
    }
}
