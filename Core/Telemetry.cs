using System.Globalization;

namespace EncodeLab.Core;

// One producer per FFmpeg process. Publish a complete record only at progress=...
// A slow renderer can skip snapshots without building up work on the UI thread.
public sealed record Snapshot(long? Frame,double? Fps,double? Speed,long? Bytes,
    double? Kbps,double? MediaSeconds,double? Fraction,bool End)
{
    public double? Remaining(double duration) =>
        !End && Speed is >0 && MediaSeconds is >0 && duration>MediaSeconds ?
        (duration-MediaSeconds.Value)/Speed.Value : null;
}

public sealed class Telemetry
{
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    long? frame,bytes;
    double? fps,speed,kbps,seconds;
    Snapshot? latest;
    public Snapshot? Latest=>Volatile.Read(ref latest);
    public double Duration {get;private set;}
    public long? TotalFrames {get;private set;}
    internal Telemetry(){}
    public Telemetry(Source source,Clip? clip)
    {
        Duration=clip==null?source.Seconds:source.Seconds>0?
            Math.Min(clip.Length,Math.Max(0,source.Seconds-clip.Start)):clip.Length;
        TotalFrames=clip==null ? source.Frames : null;
    }
    static double? Positive(ReadOnlySpan<char> s) =>
        double.TryParse(s,NumberStyles.Float,Inv,out var value)&&double.IsFinite(value)&&value>0 ? value:null;
    static long? Count(ReadOnlySpan<char> s) =>
        long.TryParse(s,NumberStyles.Integer,Inv,out long value)&&value>=0?value:null;

    public void Accept(string line)
    {
        int eq=line.IndexOf('=');
        if(eq<1)return;
        var value=line.AsSpan(eq+1).Trim();
        switch(line.AsSpan(0,eq))
        {
            case "frame": frame=Count(value);break;
            case "fps": fps=Positive(value);break;
            case "speed": speed=Positive(value.TrimEnd('x'));break;
            case "total_size": bytes=Count(value);break;
            case "bitrate": kbps=value.EndsWith("kbits/s",StringComparison.Ordinal)?Positive(value[..^7]):null;break;
            case "out_time_us": seconds=Count(value)/1000000d;break;
            case "progress":
                if(!value.SequenceEqual("continue")&&!value.SequenceEqual("end"))break;
                double? fraction=Duration>0&&seconds.HasValue ? Math.Clamp(seconds.Value/Duration,0,.999):null;
                Volatile.Write(ref latest,new Snapshot(frame,fps,speed,bytes,kbps,seconds,fraction,value.SequenceEqual("end")));
                frame=bytes=null;
                fps=speed=kbps=seconds=null;
                break;
        }
    }
}
