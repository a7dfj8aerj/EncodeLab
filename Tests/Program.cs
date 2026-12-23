using EncodeLab.Core;
using static EncodeLab.Core.Engine;

static void Check(bool ok,string label) {
    if(!ok) throw new Exception(label);
    Console.WriteLine("PASS "+label);
}
var ct=CancellationToken.None;
var tool=await Inspect(args.ElementAtOrDefault(0)??"ffmpeg",args.ElementAtOrDefault(1)??"ffprobe",ct);
if(args.Contains("--compare-fixture")){
    string path=Path.Combine(args[3],"source.mkv");
    await Run(tool.FFmpeg,["-v","error","-f","lavfi","-i","testsrc2=size=640x360:duration=4",
        "-pix_fmt","yuv420p10le","-c:v","libx265","-preset","ultrafast","-x265-params",
        "colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc:range=limited",path],ct);
    var source=await HdrTags.Probe(tool,path,ct);
    Check(source.HdrReady,"PQ fixture");
    await HdrTags.Reference(tool,source,new(1,2),Path.Combine(args[3],"reference.mkv"),ct);
    await Encode(tool,source,new("libx265","ultrafast",25),new(1,2),Path.Combine(args[3],"sample.mkv"),ct);
    return;
}
if(args.Contains("--ssim2")){await MetricTests.Verify(tool,Check,ct);return;}
if(args.Contains("--ranges")){await Ranges.Run(tool);return;}
if(args.Contains("--audit")){Check(await DolbyAudit.Check(tool,args[3],args[4],ct,new Progress<string>(Console.WriteLine))>0,"Dolby Vision frame alignment");return;}
await FrameAlignment.Verify(tool,Check,ct);
if(args.Contains("--alignment"))return;
Console.WriteLine(string.Join(" ",tool.Encoders)+" / VMAF "+tool.Vmaf);
var dir=Directory.CreateTempSubdirectory("EncodeLab-");
try {
    var tags=HdrTags.Read(System.Text.Json.JsonDocument.Parse("""{"side_data_list":[{"side_data_type":"DOVI configuration record","dv_profile":7,"dv_level":6,"dv_bl_signal_compatibility_id":6,"bl_present_flag":1,"el_present_flag":1,"rpu_present_flag":1}]}""").RootElement,new HdrTags("bt2020","bt2020nc","tv","test"));
    var dv=new Source("test.mkv",10,"hevc",3840,2160,"yuv420p10le","24","smpte2084",0,0,Tags:tags,Verified:true);
    Check(HdrTags.CanExtract(dv)&&!dv.HdrReady&&!HdrTags.CanExtract(dv with{Tags=tags with{Compatibility=0}}),"DV requires explicit verified base mode");
    Check(!HdrTags.CanExtract(dv with{Tags=tags with{Plus=true}}),"reject mixed dynamic formats");
    var historyPath=Path.Combine(dir.FullName,"full.jsonl");
    var fullRow=new Entry("full",DateTime.Now,"demo","build",new(0,60),new("libx265","slow",24),"demo-out",100,3,null,1,Full:true,Audio:new(){Tracks=[new(),new("none")]});
    History.Append(historyPath,fullRow);
    History.UpdateScore(historyPath,fullRow with{Scores=new(96,.99,45)});
    Check(History.Read(historyPath).Single() is {Full:true,Scores.Vmaf:96,Audio.Tracks.Length:2},"full encode rescore preserves audio and one row");
    var cold=new BenchmarkPlan(new("libx264","fast",24),1,2,true,"640x360",25,Warm:false);
    Check(cold.Count==4&&cold.Schedule(true).SequenceEqual(new[]{false,true,true,false}),"no warm-up comparison");
    Check((cold with{CompareDetails=false}).Schedule(false).Count()==2,"no warm-up speed");
    for(int kind=0;kind<9;kind++){
        var fixture=await (cold with{Pattern=kind}).Prepare(tool,dir.FullName,ct);
        var frames=await Run(tool.FFprobe,["-v","error","-count_frames","-show_entries","stream=nb_read_frames","-of","csv=p=0",fixture.Path],ct);
        Check(frames.Trim()=="25"&&fixture.Width==640&&fixture.Height==360,"Pattern "+kind+" 25 frames");
        File.Delete(fixture.Path);
        int previewSeconds=kind==8?8:4;
        var raw=Path.Combine(dir.FullName,"preview.raw");
        await Run(tool.FFmpeg,["-v","error","-nostdin","-f","lavfi","-i",BenchmarkPlan.Graph(kind,"640x360",12,previewSeconds),"-frames:v",(12*previewSeconds).ToString(),"-pix_fmt","bgra","-threads","1","-f","rawvideo",raw],ct);
        Check(new FileInfo(raw).Length==640*360*4*12*previewSeconds,"Pattern "+kind+" preview");
        File.Delete(raw);
    }
    var src=Path.Combine(dir.FullName,"Ders [çalışma] & 1.mkv");
    await Run(tool.FFmpeg,["-loglevel","error","-f","lavfi","-i","testsrc2=size=320x180:rate=25:duration=4",
        "-f","lavfi","-i","anullsrc=r=48000:cl=stereo","-t","4","-c:v","libx264","-c:a","flac",src],ct);
    async Task<Source> Probe(string p)=>Parse(p,await Run(tool.FFprobe,ProbeArgs(p),ct));
    var info=await Probe(src);
    Check(tool.AudioEncoders.Contains("aac"),"discover AAC");
    foreach(var audio in new[]{new AudioPlan(),new AudioPlan("none"),new AudioPlan("aac",128,44100,1)}){
        var dest=Path.Combine(dir.FullName,audio.Codec+".mkv");
        await Encode(tool,info,new("libx264","ultrafast",26),null,dest,ct,audio:audio);
        var audioOut=await Probe(dest);
        Check(audio.Codec=="none"?audioOut.Audio==0:audioOut.Info?.AudioCodec==(audio.Codec=="copy"?"flac":"aac"),"full audio "+audio.Codec);
    }
    foreach(int tracks in new[]{0,2}){
        var input=Path.Combine(dir.FullName,$"audio-{tracks}.mkv");
        var dest=input+".result.mkv";
        var maps=Enumerable.Repeat(new[]{"-map","0:a:0"},tracks).SelectMany(a=>a);
        await Run(tool.FFmpeg,["-v","error","-i",src,"-map","0:v:0",..maps,"-c","copy",input],ct);
        await Encode(tool,await Probe(input),new("libx264","ultrafast",26),null,dest,ct);
        if(tracks==2){
            var original=await Probe(input);
            var mixed=new AudioPlan{Tracks=[new(),new("aac",128,48000,1)]};
            var muteFirst=new AudioPlan{Tracks=[new("none"),new("aac",96,48000,1)]};
            long size=0;
            foreach(var choice in new[]{mixed,muteFirst,new AudioPlan(),new AudioPlan("none")}){
                string file=input+Guid.NewGuid()+".mkv";
                await Encode(tool,original,new("libx264","ultrafast",26),new Clip(1,2),file,ct,audio:choice);
                var sample=await Probe(file);
                Check(sample.Audio==(choice==mixed||choice.Codec=="copy"&&choice.Tracks==null?2:choice==muteFirst?1:0)&&Math.Abs(sample.Seconds-2)<.15,"audio sample timing "+choice+" "+sample.Seconds);
                if(choice==muteFirst)Check(sample.Info?.AudioCodec=="aac","remapped codec");
                long bytes=await VideoBytes(tool,file,ct);
                Check(size==0||size==bytes,"audio-independent sample size");
                size=bytes;
            }
        }
        Check((await Probe(dest)).Audio==tracks,"default audio count "+tracks);
    }
    Check(info.Width==320 && info.Audio==1 && info.Seconds>=4 && info.CanMeasure,"source with Unicode path");
    Check(MediaInspector.IsConsole(typeof(MediaInspector).Assembly.Location),"Recognize a console PE image");
    if(Array.IndexOf(args,"--gui-image") is int gui && gui>=0)
        Check(!MediaInspector.IsConsole(args[gui+1]),"Recognize a Windows GUI executable");
    try{MediaInspector.IsConsole(src);Check(false,"Reject invalid executable");}
    catch(BadImageFormatException){Check(true,"Reject invalid executable");}
    if(Array.IndexOf(args,"--mediainfo") is int mi && mi>=0){
        string inspector=Path.GetFullPath(args[mi+1]);
        var report=await MediaInspector.Report(inspector,src,ct);
        Check(report.Contains(Path.GetFileName(src))&&report.Contains("Matroska")&&report.Contains("FLAC"),
            "MediaInfo CLI report from a Unicode source with spaces, brackets and ampersand");
        var duplicate=await MediaInspector.Report(inspector,src,ct);
        Check(report==duplicate,"MediaInfo report available after process exit and second launch");
        try{
            await MediaInspector.Report(inspector,src,new CancellationToken(true));
            Check(false,"Cancel report");
        }catch(OperationCanceledException){Check(true,"Cancel report");}
    }
    var fake=info with {Seconds=12,Frames=300};
    var feed=new Telemetry(fake,null);
    foreach(string value in new[]{"frame= 75","fps= 25.05","speed=1.5x","total_size= 2048","bitrate=  321.3kbits/s","out_time_us=3000000"})feed.Accept(value);
    Check(feed.Latest==null,"no partial snapshot");
    feed.Accept("progress=continue");
    Check(feed.TotalFrames==300 && feed.Latest is {Frame:75,Fps:25.05,Speed:1.5,Fraction:.25,Kbps:321.3,Bytes:2048}
        && feed.Latest.Remaining(12)==6,"coherent snapshot, metadata total and ETA");
    foreach(string value in new[]{"frame=76","fps=0.00","out_time_us=N/A","speed=N/A","progress=continue"})feed.Accept(value);
    Check(feed.Latest is {Frame:76,Fps:null,Speed:null,Fraction:null,Kbps:null,Bytes:null},"missing and stale values");
    var unknown=new Telemetry(info with { Seconds=0 },null);
    unknown.Accept("frame=15");unknown.Accept("out_time_us=600000");unknown.Accept("progress=continue");
    Check(unknown.Latest is {Frame:15,Fraction:null,MediaSeconds:0.6},"unknown duration");
    Check(new Telemetry(fake,new Clip(10,15)).Duration==2,"clip truncated by source end");
    var progress60=new QualityProgress(2,120);
    Check(progress60.Latest==null,"quality pass starts without encoding values");
    foreach(var value in new[]{"frame=30","out_time_us=1200000","speed=84x","progress=continue"})progress60.Accept(value);
    var snap=progress60.Latest!;
    Check(snap is {Frame:30,MediaSeconds:0.5,Fraction:.25,Speed:>0} && snap.Speed!=84,"60 fps quality speed uses actual clip duration");
    double then=progress60.Elapsed;
    await Task.Delay(30);
    Check(progress60.Elapsed>then && progress60.Latest!.Speed<snap.Speed,"quality clock and rate update between FFmpeg reports");
    progress60.Stop();
    double stopped=progress60.Elapsed;
    Check(progress60.Elapsed==stopped,"quality clock stops cleanly");
    var absent=new QualityProgress(2);
    absent.Accept("frame=14");absent.Accept("progress=continue");
    Check(absent.Latest is {Frame:14,Fraction:null,Speed:null},"missing total avoids synthetic speed");
    Check(QualityProgress.JobFraction(true,.8,null)==.4 && QualityProgress.JobFraction(true,.99,0)==.5 &&
          QualityProgress.JobFraction(true,1,.4)==.7 && QualityProgress.JobFraction(false,.8,null)==.8,"two-stage and encode-only progress");
    var initial=File.ReadAllBytes(src);
    var preset=new Profile("libx264","fast",25);
    try {await Encode(tool,info,preset,null,src,ct); throw new Exception("overwrite");}
    catch(IOException){Check(initial.SequenceEqual(File.ReadAllBytes(src)),"no overwrite");}
    var full=Path.Combine(dir.FullName,"full.mkv");
    var fullStats=new Telemetry(info,null);
    await Encode(tool,info,preset,null,full,ct,telemetry:fullStats);
    Check(fullStats.Latest is {Frame:100,End:true,Bytes:>0,MediaSeconds:>3.5},"full FFmpeg progress, 100 frames");
    var realtime=new Telemetry(info,null);
    var liveArgs=EncodeArgs(info,preset,null,Path.Combine(dir.FullName,"paced.mkv")).ToList();
    liveArgs.Insert(liveArgs.IndexOf("-i"),"-re");
    int ticks=0;
    await Run(tool.FFmpeg,liveArgs.ToArray(),ct,progress:line=>{
        realtime.Accept(line);
        if(line=="progress=continue" && realtime.Latest is {Frame:>0 and <100})ticks++;
    });
    Check(ticks>0 && realtime.Latest is {End:true,Frame:100},"intermediate live updates before final 100 frames");
    var probe=await Probe(full);
    Check(probe.Audio==1 && Math.Abs(probe.Seconds-info.Seconds)<.1,"full length with audio");
    var clip=new Clip(1,2);
    foreach(var codec in tool.Encoders.Where(x=>Spec.For(x) is {Hardware:false})) {
        var sample=Path.Combine(dir.FullName,codec+".mkv");
        var spec=Spec.For(codec)!; var p=new Profile(codec,codec=="libsvtav1"?"8":spec.Speed,spec.Default); Console.WriteLine(codec);
        var stats=new Telemetry(info,clip);
        await Encode(tool,info,p,clip,sample,ct,telemetry:stats);
        Check(stats.Latest is {Frame:50,End:true} && stats.TotalFrames==null,codec+" 50-frame sample");
        var s=await Probe(sample);
        Check(s.Audio==0 && Math.Abs(s.Seconds-2)<.1,codec+" sample");
        if(codec=="prores_ks")continue;
        var scoring=new QualityProgress(stats.Duration,stats.Latest?.Frame);
        var q=await Score(tool,info,clip,sample,ct,progress:scoring);
        scoring.Stop();
        Check(scoring.Latest is {Frame:50,End:true,Fraction:1,Speed:>0,MediaSeconds:2} && stats.Latest!.Frame==50,
            codec+" independent quality pass with 50 measured frames");
        Check(tool.Vmaf ? q.P1.HasValue&&q.P1<=q.P5 : q.P1==null&&q.P5==null,codec+" percentile availability");
        Check(q.Ssim>.5 && q.Psnr>10 && (!tool.Vmaf || q.Vmaf>0),q.ToString());
    }
    if(args.Contains("--live-score")){
        var testPath=Path.Combine(dir.FullName,"example.mkv");
        await Run(tool.FFmpeg,["-loglevel","error","-f","lavfi","-i","testsrc2=size=1440x1080:rate=25:duration=15",
            "-c:v","libx264","-preset","ultrafast","-crf","27",testPath],ct);
        var film=await Probe(testPath);
        var monitor=new QualityProgress(15,375);
        var measure=Score(tool,film,new Clip(0,15),testPath,ct,progress:monitor);
        var seen=new HashSet<long>();
        while(!measure.IsCompleted){
            if(monitor.Latest is {Frame:>0 and <375,End:false,Speed:>0} record && seen.Add(record.Frame!.Value))
                Console.WriteLine($"Quality measurement {record.Frame}/375 {monitor.Elapsed:F2}s {record.Speed:F2}x");
            await Task.WhenAny(measure,Task.Delay(100));
        }
        var metric=await measure;
        monitor.Stop();
        Check(seen.Count>=2 && monitor.Latest is {Frame:375,End:true,Fraction:1} && metric.Ssim>.99,
            "multiple live reports in a 15s quality pass, final 375 frames");
    }
    using var cancel=new CancellationTokenSource();
    cancel.CancelAfter(12);
    var output=Path.Combine(dir.FullName,"cancel.mkv");
    try {await Encode(tool,info,preset,null,output,cancel.Token);throw new Exception("cancel");}
    catch(OperationCanceledException) {Check(!File.Exists(output)&&dir.GetFiles("*.partial.mkv").Length==0,"cancellation cleanup");}
} finally {dir.Delete(true);}

var grid=Plan.Matrix("libsvtav1",Spec.For("libsvtav1")!,"3,4,5","24 27 30");
Check(grid.Length==9 && grid.Distinct().Count()==9,"3 by 3 matrix");
Check(Plan.Filename("Lesson.01.mp4",grid[4],new(60,15))=="Lesson.01_libsvtav1_preset4_crf27_sample_60s_15s.mkv","names");
Check(Plan.Filename("Lesson.01.mp4",new("ffv1","—",0))=="Lesson.01_ffv1.mkv","lossless names");
Check(Spec.Discover(" V....D my_encoder Test\n A..... my_audio Test").SequenceEqual(["my_encoder"]),"discovery");
Check(Spec.For("av1_nvenc","    p5    16")!.Speeds.Length==1,"NVENC capability filtering");
try {Plan.Matrix("libx264",Spec.For("libx264")!,"slow","68");throw new Exception("range");}
catch(ArgumentException){Check(true,"invalid CRF");}
var scene=Sampling.Choose(360,[new(20,0,0,0),new(50,100,6,1),new(80,110,6,1),new(110,120,7,15),new(165,95,15,2),new(210,90,5,1)]);
Check(scene.Starts.Length==3 && !scene.Starts.Contains(20),"motion, detail and black frame rejection");
var store=Directory.CreateTempSubdirectory("el-history");
try {
    var file=Path.Combine(store.FullName,"test.jsonl");
    foreach(var p in grid.Take(3))
    foreach(var start in new[]{10,20})
        History.Append(file,new("abc",DateTime.Now,"test.mp4","ffmpeg",new(start,10),p,"path",1048576*(40-p.Crf),1,
            new(p.Crf==30?90:96,.99,double.PositiveInfinity),1));
    File.AppendAllText(file,"{broken\n");
    var rows=History.Read(file).ToArray();
    Check(rows.Length==6 && rows[0].Scores?.P1==null && rows[0].Scores?.Psnr==double.PositiveInfinity,"history without percentiles and infinite PSNR");
    Check(History.Recommend(rows,2,"VMAF",95)?.Profile.Crf==27,"quality floor and minimum bytes");
    Check(History.Recommend(rows,3,"VMAF",95)==null,"incomplete groups excluded");
    var video=Path.Combine(store.FullName,"long.mkv");
    await Run(tool.FFmpeg,["-v","error","-f","lavfi","-i","testsrc2=size=320x180:rate=10:duration=65","-c:v","libx264","-preset","ultrafast",video],ct);
    var src=Parse(video,await Run(tool.FFprobe,ProbeArgs(video),ct));
    var plan=await Sampling.Suggest(tool,src,ct);
    Check(plan.Reason=="Typical" && plan.Starts[0]>0,"real low resolution scene scan");
    var clip=new Clip(plan.Starts[0],1);
    var scores=new List<Entry>();
    var batch=Plan.Matrix("libx264",Spec.For("libx264")!,"ultrafast,veryfast","24,30");
    foreach(var p in batch){
        var path=Path.Combine(store.FullName,Plan.Filename(video,p,clip));
        string? captured=null;
        await Encode(tool,src,p,clip,path,ct,capture:s=>captured=s);
        Check(tool.Version?.Contains("ffmpeg version")==true&&captured?.Contains(".partial.mkv")==true,"capture version and command");
        var q=await Score(tool,src,clip,path,ct);
        scores.Add(new("real",DateTime.Now,video,tool.FFmpeg,clip,p,path,new FileInfo(path).Length,1,q,1,BuildVersion:tool.Version,EncodeCommand:captured));
    }
    Check(FrameCache.Read(tool,scores[0],"SSIM")?.Length==10,"saved SSIM frames");
    Check(FrameCache.Read(tool,scores[0] with{Clip=new(0,2)},"SSIM")==null,"invalidate stale timeline");
    foreach(var ext in new[]{"csv","txt"}){
        var export=Path.Combine(store.FullName,"list."+ext);
        File.WriteAllText(export,ext=="csv"?HistoryTools.Csv(scores,["header"]):Insights.Text(scores,["header"]));
        var read=ImportList.Read(export);
        Check(read.Items.Count==4&&read.Invalid==0&&read.Items[0].FileName==scores[0].FileName&&read.Items[0].EncodeCommand==scores[0].EncodeCommand&&read.Items[0].BuildVersion==tool.Version,"import "+ext);
    }
    Check(scores.Count==4 && scores.All(r=>r.Scores?.Ssim>0),"2 by 2 real batch");
} finally {store.Delete(true);}

var p1=new Profile("libx264","fast",21);
var p2=p1 with{Crf=23};
Entry Make(Profile profile,int time,long bytes,double? score)=>new("r",DateTime.Now,"a","ffmpeg",new(time,1),profile,"path",bytes,1,new(score,.9,40),1,2);
var samples=new[]{Make(p1,0,12,94),Make(p1,8,12,99),Make(p2,0,14,96),Make(p2,8,14,97)};
Check(History.Recommend(samples,2,"VMAF",95)?.Profile==p2,"reject weak clip even if mean clears threshold");
Check(History.Recommend([Make(p1,0,1,null)],1,"VMAF",95)==null,"missing metrics excluded");
var smallFirst=new[]{Make(p1,0,1,95),Make(p1,8,5,98),Make(p2,0,2,95),Make(p2,8,2,97)};
Check(History.Recommend(smallFirst,2,"VMAF",95)?.Profile==p2,"lowest combined size across clips");
Check(History.Recommend(smallFirst.Where(x=>x.Clip.Start==0),1,"VMAF",95)?.Profile==p1,"lowest size for one interval");
Check(History.Recommend(smallFirst.Take(3),2,"VMAF",95)?.Profile==p1,"filtered incomplete setting excluded");
var ties=smallFirst.Select(x=>x with{Bytes=2}).ToArray();
Check(History.Recommend(ties.Reverse(),2,"VMAF",95)==History.Recommend(ties,2,"VMAF",95),"stable tie winner");
var additions=HistoryTools.NewCandidates(tool,grid,[]);
Check(additions.Length==3 && additions.All(c=>c.Min==24 && c.Max==30),"one candidate per preset with shared search range");
Check(HistoryTools.NewCandidates(tool,grid,additions).Length==0,"skip duplicate candidates");
try{HistoryTools.NewCandidates(tool,grid,Enumerable.Repeat(new Candidate(tool,p1,20,22),8));throw new Exception("candidate overflow");}
catch(ArgumentException){Check(true,"reject entire oversized addition");}
var solo=new Candidate(tool,p1,20,35);
Task<Entry> Simulate(Profile p,Clip c)=>Task.FromResult(Make(p,c.Start,1024,125-p.Crf-c.Start));
var found=await Matcher.Find(solo,[new Clip(0,1)],"VMAF",95,Simulate,ct);
Check(found is {Minimum:95,Settings.Crf:30,Seconds:1} && found.MiB>0,"single clip finds closest passing VMAF");
Check((await Matcher.Find(solo,[new Clip(0,1),new Clip(8,1)],"VMAF",95,Simulate,ct))?.Settings.Crf==22,"single candidate respects weakest clip");
Check(await Matcher.Find(solo with {Min=31},[new Clip(0,1)],"VMAF",95,Simulate,ct)==null,"unreachable VMAF target");
var rangeFloor=new Bounds(95,null);
var sizeCeiling=new Bounds(null,3);
Check(rangeFloor.Includes(95)&&sizeCeiling.Includes(3)&&!rangeFloor.Includes(null)&&!sizeCeiling.Includes(3.001),"inclusive bounds and missing values");
Check(HistoryTools.Rank("Seconds",2,2,3)==1 && HistoryTools.Rank("MiB",3,2,3)==0 &&
    HistoryTools.Rank("Scores.Vmaf",95,90,100)==.5 && HistoryTools.Rank("Scores.Ssim",1,1,1)==null,"color direction and neutral ties");
var csv=HistoryTools.Csv([samples[0] with{Source="İş, \"test\"\r\n01"}],Enumerable.Repeat("col",22));
Check(csv.Contains("\"İş, \"\"test\"\"\r\n01\""),"CSV Unicode quotes commas and embedded newline");
Check(Insights.Smallest([Make(p1,0,0,95)],"VMAF",90)==null,"zero size guard");
Check(Sampling.Fallback(6).Starts.Single()==0 && Sampling.Fallback(6).Length==6,"short sources");

var temp=Directory.CreateTempSubdirectory("release4-");
try {
    var defs=Advanced.Read(await Run(tool.FFmpeg,["-hide_banner","-h","encoder=libx264"],ct));
    Check(Advanced.Parse("tune=film; g=20; pix_fmt=yuv420p10le",defs).Length==6,"encoder-specific options");
    foreach(var bad in new[]{"g=0","i=other.mkv","threads=300","tune=film -y","x264-params=stats=bad"}){
        try { Advanced.Parse(bad,defs);throw new Exception("bad option"); }catch(ArgumentException){Check(true,"blocked "+bad);}
    }
    var path=Path.Combine(temp.FullName,"in.mkv");
    await Run(tool.FFmpeg,["-v","error","-f","lavfi","-i","testsrc2=size=320x180:rate=25:duration=3","-c:v","libx264",path],ct);
    var source=await HdrTags.Probe(tool,path,ct);
    var prof=new Profile("libx264","fast",24,"tune=film; g=20");
    var job=QueueItem.Create(path,Path.Combine(temp.FullName,"queued.mkv"),tool.FFmpeg,prof,[]);
    var state=new WorkspaceState([new("Quality",prof,"slow,fast","23,25")],[job]);
    var settings=Path.Combine(temp.FullName,"state.json");
    state.Save(settings);var restored=WorkspaceState.Read(settings);
    Check(restored.Profiles.Single().Settings==prof && restored.Queue.Single()==job,"persisted queue and profile");
    job.Check();
    try{QueueItem.Create(path,job.Target,tool.FFmpeg,prof,[job]);throw new Exception("duplicate");}catch(IOException){Check(true,"duplicate blocked");}
    await Encode(tool,source,job.Settings,null,job.Target,ct);
    try{job.Check();throw new Exception("existing");}catch(IOException){Check(true,"queued output overwrite blocked");}
    var clip=new Clip(1,1);
    var sample=Path.Combine(temp.FullName,"sample.mkv");
    await Encode(tool,source,prof,clip,sample,ct);
    var entry=new Entry("A",DateTime.Now,path,tool.FFmpeg,clip,prof,sample,10000,1,null,1);
    foreach(var metric in tool.Vmaf?new[]{"SSIM","PSNR","VMAF"}:new[]{"SSIM","PSNR"}){
        var analysisProgress=new QualityProgress(clip.Length);
        var points=await Analysis.Curve(tool,entry,metric,ct,progress:analysisProgress);
        Check(analysisProgress.TotalFrames==25 && analysisProgress.Latest is {Frame:25,Fraction:1,Speed:>0},metric+" timeline measurement progress");
        if(metric=="VMAF"){var measured=await Score(tool,source,clip,sample,ct);var tail=Insights.LowerTail(points.Select(p=>p.Score));Check(measured.P1==tail.P1&&measured.P5==tail.P5,"same-pass tails match independent timeline");}
        Check(points.Length==25 && points[0].Time==1 && Math.Abs(points[^1].Time-1.96)<.001 && points.All(x=>x.Score>0),metric+" real frame timeline");
    }
    if(tool.Vmaf){
        var vmafCandidate=new Candidate(tool,new("libx264","ultrafast",18),1,35);
        var bestVmaf=await Matcher.Find(vmafCandidate,[clip],"VMAF",95,async(p,c)=>{
            var output=Path.Combine(temp.FullName,"vmaf-"+Plan.Filename(path,p,c));
            await Encode(tool,source,p,c,output,ct);
            return entry with {FileName=output,Profile=p,Bytes=new FileInfo(output).Length,Scores=await Score(tool,source,c,output,ct)};
        },ct);
        Check(bestVmaf is {Minimum:>=95,MiB:>0},"single candidate real VMAF 95 search");
    }
    foreach(var codec in new[]{"libx264","libx265"}){
        var candidate=new Candidate(tool,new(codec,"ultrafast",24),23,26);
        var match=await Matcher.Find(candidate,[clip],"SSIM",.80,async(p,c)=>{
            var output=Path.Combine(temp.FullName,Plan.Filename(path,p,c));
            await Encode(tool,source,p,c,output,ct);
            var score=await Score(tool,source,c,output,ct);
            return entry with {FileName=output,Profile=p,Bytes=new FileInfo(output).Length,Scores=score};
        },ct);
        Check(match is {Minimum:>=.80,MiB:>0},codec+" real target search");
    }
    foreach(string trc in new[]{"smpte2084","arib-std-b67"}){
        string input=Path.Combine(temp.FullName,trc+".mkv");
        string native="pools=none:log-level=error:colorprim=bt2020:transfer="+trc+":colormatrix=bt2020nc:range=limited";
        if(trc=="smpte2084")native+=":master-display=G(13250,34500)B(7500,3000)R(34000,16000)WP(15635,16450)L(10000000,1):max-cll=1000,400";
        await Run(tool.FFmpeg,["-v","error","-f","lavfi","-i","testsrc2=size=320x180:duration=1","-c:v","libx265","-pix_fmt","yuv420p10le","-preset","ultrafast","-x265-params",native,input],ct);
        var hdr=await HdrTags.Probe(tool,input,ct);
        Check(hdr.HdrReady && (trc!="smpte2084" || hdr.Tags is {Master:not null,Light:"1000,400"}),"HDR source "+trc);
        try { HdrTags.Verify(hdr,hdr with{Tags=hdr.Tags! with {Primaries="bt709"}});throw new Exception("mismatch"); }
        catch(InvalidDataException){Check(true,"metadata mismatch rejected");}
        await Encode(tool,hdr,new("libx265","ultrafast",25),null,input+".out.mkv",ct);
        await Encode(tool,hdr,new("libx265","ultrafast",25,VideoMode:"Copy"),null,input+".copy.mkv",ct);
        await Encode(tool,hdr,new("libx265","ultrafast",25,VideoMode:"SDR"),null,input+".sdr.mkv",ct);
        string reference=input+".reference.mkv";
        await HdrTags.Reference(tool,hdr,new(0,1),reference,ct);
        async Task<string> RawHash(string path)=>await Run(tool.FFmpeg,["-v","error","-i",path,"-map","0:v:0","-f","hash","-"],ct);
        Check(await RawHash(input)==await RawHash(reference),"lossless FFV1 HDR reference "+trc);
        if(trc=="smpte2084" && args.Contains("--hdr-model")){
            string result=await Run(tool.FFmpeg,["-hide_banner","-i",input+".out.mkv","-i",input,
                "-filter_complex","[0:v][1:v]libvmaf=model=version=hdr_vmaf_v1.1.8_3d0h","-f","null","-"],ct);
            Check(result.Contains("VMAF score:"),"native PQ HDR VMAF model "+result.Split("VMAF score:").Last().Trim().Split('\n')[0]);
        }
        var hdrScore=await Score(tool,hdr,new(0,1),input+".out.mkv",ct);
        Check((!tool.Vmaf||hdrScore.Vmaf>0)&&hdrScore.Ssim>0 && hdrScore.Psnr>0,"HDR metrics "+trc);
        Check(File.Exists(input+".out.mkv"),"verified HDR encode "+trc);
    }
}finally{temp.Delete(true);}

var benchDir=Directory.CreateTempSubdirectory("EncodeLab-test-bench-");
try{
    Check(BenchmarkPlan.SpeedLabel(2)=="2.00×"&&BenchmarkPlan.SpeedLabel(.5)=="0.50×","real-time speed formatting");
    Check(new BenchMeasurement(5,250,10,512).Speed==2,"ten video seconds in five seconds");
    Check(BenchmarkPlan.Median([3,9,4])==4 && BenchmarkPlan.Median([4,1,2,3])==2.5,"odd/even median");
    var basicRuns=new[]{
        BenchRow.Timed(1,false,new BenchMeasurement(18.471,360,12,10506731)),
        BenchRow.Timed(2,false,new BenchMeasurement(18.404,360,12,10506731))};
    var basicMedian=BenchRow.Medians(basicRuns);
    Check(basicMedian.Length==1 && !basicMedian[0].Detailed && Math.Abs(basicMedian[0].Seconds-18.4375)<1e-8 &&
        basicMedian[0].SpeedText=="0.65×" && BenchRow.ElapsedChange(basicMedian)==null,"benchmark with two timed Basic runs");
    var comparisons=new[]{BenchRow.Timed(0,false,new BenchMeasurement(40,360,12,0)),
        BenchRow.Timed(1,false,new BenchMeasurement(2,360,12,1048576)),
        BenchRow.Timed(2,true,new BenchMeasurement(9,360,12,2097152)),
        BenchRow.Timed(3,true,new BenchMeasurement(9,360,12,3145728)),
        BenchRow.Timed(4,false,new BenchMeasurement(10,360,12,5242880))};
    var summaries=BenchRow.Medians(comparisons.Reverse());
    Check(summaries.Length==2 && summaries[0] is {Detailed:false,Seconds:6,MiB:3} &&
        summaries[1] is {Detailed:true,Seconds:9,MiB:2.5},"exclude warm-up and group display medians");
    Check(Math.Abs(summaries[0].Speed-3.6)<1e-8 && summaries[0].Fps==108 &&
        BenchRow.ElapsedChange(summaries)==50,"independent median FPS, factor and elapsed delta");
    Check(BenchRow.Medians([]).Length==0 && BenchRow.ElapsedChange([])==null,"no aggregate on empty benchmark");
    Check(comparisons.OrderBy(x=>x.Seconds).First().Number==1 && comparisons.OrderBy(x=>x.Number).Last().Seconds==10,
        "numeric time order");
    var originalCulture=System.Globalization.CultureInfo.CurrentCulture;
    try{
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        var columns=basicRuns[0].TabSeparated("Basic","Median").Split('\t');
        Check(columns.SequenceEqual(new[]{"1","Basic","18,471","19,49","0.65×","10,02"}) &&
            summaries[1].TabSeparated("Details","Median").StartsWith("Median\tDetails\t"),"six-column report with Turkish decimals");
    }finally{System.Globalization.CultureInfo.CurrentCulture=originalCulture;}
    foreach(var codec in new[]{"libx264","libx265","libsvtav1","ffv1"}.Where(tool.Encoders.Contains)){
        var spec=Spec.For(codec)!;
        var setting=new Profile(codec,codec=="libsvtav1"?"8":spec.Speed,spec.Default);
        var plan=new BenchmarkPlan(setting,1,2,true,"640x360",25);
        Check(plan.Schedule(false).SequenceEqual(new[]{false,false,true,true,false})&&plan.Count==5,"balanced benchmark "+codec);
        Check((plan with{CompareDetails=false}).Schedule(true).SequenceEqual(new[]{true,true,true}),"speed only "+codec);
        var caseDir=Directory.CreateDirectory(Path.Combine(benchDir.FullName,codec));
        var input=await plan.Prepare(tool,caseDir.FullName,ct);
        var output=Path.Combine(caseDir.FullName,"encoded.mkv");
        var feed=new Telemetry(input,null);
        await Encode(tool,input,setting,null,output,ct,telemetry:feed);
        Check(feed.Latest?.Frame==25,"custom benchmark frames "+codec);
        var srcPlan=plan with {Video=input,CompareDetails=false};
        var original=await srcPlan.Prepare(tool,caseDir.FullName,ct);
        await Encode(tool,original,setting,srcPlan.Segment,Path.Combine(caseDir.FullName,"sample.mkv"),ct);
        Check(original.Path==input.Path&&srcPlan.Segment==new Clip(0,1),"source clip "+codec);
        try{(srcPlan with{Start=1}).Validate(spec);throw new Exception("duration");}catch(ArgumentException){Check(true,"past end rejected");}
    }
}finally{benchDir.Delete(true);}

var known=Insights.LowerTail(Enumerable.Range(0,101).Reverse().Select(x=>(double)x));
Check(known==(1d,5d),"inclusive P1 and P5 exact rank");
var pairTail=Insights.LowerTail([0d,100d]);
Check(pairTail==(1d,5d),"interpolation on two frames");
Check(Insights.LowerTail([99d])==(99d,99d)&&Insights.LowerTail([50,50,50,50])==(50d,50d),"one frame and ties");
Check(Insights.LowerTail([])==(null,null),"unavailable scores");
var testrows=new[]{70d,87,94,95,95.25}.Select((v,i)=>Make(new("libx264","fast",30-i),120,(i+1)*1000,v)).ToArray();
Check(Insights.Knee(testrows,"VMAF")?.Profile.Crf==28,"nonlinear frontier");
Check(Insights.Knee(testrows.Take(3),"VMAF")==null,"no knee for sparse series");
Check(Insights.Knee(testrows.Select((x,i)=>x with {Scores=new(70+i,.8,34)}),"VMAF")==null,"no knee on a line");
Check(Insights.Smallest(testrows,"VMAF",95)==testrows[3]&&Insights.Smallest(testrows,"VMAF",99)==null,"smallest qualifying point");
var tr=testrows[0] with{Source=@"C:\kayıtlar\Öğrenci.mkv",Build=@"C:\Tools\ffmpeg.exe",Scores=new(94.1,.94,40,81.5,89.5)};
Check(!Insights.SameFootage(tr,testrows[0]) && !Insights.SameFootage(tr,tr with{Clip=new(1,1)}) && Insights.SameFootage(tr,tr with{Bytes=999}),"same footage check");
var serialized=Insights.Text([tr,testrows[2]],Enumerable.Repeat("col",22));
Check(serialized.Split("\r\n")[1].StartsWith(tr.Source) && serialized.Contains("81.50\t89.50")&&serialized.Contains(tr.Build),"preserved TSV order, Unicode, tails, and paths");
Check(tr.Metric("VMAF P5")==89.5 && tr.Metric("VMAF P1")==81.5,"tail metrics for recommendations");
var targetFile=Path.GetTempFileName();
try{
    History.Append(targetFile,tr);
    Check(History.Read(targetFile).Single().Scores==tr.Scores,"percentile history round-trip");
    var old=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(targetFile))!;
    old["Scores"]!.AsObject().Remove("P1");old["Scores"]!.AsObject().Remove("P5");
    File.WriteAllText(targetFile,old.ToJsonString());
    Check(History.Read(targetFile).Single().Scores is {Vmaf:94.1,P1:null,P5:null},"legacy history missing both keys");
}finally{File.Delete(targetFile);}
var sourceInfo=Parse("test", """{"streams":[{"codec_type":"video","codec_name":"h264","pix_fmt":"yuv420p10le","height":1080,"width":1440,"sample_aspect_ratio":"4:3","display_aspect_ratio":"16:9","field_order":"tt","bit_rate":"1500000"},{"codec_type":"audio","codec_name":"aac","channels":2}],"format":{"size":"25000000","duration":"25"}}""");
Check(sourceInfo.Info is {FileBytes:25000000,VideoBps:1500000,Depth:10,Dar:"16:9",Sar:"4:3",Scan:"tt",AudioCodec:"aac",Channels:2},"cached source metadata");
