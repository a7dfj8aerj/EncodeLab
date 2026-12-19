using Microsoft.VisualBasic.FileIO;
using System.Globalization;
namespace EncodeLab.Core;

public static class ImportList
{
    public static (List<Entry> Items,int Invalid) Read(string file)
    {
        List<Entry> items=new();
        int invalid=0;
        if(Path.GetExtension(file).Equals(".jsonl",StringComparison.OrdinalIgnoreCase)){
            items.AddRange(History.Read(file));
            return(items,File.ReadLines(file).Count(s=>!string.IsNullOrWhiteSpace(s))-items.Count);
        }
        using var parser=new TextFieldParser(file){HasFieldsEnclosedInQuotes=file.EndsWith(".csv",StringComparison.OrdinalIgnoreCase),TrimWhiteSpace=false};
        parser.SetDelimiters(parser.HasFieldsEnclosedInQuotes?",":"\t");
        parser.ReadFields();
        while(!parser.EndOfData){
            try{
                var a=parser.ReadFields()!;
                if(a.Length<14||string.IsNullOrWhiteSpace(a[0]))throw new FormatException();
                if(a.Length<=15)a=[..a[..6],"—","—",..a[6..]];
                double? N(int i)=>double.TryParse(a[i],NumberStyles.Float,CultureInfo.InvariantCulture,out var n)?n:null;
                bool hdr=a[1].StartsWith("HDR · TM VMAF · ");
                var interval=a[1].Replace("HDR · TM VMAF · ","");
                bool full=interval.StartsWith("Full · ");
                var parts=interval.Replace("Full · ","0 + ").Replace("s","").Split('+');
                var clip=new Clip(int.Parse(parts[0]),int.Parse(parts[1]));
                var profile=new Profile(a[2],a[3],int.TryParse(a[4].Split(' ')[^1],out var q)?q:0);
                var date=DateTime.Parse(a[13],CultureInfo.InvariantCulture);
                var score=new Quality(N(5),N(8)??double.NaN,N(9)??double.NaN,N(6),N(7));
                items.Add(new(full?Guid.NewGuid().ToString("N"):"import-"+a[13],date,a[0],a[14],clip,profile,a[15],checked((long)((N(10)??throw new FormatException())*1048576)),N(11)??0,score,int.Parse(a[12]),BuildVersion:a.ElementAtOrDefault(17),EncodeCommand:a.ElementAtOrDefault(18),Full:full,HdrMetrics:hdr));
            }catch(Exception ex) when(ex is FormatException or IndexOutOfRangeException or OverflowException or MalformedLineException){invalid++;}
        }
        return(items,invalid);
    }
}
