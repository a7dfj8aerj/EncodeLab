using System.Globalization;
namespace EncodeLab.Core;

public record BenchmarkPlan(Profile Profile,int Length,int Repeats,bool CompareDetails,
    string Resolution,int Fps,Source? Video=null,int Start=0)
{
    public static readonly string[] Sizes=["640x360","1280x720","1920x1080","2560x1440","3840x2160"];
    public static readonly int[] Rates=[24,25,30,50,60];
    public Clip? Segment=>Video==null?null:new Clip(Start,Length);
    public int Count=>1+Repeats*(CompareDetails?2:1);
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
        yield return CompareDetails?false:initial; // warm-up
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
            $"testsrc2=size={Resolution}:rate={Fps}:duration={Length}",..fixture,path],token,log);
        return await HdrTags.Probe(tools,path,token);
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
