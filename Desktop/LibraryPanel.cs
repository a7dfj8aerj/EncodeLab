using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using EncodeLab.Core;
using Microsoft.Win32;
namespace EncodeLab.Desktop;

public partial class MainWindow
{
    HashSet<(string,Clip)>? selectedClips;
    void ChooseClips(Button button){
        var menu=new ContextMenu{PlacementTarget=button};
        void Option(string title,Action action){
            var item=new MenuItem{Header=title};item.Click+=(_,_)=>{action();RefreshHistoryView();};menu.Items.Add(item);
        }
        Option(T("ClipAll"),()=>selectedClips=null);
        Option(T("ClearClips"),()=>selectedClips=new());
        Option(T("ResetFilter"),()=>selectedClips=null);
        var all=rows.Select(r=>(r.Source,r.Clip)).Distinct().OrderBy(x=>x.Source).ThenBy(x=>x.Clip.Start).ToHashSet();
        foreach(var key in all){
            var item=new MenuItem{Header=$"{Path.GetFileName(key.Source)} · {key.Clip.Start}s + {key.Clip.Length}s",ToolTip=key.Source,IsCheckable=true,IsChecked=selectedClips?.Contains(key)??true,StaysOpenOnClick=true};
            item.Click+=(_,_)=>{
                selectedClips??=new(all);
                if(item.IsChecked)selectedClips.Add(key);else selectedClips.Remove(key);
                if(selectedClips.SetEquals(all))selectedClips=null;
                RefreshHistoryView();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
    static string MapFile=>Path.Combine(Local,"paths.json");
    Dictionary<string,string> mappings=new();
    string ResolvePath(string path){
        foreach(var pair in mappings.OrderByDescending(x=>x.Key.Length))
            if(path.StartsWith(pair.Key,StringComparison.OrdinalIgnoreCase))return Path.Combine(pair.Value,path[pair.Key.Length..]);
        return path;
    }
    Entry Resolve(Entry row)=>row with{Source=ResolvePath(row.Source),FileName=ResolvePath(row.FileName)};
    void ReloadRows(){
        rows.Clear();
        foreach(var row in History.Read(Store).Reverse())rows.Add(Resolve(row));
        selectedClips=null;choices.Clear();RefreshHistoryView();
    }
    void Relink(object sender,RoutedEventArgs e){
        if(current!=null)return;
        try{
            var row=Results.SelectedItem as Entry;
            if(row==null){Status.Text=T("NoPath");return;}
            var menu=new ContextMenu{PlacementTarget=(Button)sender};
            foreach(var path in new[]{row.FileName,row.Source}){
                for(var d=Directory.GetParent(path);d?.Parent!=null;d=d.Parent){
                    var old=d.FullName+"\\";
                    var choice=new MenuItem{Header=old};
                    choice.Click+=(_,_)=>GuardMap(old);
                    menu.Items.Add(choice);
                }
            }
            menu.IsOpen=true;
        }catch(Exception ex){Status.Text=ex.Message;}
    }
    void GuardMap(string old){
        try{
            var dialog=new OpenFolderDialog{Title=T("MapFolder")+" "+old};
            if(dialog.ShowDialog(this)!=true)return;
            var original=mappings.FirstOrDefault(x=>x.Value.TrimEnd('\\')+"\\"==old).Key??old;
            mappings[original]=dialog.FolderName;
            Directory.CreateDirectory(Local);File.WriteAllText(MapFile,JsonSerializer.Serialize(mappings));
            ReloadRows();
        }catch(Exception ex){Status.Text=ex.Message;}
    }
    async void ImportRows(object sender,RoutedEventArgs e){
        if(current!=null)return;
        var dialog=new OpenFileDialog{Filter="EncodeLab|*.jsonl;*.csv;*.txt"};
        if(dialog.ShowDialog(this)!=true)return;
        await Work("ImportList",async token=>{
            var (items,invalid)=await Task.Run(()=>ImportList.Read(dialog.FileName),token);
            static string Key(Entry r)=>string.Join("|",r.Source,r.FileName,r.Stamp,r.Interval,r.Profile.Encoder,r.Profile.Preset,r.Setting);
            var keys=rows.Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int added=0;
            foreach(var item in items){
                token.ThrowIfCancellationRequested();
                var r=Resolve(item);
                if(!keys.Add(Key(r)))continue;
                History.Append(Store,item);rows.Insert(0,r);added++;
            }
            RefreshHistoryView();
            MessageBox.Show(this,$"{T("ImportSummary")}   {added} / {items.Count-added} / {invalid}");
        });
    }
    async Task<bool> CheckLocation(string path){
        var check=Task.Run(()=>File.Exists(path));
        if(await Task.WhenAny(check,Task.Delay(2500))!=check||!await check)
            {
                Status.Text=T("NoPath")+" "+path+" · "+T("Relink");
                if(MessageBox.Show(this,Status.Text+"\n"+T("Again")+"?",Title,MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                    return await Task.Run(()=>File.Exists(path));
                return false;
            }
        return true;
    }
}
