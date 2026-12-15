namespace EncodeLab.Core;

public record AudioPlan(string Codec="copy",int Kbps=0,int Rate=0,int Channels=0,int Quality=-1)
{
    public string[] Arguments()
    {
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
