using System.Diagnostics;

namespace EncodeLab.Core;

public record Suggestion(int[] Starts,int Length,string Reason);
public record WindowStats(int Start,double Brightness,double Detail,double Motion);
public static class Sampling
{
    const int W=160,H=90,Pixels=W*H;

    public static Suggestion Fallback(double seconds)
    {
        int length=seconds>0?Math.Min(15,(int)Math.Ceiling(seconds)):15;
        return new([Math.Max(0,(int)(seconds-length)/2)],length,seconds<=15?"Short":"Middle");
    }

    public static Suggestion Choose(double seconds,List<WindowStats> probes)
    {
        var valid=probes.Where(p=>p.Brightness is >12 and <245 && p.Detail>0.8).ToList();
        if(valid.Count<2)return Fallback(seconds);
        double Median(Func<WindowStats,double> f)=>valid.Select(f).Order().ElementAt(valid.Count/2);
        var m=Median(p=>p.Motion);
        var d=Median(p=>p.Detail);
        var typical=valid.OrderBy(p=>Math.Abs(p.Detail-d)/(1+d)+Math.Abs(p.Motion-m)/(2+m))
            .ThenBy(p=>Math.Abs(p.Start+7.5-seconds/2)).First();
        var picks=new List<int>{typical.Start};
        void Extra(Func<WindowStats,double> f,double threshold)
        {
            var extra=valid.Where(w=>picks.All(t=>Math.Abs(t-w.Start)>=15)).MaxBy(f);
            if(extra!=null && f(extra)>threshold)picks.Add(extra.Start);
        }
        Extra(x=>x.Motion,m*1.5+3);
        Extra(x=>x.Detail,d*1.3+1);
        return new(picks.ToArray(),15,picks.Count>1?"Varied":"Typical");
    }

    // Seek into the interior instead of decoding the entire file. Measure six
    // grayscale thumbnails around the middle of each candidate clip.
    public static async Task<Suggestion> Suggest(Tools tools,Source s,CancellationToken token)
    {
        if(s.Seconds<30)return Fallback(s.Seconds);
        var candidates=new List<WindowStats>();
        foreach(var fraction in new[]{.5,.18,.32,.68,.82,.42,.58})
        {
            token.ThrowIfCancellationRequested();
            int start=(int)Math.Clamp(s.Seconds*fraction-7,0,s.Seconds-15);
            if(candidates.Any(c=>Math.Abs(c.Start-start)<3))continue;
            var info=new ProcessStartInfo(tools.FFmpeg) {UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var a in new[]{"-v","error","-nostdin","-ss",(start+6).ToString(),"-threads","2","-i",s.Path,
                "-map","0:V:0","-vf","fps=2,scale=160:90:flags=area,format=gray","-frames:v","6",
                "-threads","1","-f","rawvideo","pipe:1"})info.ArgumentList.Add(a);
            using var proc=Process.Start(info)!;
            using var stop=token.Register(()=>{try{proc.Kill(true);}catch(Exception){}});
            var error=proc.StandardError.ReadToEndAsync();
            using var memory=new MemoryStream();
            await proc.StandardOutput.BaseStream.CopyToAsync(memory).ConfigureAwait(false);
            await Task.WhenAll(proc.WaitForExitAsync(),error).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if(proc.ExitCode!=0 || memory.Length<2*Pixels)continue;
            var b=memory.ToArray();
            double light=0,edges=0,move=0;
            for(int i=0;i<b.Length;i++)
            {
                light+=b[i];
                if(i%W!=0)edges+=Math.Abs(b[i]-b[i-1]);
                if(i%Pixels>=W)edges+=Math.Abs(b[i]-b[i-W]);
                if(i>=Pixels)move+=Math.Abs(b[i]-b[i-Pixels]);
            }
            candidates.Add(new(start,light/b.Length,edges/(2*b.Length),move/(b.Length-Pixels)));
        }
        return Choose(s.Seconds,candidates);
    }
}
