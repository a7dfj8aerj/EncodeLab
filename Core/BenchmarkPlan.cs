using System.Globalization;
namespace EncodeLab.Core;

public record BenchmarkPlan(Profile Profile,int Length,int Repeats,bool CompareDetails,
    string Resolution,int Fps,Source? Video=null,int Start=0,bool Warm=true,int Pattern=0)
{
    public static readonly string[] Sizes=["640x360","1280x720","1920x1080","2560x1440","3840x2160"];
    public static readonly int[] Rates=[24,25,30,50,60];
    public Clip? Segment=>Video==null?null:new Clip(Start,Length);
    public int Timed=>Repeats*(CompareDetails?2:1);
    public int Count=>Timed+(Warm?1:0);
    public void Validate(Spec spec){
        if(Repeats is <1 or >10 || Length is <1 or >60 || Start<0 ||
            (Video!=null && (Video.Hdr || (Video.Seconds>0 && Start+Length>Video.Seconds+.001))) ||
            !Sizes.Contains(Resolution)||!Rates.Contains(Fps))
            throw new ArgumentException("BenchRange");
        if(!spec.Speeds.Contains(Profile.Preset)||Profile.Crf<spec.Min||Profile.Crf>spec.Max)
            throw new ArgumentException("InvalidProfile");
        Spec.Arguments(Profile);
    }
    public IEnumerable<bool> Schedule(bool initial){
        if(Warm)yield return CompareDetails?false:initial; // warm-up
        for(int i=0;i<Repeats;i++){
            if(!CompareDetails)yield return initial;
            else {yield return i%2==1; yield return i%2==0;}
        }
    }
    public async Task<Source> Prepare(Tools tools,string directory,CancellationToken token,IProgress<string>? log=null)
    {
        Validate(Spec.For(Profile.Encoder)??throw new ArgumentException("InvalidProfile"));
        await Spec.CheckHardware(tools,Profile,token,log);
        if(Video!=null)return Video;
        string path=Path.Combine(directory,"pattern.mkv");
        string[] fixture=tools.Encoders.Contains("libx264")?["-c:v","libx264","-preset","ultrafast","-crf","16"]:
            tools.Encoders.Contains("ffv1")?["-c:v","ffv1"]:tools.Encoders.Contains("mpeg4")?["-c:v","mpeg4","-q:v","2"]:throw new InvalidDataException("NeedFixture");
        await Engine.Run(tools.FFmpeg,["-v","error","-nostdin","-n","-f","lavfi","-i",
            Graph(Pattern,Resolution,Fps,Length),"-r",Fps.ToString(),"-frames:v",(Length*Fps).ToString(),..fixture,path],token,log);
        return await HdrTags.Probe(tools,path,token);
    }
    public static string Graph(int pattern,string resolution,int fps,int seconds)
    {
        var size=resolution.Split('x').Select(int.Parse).ToArray();
        int w=size[0],h=size[1];
        string src=$"testsrc2=size={resolution}:rate={fps}";
        string Scene(int id)=>id switch{
            0=>src,
            1=>src+",rotate=angle=4*t:fillcolor=black,scroll=horizontal=0.025:vertical=0.014",
            2=>$"zoneplate=s={resolution}:r={fps}:kx2=140:ky2=112:kxy=36:kt=13",
            3=>src+",noise=alls=22:allf=t+u:all_seed=8421",
            4=>$"color=c=0x183758:s={resolution}:r={fps}[bg];color=c=0x25d3bc:s={w/5}x{h/4}:r={fps}[tile];[bg][tile]overlay=x='(W-w)*(1+sin(t*3))/2':y='(H-h)*(1+cos(t*4))/2'",
            5=>$"color=c=0xeef4fa:s={resolution}:r={fps},drawgrid=w=94:h=32:t=1:c=0x607080,drawbox=x=0:y=0:w=iw:h=30:c=0x144975:t=fill,drawgrid=w=iw:h=8:t=2:c=0x24456a@0.7,scroll=vertical=0.006",
            6=>src+",eq=brightness=-0.36:contrast=0.24:saturation=0.45,noise=alls=4:allf=t+u:all_seed=921",
            7=>$"testsrc2=size={w*5/4}x{h*5/4}:rate={fps},drawgrid=w=29:h=19:t=1:c=white@0.4,crop={w}:{h}:(iw-ow)*(1+sin(t*1.7))/2:(ih-oh)*(1+cos(t*1.3))/2",
            _=>throw new ArgumentOutOfRangeException(nameof(id))};
        int count=pattern==8?8:1,total=fps*seconds;
        var scenes=Enumerable.Range(0,count).Select(i=>{
            int frames=total/count+(i<total%count?1:0);
            var scene=Scene(count==1?pattern:i);
            return $"{scene},format=yuv420p,setsar=1,trim=end_frame={frames},setpts=PTS-STARTPTS"+(count==1?"":$"[s{i}]");
        });
        return string.Join(";",scenes)+(count==1?"":";"+string.Concat(Enumerable.Range(0,count).Select(i=>$"[s{i}]"))+$"concat=n={count}:v=1:a=0,settb=1/{fps},setpts=N");
    }
    public static double Median(IEnumerable<double> items)
    {
        var values=items.Order().ToArray();
        if(values.Length==0)throw new ArgumentException();
        return (values[(values.Length-1)/2]+values[values.Length/2])/2;
    }
    public static string SpeedLabel(double speed)=>speed>0&&double.IsFinite(speed)
        ? (speed<.005?"<0.01":speed.ToString("F2",CultureInfo.InvariantCulture))+"×":"—";
}
public record BenchMeasurement(double Seconds,long Frames,double MediaSeconds,long Bytes)
{
    public double Fps=>Frames/Seconds;
    public double Speed=>MediaSeconds/Seconds;
    public string Summary=>$"{Seconds:F3} s    {Fps:F2} fps    {BenchmarkPlan.SpeedLabel(Speed)}    {Bytes/1048576d:F2} MiB";
}
