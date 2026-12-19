using System.IO;
using System.Text;
using System.Windows;
using System.Text.Json;
using System.Globalization;
using Microsoft.Win32;

namespace EncodeLab.Desktop;
public partial class MainWindow
{
    void ExportGraph(object sender,RoutedEventArgs e){
        var lines=traces.Where(t=>!hidden.Contains(t)).ToArray();
        if(lines.Length==0){Status.Text=T("NoPoints");return;}
        var dialog=new SaveFileDialog{FileName="EncodeLab-"+plotted,Filter="CSV|*.csv|JSON|*.json",AddExtension=true};
        if(dialog.ShowDialog(this)!=true)return;
        try{
            var data=lines.SelectMany(t=>t.Values.Select((v,i)=>(v,i,r:t.Samples[BySize?i:0])))
                .Where(x=>!hiddenPoints.Contains(x.r)).Select(x=>new {
                    x.r.RunId,x.r.SampleName,x.r.Profile.Encoder,x.r.Profile.Preset,x.r.Setting,x.r.Profile.Extra,
                    Metric=x.r.HdrMetrics?(plotted.StartsWith("VMAF")?"Tone-mapped ":"HDR ")+plotted:plotted,Frame=BySize?(int?)null:x.i+1,Axis=BySize?(ByRate?"kbps":"MiB"):"seconds",X=x.v.Time,Score=x.v.Score});
            if(dialog.FilterIndex==2){
                using var output=File.Create(dialog.FileName);
                JsonSerializer.Serialize(output,data,new JsonSerializerOptions{NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals});
            }else{
                using var writer=new StreamWriter(dialog.FileName,false,Encoding.UTF8);
                writer.WriteLine("RunId,SampleName,Encoder,Preset,Setting,Extra,Metric,Frame,Axis,X,Score");
                static string Cell(string s)=>"\""+("=+-@".Contains(s.FirstOrDefault())?"'":"")+s.Replace("\"","\"\"")+"\"";
                foreach(var p in data)writer.WriteLine(string.Join(",",Cell(p.RunId),Cell(p.SampleName),Cell(p.Encoder),Cell(p.Preset),Cell(p.Setting),Cell(p.Extra),Cell(p.Metric),p.Frame,p.Axis,p.X.ToString("R",CultureInfo.InvariantCulture),p.Score.ToString("R",CultureInfo.InvariantCulture)));
            }
        }catch(Exception ex){Status.Text=ex.Message;}
    }
}
