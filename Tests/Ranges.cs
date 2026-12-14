using EncodeLab.Core;

static class Ranges
{
    public static async Task Run(Tools tools)
    {
        var errors=new List<string>();
        foreach(var codec in tools.Encoders.Where(c=>Spec.For(c) is {Hardware:false}))
        {
            var help=await Engine.Run(tools.FFmpeg,["-h","encoder="+codec],default);
            var s=Spec.For(codec,help)??throw new Exception("Help: "+codec);
            if(codec=="libsvtav1")s=await Spec.CheckAliases(tools,s,default);
            var profiles=s.Speeds.Select(v=>new Profile(codec,v,s.Default)).Append(new(codec,s.Speed,s.Min)).Append(new(codec,s.Speed,s.Max)).Distinct();
            foreach(var p in profiles)
            {
                try{
                    var info=await Engine.Run(tools.FFmpeg,["-v","warning","-nostdin","-f","lavfi","-i","color=size=256x144:rate=25","-frames:v","1",..Spec.Arguments(p),"-f","null","-"],default);
                    Console.WriteLine("PASS "+p+" "+string.Join(" ",info.Split('\n').Where(x=>x.Contains("clamp",StringComparison.OrdinalIgnoreCase)||x.Contains("preset ",StringComparison.OrdinalIgnoreCase))));
                }
                catch(Exception ex){Console.WriteLine("FAIL "+p+" "+ex.Message);errors.Add(codec);}
            }
        }
        if(errors.Count>0)throw new Exception("Failed range probes: "+string.Join(", ",errors));
    }
}
