using EncodeLab.Core;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static EncodeLab.Core.Engine;

namespace EncodeLab.Desktop;
public partial class MainWindow
{
    static readonly string Local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EncodeLab",Environment.MachineName,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(AppContext.BaseDirectory)))[..16]);
    void AudioChanged(object sender,SelectionChangedEventArgs e)
    {
        if(AudioFields==null||AudioChannels==null)return;
        AudioFields.IsEnabled=AudioMode.SelectedIndex==1;
        string codec=AudioCodec.SelectedItem as string??"";
        AudioBits.IsEnabled=HasBits=codec is not ("flac" or "alac" or "wavpack")&&!codec.StartsWith("pcm_");
        AudioQuality.IsEnabled=HasQuality=AudioBits.SelectedIndex==0 && codec is "libmp3lame" or "libvorbis" or "aac";
    }
    bool HasQuality,HasBits;
    readonly Dictionary<int,AudioPlan> trackPlans=new();
    int editingTrack=-1;
    void ResetTracks(Source input){
        editingTrack=-1;
        trackPlans.Clear();
        AudioTrack.ItemsSource=Enumerable.Range(0,input.Audio).Select(i=>$"#{i+1}  {input.AudioTracks?.ElementAtOrDefault(i)}").ToArray();
        AudioTrack.SelectedIndex=input.Audio>0?0:-1;
        AudioPane.IsEnabled=input.Audio>0;
    }
    void ChangeTrack(object sender,SelectionChangedEventArgs e){
        if(editingTrack>=0)trackPlans[editingTrack]=CurrentAudio();
        editingTrack=AudioTrack.SelectedIndex;
        var a=trackPlans.GetValueOrDefault(editingTrack)??new();
        AudioMode.SelectedIndex=a.Codec switch{"none"=>2,"copy"=>0,_=>1};
        AudioCodec.SelectedIndex=Math.Max(0,AudioCodec.Items.IndexOf(AudioMode.SelectedIndex==1?a.Codec:"aac"));
        void Set(ComboBox box,int value)=>box.SelectedIndex=Math.Max(0,box.Items.IndexOf(value));
        Set(AudioBits,a.Kbps);Set(AudioChannels,a.Channels);Set(AudioQuality,a.Quality);Set(AudioRate,a.Rate);
    }
    AudioPlan ReadAudio(){
        if(editingTrack>=0)trackPlans[editingTrack]=CurrentAudio();
        return new(){Tracks=Enumerable.Range(0,source!.Audio).Select(i=>trackPlans.GetValueOrDefault(i)??new AudioPlan()).ToArray()};
    }
    AudioPlan CurrentAudio()
    {
        int Value(ComboBox c,int fallback=0)=>c.SelectedItem is int n?n:fallback;
        return AudioMode.SelectedIndex switch{
            1=>new(AudioCodec.SelectedItem as string??throw new InvalidDataException("NoCodec"),HasBits?Value(AudioBits):0,Value(AudioRate),Value(AudioChannels),HasQuality?Value(AudioQuality,-1):-1),
            2=>new("none"),_=>new()};
    }
    void SetupAudio(Tools pair)
    {
        void Fill(ComboBox box,params int[] options){
            box.ItemsSource=options.Cast<object>().Prepend(T("AutoAudio")).ToList();box.SelectedIndex=0;
        }
        Fill(AudioBits,64,96,128,160,192,224,256,320,384,448,512,640);
        Fill(AudioQuality,0,1,2,3,4,5,6,7,8,9);
        Fill(AudioRate,22050,32000,44100,48000,88200,96000);
        Fill(AudioChannels,1,2,4,6,8);
        AudioCodec.ItemsSource=pair.AudioEncoders;
        AudioCodec.SelectedIndex=Math.Max(0,Array.IndexOf(pair.AudioEncoders,"aac"));
        AudioMode.SelectedIndex=0;
    }

    record ProbeResult(string State,string Detail);
    Dictionary<string,ProbeResult> probes=new();
    string probeFile="";
    static string Fingerprint(string exe){
        using var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        var signature=exe+File.GetLastWriteTimeUtc(exe).Ticks+new FileInfo(exe).Length;
        foreach(var name in key?.GetSubKeyNames()??[]){
            if(!int.TryParse(name,out _))continue;
            using var gpu=key!.OpenSubKey(name);
            signature+=$"/{gpu?.GetValue("DriverDesc")}/{gpu?.GetValue("DriverVersion")}/{gpu?.GetValue("MatchingDeviceId")}";
        }
        return Path.Combine(Local,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(signature)))+".json");
    }
    bool SupportedEncoder(string name)=>!specs[name].Hardware||probes.GetValueOrDefault(name)?.State is "OkGpu" or "PartialGpu";
    void FilterCodecs(object? sender,RoutedEventArgs? e){
        var previous=Codec.SelectedItem as string;
        var available=specs.Where(k=>SupportedOnly.IsChecked!=true||SupportedEncoder(k.Key)).Select(k=>k.Key).ToArray();
        if(available.Length==0){SupportedOnly.IsChecked=false;available=specs.Keys.ToArray();}
        if(Codec.ItemsSource is string[] old&&old.SequenceEqual(available))return;
        Codec.ItemsSource=available;
        Codec.SelectedItem=previous!=null&&available.Contains(previous)?previous:available.FirstOrDefault();
        RefreshButtons();
    }
    async void ScanGpuNow(object sender,RoutedEventArgs e)=>await Work("Testing",token=>ScanDevices(token,true));
    async Task ScanDevices(CancellationToken token,bool force){
        if(tools==null)return;
        probes=new();probeFile="";
        try{
            probeFile=await Task.Run(()=>Fingerprint(tools.FFmpeg));
            if(!force&&File.Exists(probeFile))probes=JsonSerializer.Deserialize<Dictionary<string,ProbeResult>>(await File.ReadAllTextAsync(probeFile,token))??new();
        }catch(Exception ex) when(ex is not OperationCanceledException){Log(ex.Message);}
        foreach(var (codec,s) in specs.Where(k=>k.Value.Hardware)){
            if(probes.TryGetValue(codec,out var prior)&&prior.State is "OkGpu" or "PartialGpu" or "BadGpu")continue;
            Status.Text=T("Testing")+" "+codec;
            try{
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(8000);
                await Spec.CheckHardware(tools,new(codec,s.Speed,s.Default),timeout.Token,null);
                probes[codec]=new("OkGpu",s.Speed);
            }catch(Exception ex){
                token.ThrowIfCancellationRequested();
                var reason=ex.Message;
                probes[codec]=new(reason.Contains("error 30")||reason.Contains("No capable devices")?"BadGpu":"RetryGpu",reason);
            }
        }
        ReportDevices();
    }
    void ReportDevices(){
        try{Directory.CreateDirectory(Local);File.WriteAllText(probeFile,JsonSerializer.Serialize(probes));}catch(Exception ex){Log(ex.Message);}
        FilterCodecs(null,null);
        SetReport(T("GpuLabel"));
        GpuGrid.ItemsSource=specs.Where(k=>k.Value.Hardware).Select(k=>{
            var p=probes.GetValueOrDefault(k.Key);
            return new{Codec=k.Key,State=T(p?.State??"UnknownGpu"),Detail=p?.Detail};
        }).ToList();
        LayoutReport();
    }
}
