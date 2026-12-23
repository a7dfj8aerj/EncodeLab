using EncodeLab.Core;
using static EncodeLab.Core.Engine;

static class MetricTests
{
    public static async Task Verify(Tools tools,Action<bool,string> check,CancellationToken ct)
    {
        var dir=Directory.CreateTempSubdirectory("EncodeLab-ssim2-");
        try{
            string input=Path.Combine(dir.FullName,"source ü.mp4");
            await Run(tools.FFmpeg,["-v","error","-f","lavfi","-i","testsrc2=size=256x144:rate=10:duration=3",
                "-c:v","libx264","-bf","3",input],ct);
            var source=Parse(input,await Run(tools.FFprobe,ProbeArgs(input),ct));
            var clip=new Clip(1,1);
            var only=new MetricOptions(false,false,false,true);
            string reference=input+".ref.mkv";
            await HdrTags.Reference(tools,source,clip,reference,ct);
            var perfect=await Score(tools,source,clip,reference,ct,metrics:only);
            check(perfect is {Ssim2:100,Ssim2P1:100,Ssim2P5:100,Vmaf:null,Psnr:null,Ssim:null},"identity, SSIMULACRA2 alone");
            var profile=new Profile("libx264","medium",40);
            string sample=input+".sample.mkv";
            await Encode(tools,source,profile,clip,sample,ct);
            var progress=new QualityProgress(1,10);
            var all=await Score(tools,source,clip,sample,ct,progress:progress,metrics:new(Ssim2:true));
            Console.WriteLine(all);
            check(all.Ssim2<100 && all.Ssim2P1<=all.Ssim2P5 && all.Psnr>0 && all.Ssim>0 && (!tools.Vmaf || all.Vmaf>0),"combined scoring");
            check(progress.Latest is {End:true,Frame:10},"per-frame progress");
            var row=new Entry("run",DateTime.Now,input,tools.FFmpeg,clip,profile,sample,1234,1,all,1);
            var cache=FrameCache.Read(tools,row,MetricOptions.Name);
            check(cache?.Length==10 && Math.Abs(cache.Average(x=>x.Score)-all.Ssim2!.Value)<.001,"frame cache");
            var again=await Analysis.Curve(tools,row,MetricOptions.Name,ct);
            check(again.SequenceEqual(cache!),"recomputed SSIMULACRA2 timeline matches cache");
            var negative=row with {Scores=all with{Ssim2=-12.5,Ssim2P1=-22,Ssim2P5=-15}};
            string history=Path.Combine(dir.FullName,"history.jsonl");
            History.Append(history,negative);
            var restored=History.Read(history).Single();
            check(restored.Metric("SSIMULACRA2 P1")==-22 && restored.Metric("SSIMULACRA2 P5")==-15 &&
                HistoryTools.Value(restored,"Scores.Ssim2")==-12.5,"negative history values");
            check(History.Recommend([restored],1,MetricOptions.Name,-13)!=null &&
                History.Recommend([restored],1,MetricOptions.Name,0)==null,"negative recommendation threshold");
            check(HistoryTools.Csv([restored],Enumerable.Repeat("field",22)).Contains("-12.50") &&
                Insights.Fields(restored).Length==22,"CSV exports SSIMULACRA2");
            var best=await Matcher.Find(new Candidate(tools,profile,20,25),[clip],MetricOptions.Name,80,
                (p,c)=>Task.FromResult(row with {Profile=p,Scores=all with{Ssim2=103-p.Crf}}),ct);
            check(best?.Settings.Crf==23,"SSIMULACRA2 matching");
            check(!only.Supported(tools,true).Any && !new MetricOptions().Ssim2,"skip HDR and opt in");
            var basic=await Score(tools,source,clip,sample,ct);
            check(basic.Ssim2==null && basic.Ssim==all.Ssim && basic.Psnr==all.Psnr && basic.Vmaf==all.Vmaf,"default scores unchanged");
            var psnr=await Score(tools,source,clip,sample,ct,metrics:new(false,false,true));
            check(psnr.Ssim==null && psnr.Psnr==basic.Psnr && psnr.Vmaf==null,"PSNR only");
        }finally{dir.Delete(true);}
    }
}
