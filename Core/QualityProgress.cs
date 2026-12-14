using System.Diagnostics;

namespace EncodeLab.Core;

// The metric filters align decoded frames on a synthetic 25 Hz timeline.
// Use the real clip duration and frame count for progress and speed.
public sealed class QualityProgress(double duration,long? frames=null)
{
    readonly Telemetry raw=new();
    readonly Stopwatch clock=Stopwatch.StartNew();
    long total=frames is >0 ? frames.Value : 0;
    double[]? timeline;
    public double Duration {get;}=duration;
    public double Elapsed=>clock.Elapsed.TotalSeconds;
    public long? TotalFrames=>Interlocked.Read(ref total) is >0 and var n?n:null;
    public void Stop()=>clock.Stop();
    public void Accept(string line)=>raw.Accept(line);

    // The graph already needs these timestamps. Reuse them for variable-frame-rate clips.
    internal void SetTimeline(double[] timestamps)
    {
        if(timestamps.Length==0)return;
        Volatile.Write(ref timeline,timestamps);
        Interlocked.Exchange(ref total,timestamps.Length);
    }

    public Snapshot? Latest
    {
        get
        {
            var sample=raw.Latest;
            if(sample==null)return null;
            double elapsed=Elapsed;
            double? fraction=null,media=null;
            if(sample.Frame is long frame && TotalFrames is long count){
                fraction=Math.Clamp((double)frame/count,0,1);
                if(Duration>0){
                    var ts=Volatile.Read(ref timeline);
                    media=ts!=null && frame<ts.Length ? Math.Clamp(ts[frame]-ts[0],0,Duration) : Duration*fraction;
                }
            }
            double? rate=media is >0 && elapsed>0?media/elapsed:null;
            return new(sample.Frame,sample.Fps,rate,null,null,media,fraction,sample.End);
        }
    }

    public static double JobFraction(bool includesQuality,double? encodeFraction,double? qualityFraction)
    {
        if(!includesQuality)return encodeFraction??0;
        return qualityFraction.HasValue ? .5+.5*qualityFraction.Value : .5*(encodeFraction??0);
    }
}
