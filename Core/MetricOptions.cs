namespace EncodeLab.Core;

public record MetricOptions(bool Vmaf=true,bool Ssim=true,bool Psnr=true,bool Ssim2=false)
{
    public const string Name="SSIMULACRA2";
    public static string Helper=>Path.Combine(AppContext.BaseDirectory,"encodelab-ssim2"+(OperatingSystem.IsWindows()?".exe":""));
    public static bool Available=>File.Exists(Helper);
    public bool Any=>Ssim||Psnr||Vmaf||Ssim2;
    public MetricOptions Supported(Tools tools,bool hdr)=>this with{Vmaf=Vmaf&&tools.Vmaf,Ssim2=Ssim2&&!hdr};
    public MetricOptions Include(string metric)=>metric switch{
        "VMAF"=>this with{Vmaf=true},"SSIM"=>this with{Ssim=true},"PSNR"=>this with{Psnr=true},
        Name=>this with{Ssim2=true},_=>throw new ArgumentException("Metric")};
    public string[] Names()=>new[]{"VMAF","SSIM","PSNR",Name}.Where(s=>Include(s)==this).ToArray();
    public static bool ValidTarget(string metric,double value)=>double.IsFinite(value)
        && (value>=0||metric.StartsWith(Name,StringComparison.Ordinal))
        && (metric=="PSNR"||value<=(metric=="SSIM"?1:100));
}
