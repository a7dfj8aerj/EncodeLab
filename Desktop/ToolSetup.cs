using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using EncodeLab.Core;
using Microsoft.Win32;

namespace EncodeLab.Desktop;
public partial class MainWindow
{
    const string FF="ffmpeg.exe",VC="video-compare.exe",MI="MediaInfo.exe";
    static bool NetworkTool(string file)=>new Uri(file).IsUnc||new DriveInfo(Path.GetPathRoot(file)!).DriveType==DriveType.Network;
    bool ConfirmTool(string path)=>MessageBox.Show(this,T("UseTool")+"\n"+path,Title,MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    static bool ValidPair(string? exe)=>File.Exists(exe)&&File.Exists(Path.Combine(Path.GetDirectoryName(exe)!,"ffprobe.exe"));
    async Task FindTools(string? folder,bool includeFF){
        var saved=prefs;
        var found=await Task.Run(()=>{
            var folders=new[]{folder,Root,Path.Combine(Root,"Tools")}.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);
            string? Find(string name)=>folders.Select(f=>Path.Combine(f,name)).FirstOrDefault(p=>name==FF?ValidPair(p):File.Exists(p));
            return (ff:includeFF?(ValidPair(saved.Tool)?saved.Tool:Find(FF)):null,
                mi:File.Exists(saved.MediaInfoPath)?null:Find(MI),vc:File.Exists(saved.ComparePath)?null:Find(VC));
        });
        if(includeFF&&found.ff!=null){
            if(found.ff==prefs.Tool||ConfirmTool(found.ff))await LoadTools(found.ff);
            return;
        }
        foreach(var path in new[]{found.mi,found.vc}.OfType<string>()){
            try{
                if(NetworkTool(path)&&!ConfirmTool(path))continue;
                Register(path);
            }catch(Exception ex){Log(ex.Message);}
        }
        if(includeFF)Status.Text=T("MissingTools")+" "+saved.Tool;
    }
    void Register(string path){
        MediaInspector.IsConsole(path);
        prefs=Path.GetFileName(path).Equals(MI,StringComparison.OrdinalIgnoreCase)?prefs with{MediaInfoPath=path}:prefs with{ComparePath=path};
        Save();Status.Text=path;
    }
    async Task DroppedTool(string path){
        var name=Path.GetFileName(path).ToLowerInvariant();
        if(name!="ffmpeg.exe"&&name!="mediainfo.exe"&&name!="video-compare.exe"){Status.Text=T("NoVideoExe");return;}
        try{
            if(!ConfirmTool(path))return;
            if(name==FF)await LoadTools(path);
            else Register(path);
        }catch(Exception ex){Status.Text=T("ToolBad")+" "+ex.Message;}
    }
    void ToolMenuClick(object sender,RoutedEventArgs e){
        var menu=new ContextMenu{PlacementTarget=(Button)sender};
        foreach(var name in new[]{FF,MI,VC}){
            var item=new MenuItem{Header=name==FF?T("AllTools"):name==MI?"MediaInfo CLI":"Video Compare"};
            item.Click+=async (_,_)=>await DownloadTool(name);
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
    static readonly HttpClient Downloads=new(){Timeout=TimeSpan.FromMinutes(4),DefaultRequestHeaders={{"User-Agent","EncodeLab/0.8"}}};
    record Package(string Url,long Size,string? Digest);
    static async Task<Package> ReleaseAsset(string name,CancellationToken token){
        if(name==MI)return new("https://mediaarea.net/download/binary/mediainfo/26.10/MediaInfo_CLI_26.10_Windows_x64.zip",4186111,"4cc94bd272903914c04f4f9a9f53a6c94b5ea6c6454cf738d29fa182c41e8a29");
        var repo=name==FF?"GyanD/codexffmpeg":"pixop/video-compare";
        using var doc=JsonDocument.Parse(await Downloads.GetStringAsync($"https://api.github.com/repos/{repo}/releases/latest",token));
        foreach(var asset in doc.RootElement.GetProperty("assets").EnumerateArray()){
            var file=asset.GetProperty("name").GetString()!;
            if(name==FF?!file.EndsWith("-full_build.zip"):!(file.Contains("win")&&file.EndsWith("x86_64.zip")))continue;
            var url=asset.GetProperty("browser_download_url").GetString()!;
            if(!url.StartsWith($"https://github.com/{repo}/releases/download/",StringComparison.Ordinal))continue;
            var digest=asset.TryGetProperty("digest",out var d)?d.GetString():null;
            return new(url,asset.GetProperty("size").GetInt64(),digest?.StartsWith("sha256:")==true?digest[7..]:null);
        }
        throw new InvalidDataException("NoPackage");
    }
    async Task DownloadTool(string name){
        string? result=null;
        await Work("Download",async token=>{
            var asset=await ReleaseAsset(name,token);
            var prompt=$"{T("InstallAsk")}\n{asset.Url}\n{asset.Size/1048576d:F2} MiB\n{asset.Digest??T("Unverified")}";
            if(MessageBox.Show(this,prompt,Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var pick=new OpenFolderDialog{Title=T("InstallSelect"),InitialDirectory=Root};
            if(pick.ShowDialog(this)!=true)return;
            var dir=Directory.CreateTempSubdirectory("EncodeLab-");
            var target=Path.Combine(pick.FolderName,Path.GetFileNameWithoutExtension(new Uri(asset.Url).AbsolutePath.Split('/').Last())+"-"+Guid.NewGuid().ToString("N"));
            try{
                var zip=Path.Combine(dir.FullName,"tool.zip");
                using var response=await Downloads.GetAsync(asset.Url,HttpCompletionOption.ResponseHeadersRead,token);
                response.EnsureSuccessStatusCode();
                await using var data=await response.Content.ReadAsStreamAsync(token);
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                Bar.IsIndeterminate=false;Bar.Value=0;
                await using(var output=File.Create(zip)){
                    var clock=System.Diagnostics.Stopwatch.StartNew();long previous=0;double average=0;int ticks=0;
                    var buffer=new byte[131072];long size=0;int read;
                    while((read=await data.ReadAsync(buffer,token))>0){
                        size+=read;
                        if(size>asset.Size)throw new IOException("HashError");
                        hash.AppendData(buffer,0,read);await output.WriteAsync(buffer.AsMemory(0,read),token);
                        if(clock.ElapsedMilliseconds>=300||size==asset.Size){
                            Bar.Value=(double)size/asset.Size;
                            Status.Text=string.Format(T("Transfer"),Bar.Value,size/1048576d,asset.Size/1048576d,(size-previous)/1048576d/Math.Max(.001,clock.Elapsed.TotalSeconds));
                            double speed=(size-previous)/Math.Max(.001,clock.Elapsed.TotalSeconds);
                            average=ticks++==0?speed:.75*average+.25*speed;
                            Status.Text+="   ·   "+T("Remaining")+" "+(ticks<3||average<=0?"—":Clock(Math.Ceiling((asset.Size-size)/average)));
                            previous=size;clock.Restart();
                        }
                    }
                    if(size!=asset.Size||asset.Digest!=null&&!Convert.ToHexString(hash.GetHashAndReset()).Equals(asset.Digest,StringComparison.OrdinalIgnoreCase))throw new IOException("HashError");
                }
                Bar.IsIndeterminate=true;
                Status.Text=T("Unpack");
                result=await Task.Run(()=>ExtractTool(zip,target,name,token),token);
            }finally{dir.Delete(true);}
        });
        if(result!=null)await DroppedTool(result);
    }
    static string ExtractTool(string zip,string target,string name,CancellationToken token){
        using var archive=ZipFile.OpenRead(zip);
        if(archive.Entries.Count>5000||archive.Entries.Sum(e=>e.Length)>2L*1024*1024*1024)throw new InvalidDataException("ToolBad");
        var staging=Directory.CreateDirectory(target+".partial");
        try{
            archive.ExtractToDirectory(staging.FullName);
            var exe=Directory.EnumerateFiles(staging.FullName,name,SearchOption.AllDirectories).FirstOrDefault();
            if(exe==null||name==FF&&!ValidPair(exe))throw new InvalidDataException("ToolBad");
            token.ThrowIfCancellationRequested();
            var relative=Path.GetRelativePath(staging.FullName,exe);
            Directory.Move(staging.FullName,target);
            return Path.Combine(target,relative);
        }finally{if(Directory.Exists(staging.FullName))staging.Delete(true);}
    }
}
