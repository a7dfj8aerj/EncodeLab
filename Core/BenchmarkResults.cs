namespace EncodeLab.Core;

// Keep raw measurements for numeric sorting and aggregate each metric independently.
public record BenchRow(int Number,bool Detailed,double Seconds,double Fps,double Speed,double MiB)
{
    public static BenchRow Timed(int number,bool detailed,BenchMeasurement measurement)=>
        new(number,detailed,measurement.Seconds,measurement.Fps,measurement.Speed,measurement.Bytes/1048576d);

    public static BenchRow[] Medians(IEnumerable<BenchRow> timed)=>
        timed.Where(x=>x.Number>0).GroupBy(x=>x.Detailed).OrderBy(group=>group.Key)
        .Select(group=>new BenchRow(0,group.Key,
            BenchmarkPlan.Median(group.Select(x=>x.Seconds)),
            BenchmarkPlan.Median(group.Select(x=>x.Fps)),
            BenchmarkPlan.Median(group.Select(x=>x.Speed)),
            BenchmarkPlan.Median(group.Select(x=>x.MiB)))).ToArray();

    public static double? ElapsedChange(BenchRow[] medians)
    {
        var basic=medians.FirstOrDefault(x=>!x.Detailed);
        var details=medians.FirstOrDefault(x=>x.Detailed);
        return basic is {Seconds:>0} && details!=null ? (details.Seconds/basic.Seconds-1)*100:null;
    }

    public string TimeText=>Seconds.ToString("F3");
    public string FpsText=>Fps.ToString("F2");
    public string SpeedText=>BenchmarkPlan.SpeedLabel(Speed);
    public string SizeText=>MiB.ToString("F2");
    public string TabSeparated(string display,string median)=>
        string.Join('\t',Number==0?median:Number.ToString(),display,TimeText,FpsText,SpeedText,SizeText);
}
