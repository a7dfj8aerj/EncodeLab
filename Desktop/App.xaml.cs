using System.IO;
using System.Windows;
namespace EncodeLab.Desktop;
public partial class App : Application
{
    public App()
    {
        AppDomain.CurrentDomain.UnhandledException+=(_,args)=>{
            try {
                var dir=Path.Combine(AppContext.BaseDirectory,"Settings");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir,"error.log"),$"{DateTime.UtcNow:O} {args.ExceptionObject}{Environment.NewLine}");
            } catch { /* The exception is already propagating. */ }
        };
    }
}
