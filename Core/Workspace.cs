using System.Text.Json;
namespace EncodeLab.Core;

public record Preset(string Name,Profile Settings,string BatchSpeeds,string BatchQualities)
{
    public override string ToString()=>Name;
}
public record QueueItem(string SourcePath,string Target,string Build,Profile Settings,long Length,long Modified,string State="Pending",AudioPlan? Audio=null)
{
    public string Description=>Settings.VideoMode=="Copy"?"Copy video":$"{Settings.VideoMode} · {Settings.Encoder} · {Settings.Preset} · {Spec.For(Settings.Encoder)?.Mode} {(Spec.For(Settings.Encoder)?.Mode==""?"":Settings.Crf.ToString())} {Settings.Extra}";
    public static QueueItem Create(string source,string target,string exe,Profile profile,IEnumerable<QueueItem> queue)
    {
        var file=new FileInfo(source);
        if(!Path.IsPathFullyQualified(target)||!Directory.Exists(Path.GetDirectoryName(target))||!target.EndsWith(".mkv",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("InvalidOutput");
        target=Path.GetFullPath(target);
        if(File.Exists(target)||queue.Any(q=>string.Equals(q.Target,target,StringComparison.OrdinalIgnoreCase)))throw new IOException("Exists");
        return new(file.FullName,target,exe,profile,file.Length,file.LastWriteTimeUtc.Ticks);
    }
    public void Check()
    {
        var info=new FileInfo(SourcePath);
        if(!info.Exists||info.Length!=Length||info.LastWriteTimeUtc.Ticks!=Modified)throw new IOException("SourceChanged");
        if(File.Exists(Target))throw new IOException("Exists");
    }
}
public record WorkspaceState(List<Preset> Profiles,List<QueueItem> Queue)
{
    public static WorkspaceState Read(string path)
    {
        if(!File.Exists(path))return new([],[]);
        var obj=JsonSerializer.Deserialize<WorkspaceState>(File.ReadAllText(path));
        if(obj?.Profiles==null||obj.Queue==null||obj.Profiles.Any(x=>x?.Settings==null)||obj.Queue.Any(x=>x?.Settings==null))
            throw new InvalidDataException("WorkspaceError");
        return obj;
    }
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp=path+"."+Guid.NewGuid()+".tmp";
        try { File.WriteAllText(temp,JsonSerializer.Serialize(this));File.Move(temp,path,true); }
        finally {File.Delete(temp);}
    }
}
