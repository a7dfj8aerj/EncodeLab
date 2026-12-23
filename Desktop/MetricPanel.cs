using EncodeLab.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace EncodeLab.Desktop;

public partial class MainWindow
{
    static string[] SsimFields=>["Scores.Ssim2","Scores.Ssim2P5","Scores.Ssim2P1"];
    MetricOptions Scoring=>prefs.Metrics??new();
    string[] DefaultHidden()=>Scoring.Ssim2?["Build","BuildVersion","EncodeCommand"]:["Build","BuildVersion","EncodeCommand",..SsimFields];

    string MetricSummary(Tools pair,bool hdr){
        var active=Scoring.Supported(pair,hdr).Names();
        return active.Length==0?T("NoScores"):string.Join(" · ",active);
    }

    void ChooseMetrics(object sender,RoutedEventArgs e){
        var menu=new ContextMenu{PlacementTarget=MetricSetup,Placement=PlacementMode.Bottom};
        foreach(var name in MetricNames.Take(4)){
            var item=new MenuItem{Header=name,IsCheckable=true,IsChecked=Scoring.Names().Contains(name),StaysOpenOnClick=true};
            if(name==MetricOptions.Name){
                item.IsEnabled=MetricOptions.Available;
                item.ToolTip=T(item.IsEnabled?"Ssim2Sdr":"NeedSsim2");
                ToolTipService.SetShowOnDisabled(item,true);
            }
            item.Click+=(_,_)=>{
                var next=name switch{
                    "VMAF"=>Scoring with{Vmaf=item.IsChecked},
                    "PSNR"=>Scoring with{Psnr=item.IsChecked},
                    "SSIM"=>Scoring with{Ssim=item.IsChecked},
                    _=>Scoring with{Ssim2=item.IsChecked}};
                SetScoring(next);
            };
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }

    void SetScoring(MetricOptions next){
        bool reveal=next.Ssim2&&!Scoring.Ssim2;
        prefs=prefs with{Metrics=next};
        if(reveal){
            foreach(var column in Results.Columns.Where(c=>SsimFields.Contains(c.SortMemberPath)))
                column.Visibility=Visibility.Visible;
            PersistColumns(Results);
        }
        if(tools!=null){
            var active=next.Supported(tools,source?.Hdr==true).Names();
            if(active.Length>0&&!active.Contains(ScoreName)){
                Metric.SelectedItem=PlotMetric.SelectedItem=MatchMetric.SelectedItem=active[0];
            }
        }
        Describe();
        if(ready)Save();
    }
}
