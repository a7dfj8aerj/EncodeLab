using EncodeLab.Core;
using static EncodeLab.Core.Engine;

static class FrameAlignment
{
    public static async Task Verify(Tools tools,Action<bool,string> check,CancellationToken ct)
    {
        var dir=Directory.CreateTempSubdirectory("EncodeLab-timing-");
        string FilePath(string name)=>Path.Combine(dir.FullName,name);
        async Task<string> Streams(string path)=>(await Run(tools.FFprobe,["-v","error","-show_entries",
            "stream=codec_type","-of","csv=p=0",path],ct)).Trim();
        async Task<string[]> Frames(string path,params string[] filters){
            var data=await Run(tools.FFmpeg,["-v","error","-i",path,"-map","0:V:0",..filters,
                "-fps_mode","passthrough","-f","framemd5","-"],ct);
            return data.Split('\n').Where(x=>x.StartsWith("0,")).Select(x=>x.Split(',').Last().Trim()).ToArray();
        }
        try{
            foreach(var (rate,count) in new[]{("24000/1001",48),("24",48),("25",50),("30000/1001",60),("60",120)}){
                string input=FilePath(count+"-"+rate.Replace('/','-')+".mp4");
                await Run(tools.FFmpeg,["-v","error","-f","lavfi","-i",$"testsrc2=size=160x96:rate={rate}:duration=25",
                    "-f","lavfi","-i","anullsrc=r=48000","-t","25","-c:v","libx264","-bf","3","-g","200","-c:a","aac",input],ct);
                var source=Parse(input,await Run(tools.FFprobe,ProbeArgs(input),ct));
                var clip=new Clip(22,2);
                // Decode from the beginning to avoid using the same seek as the code under test.
                var expected=await Frames(input,"-vf","trim=start=22:end=24");
                var reference=input+".ref.mkv";
                await HdrTags.Reference(tools,source,clip,reference,ct);
                check(expected.Length==count && Enumerable.SequenceEqual(expected,await Frames(reference)),rate+" FFV1 reference, all frames");
                check(await ComparisonSample(tools,reference,input+".unused.mkv",ct)==reference,rate+" aligned video skips remux");
                // Also exercise B-frame reordering in the encoded sample and compare
                // the source-seek score against the verified lossless reference.
                var lossy=input+".x264.mkv";
                await Encode(tools,source,new("libx264","medium",22),clip,lossy,ct,audio:new AudioPlan("aac",128));
                var displayed=await ComparisonSample(tools,lossy,lossy+".video.mkv",ct);
                check(await Streams(displayed)=="video" && await Streams(reference)=="video",rate+" both viewer inputs video only");
                var decoded=await Frames(lossy);
                check(decoded.Length==count && Enumerable.SequenceEqual(decoded,await Frames(displayed)),rate+" x264 display order");
                var referenceSource=Parse(reference,await Run(tools.FFprobe,ProbeArgs(reference),ct));
                var direct=await Score(tools,source,clip,lossy,ct);
                var baseline=await Score(tools,referenceSource,new(0,3),displayed,ct);
                check(direct==baseline,rate+" x264 scores agree with FFV1 reference");
                foreach(var codec in new[]{"copy","aac"}){
                    var sample=input+"."+codec+".mkv";
                    var profile=new Profile("ffv1","—",0);
                    await Encode(tools,source,profile,clip,sample,ct,audio:new AudioPlan(codec,128));
                    var right=await ComparisonSample(tools,sample,sample+".video.mkv",ct);
                    check(Enumerable.SequenceEqual(expected,await Frames(right)),rate+" "+codec+" first through last frame");
                    check(right!=sample && await Streams(right)=="video" && (await Streams(sample)).Contains("audio"),
                        rate+" "+codec+" viewer video only, saved audio retained");
                    if(codec=="copy")continue;
                    var quality=await Score(tools,source,clip,sample,ct);
                    var entry=new Entry("sync",DateTime.Now,input,tools.FFmpeg,clip,profile,sample,1,1,quality,1);
                    check(quality.Ssim==1 && double.IsPositiveInfinity(quality.Psnr),rate+" exact SSIM/PSNR");
                    foreach(var metric in tools.Vmaf?new[]{"VMAF","SSIM","PSNR"}:new[]{"SSIM","PSNR"}){
                        var cache=FrameCache.Read(tools,entry,metric);
                        var curve=await Analysis.Curve(tools,entry,metric,ct);
                        check(cache?.Length==count && curve.Length==count && cache.Select(x=>x.Score).SequenceEqual(curve.Select(x=>x.Score)),
                            rate+" "+metric+" scored and plotted every frame");
                    }
                }
            }
        }finally{dir.Delete(true);}
    }
}
