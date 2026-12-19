namespace EncodeLab.Core;

public record AudioPlan(string Codec="copy",int Kbps=0,int Rate=0,int Channels=0,int Quality=-1)
{
    public AudioPlan[]? Tracks {get;init;}
    public override string ToString()=>Tracks==null ? Codec+(Kbps>0?$" {Kbps}k":"") :
        string.Join("   ",Tracks.Select((a,i)=>$"#{i+1} {a}"));
    public string[] Arguments()
    {
        if(Tracks!=null){
            var result=new List<string>();
            int output=0;
            for(int input=0;input<Tracks.Length;input++){
                var plan=Tracks[input];
                if(plan.Tracks!=null)throw new InvalidDataException("InvalidProfile");
                if(plan.Codec=="none")continue;
                var options=plan.Arguments();
                result.AddRange(["-map",$"0:a:{input}"]);
                for(int k=2;k<options.Length;k+=2){
                    var option=options[k].Split(':')[0];
                    result.AddRange([$"{option}:a:{output}",options[k+1]]);
                }
                output++;
            }
            return output==0?["-an"]:result.ToArray();
        }
        if(Codec=="none")return ["-an"];
        if(!System.Text.RegularExpressions.Regex.IsMatch(Codec,@"^[a-zA-Z0-9_]+$"))throw new ArgumentException(nameof(Codec));
        List<string> args=["-map","0:a?","-c:a",Codec];
        if(Codec!="copy"){
            if(Quality>=0)args.AddRange(["-q:a",Quality.ToString()]);
            else if(Kbps>0)args.AddRange(["-b:a",Kbps+"k"]);
            if(Rate>0)args.AddRange(["-ar",Rate.ToString()]);
            if(Channels>0)args.AddRange(["-ac",Channels.ToString()]);
        }
        return args.ToArray();
    }
}
