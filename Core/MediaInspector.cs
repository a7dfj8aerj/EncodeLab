using System.Reflection.PortableExecutable;

namespace EncodeLab.Core;

public static class MediaInspector
{
    // The GUI and command-line distributions both use the name MediaInfo.exe.
    public static bool IsConsole(string executable)
    {
        using var stream=File.OpenRead(executable);
        using var image=new PEReader(stream);
        return image.PEHeaders.PEHeader?.Subsystem switch
        {
            Subsystem.WindowsCui=>true,
            Subsystem.WindowsGui=>false,
            _=>throw new BadImageFormatException(Path.GetFileName(executable))
        };
    }

    public static async Task<string> Report(string executable,string source,CancellationToken token)
    {
        string output=await Engine.Run(executable,[source],token,
            folder:Path.GetDirectoryName(Path.GetFullPath(executable))).ConfigureAwait(false);
        return output.Trim().TrimStart('\uFEFF').Trim();
    }
}
