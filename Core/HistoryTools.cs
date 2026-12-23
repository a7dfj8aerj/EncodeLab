namespace EncodeLab.Core;

public record Bounds(double? Low, double? High)
{
    public bool Includes(double? value) => value is double number && !double.IsNaN(number)
        && (Low == null || number >= Low) && (High == null || number <= High);
}

public static class HistoryTools
{
    public static int Precision(string field) => field switch {
        "Scores.Ssim" => 5, "MiB" => 3, "Jobs" or "Profile.Crf" => 0, _ => 2
    };

    public static double? Value(Entry row, string field)
    {
        double? raw = field switch {
            "Scores.Vmaf" => row.Scores?.Vmaf, "Scores.P1" => row.Scores?.P1,
            "Scores.P5" => row.Scores?.P5, "Scores.Ssim" => row.Scores?.Ssim,
            "Scores.Ssim2" => row.Scores?.Ssim2, "Scores.Ssim2P1" => row.Scores?.Ssim2P1,
            "Scores.Ssim2P5" => row.Scores?.Ssim2P5, "Scores.Psnr" => row.Scores?.Psnr, "MiB" => row.MiB, "Seconds" => row.Seconds,
            "Jobs" => row.Jobs, "Profile.Crf" when row.Setting != "—" => row.Profile.Crf,
            _ => null
        };
        return raw.HasValue ? Math.Round(raw.Value, Precision(field)) : null;
    }

    public static double? Rank(string field, double value, double low, double high)
    {
        if (low >= high || !double.IsFinite(value)) return null;
        double position = Math.Clamp((value-low)/(high-low),0,1);
        return field is "MiB" or "Seconds" ? 1-position : position;
    }

    public static string Csv(IEnumerable<Entry> rows, IEnumerable<string> headers)
    {
        static string Line(IEnumerable<string> fields) => string.Join(",",
            fields.Select(value => "\"" + value.Replace("\"","\"\"") + "\"")) + "\r\n";
        var output = new System.Text.StringBuilder(Line(headers));
        foreach(var row in rows) output.Append(Line(Insights.Fields(row)));
        return output.ToString();
    }

    public static Candidate[] NewCandidates(Tools tools, Profile[] profiles, IEnumerable<Candidate> current)
    {
        var existing = current.ToList();
        var result = new List<Candidate>();
        foreach(var group in profiles.GroupBy(p=>p.Preset))
        {
            var profile=group.First();
            var min=group.Min(p=>p.Crf);
            var max=group.Max(p=>p.Crf);
            if(existing.Any(c=>c.Tools.FFmpeg.Equals(tools.FFmpeg,StringComparison.OrdinalIgnoreCase)
                && c.Profile.Encoder==profile.Encoder && c.Profile.Preset==profile.Preset
                && c.Profile.Extra==profile.Extra && c.Min==min && c.Max==max))continue;
            result.Add(new Candidate(tools,profile,min,max));
        }
        if(existing.Count+result.Count>10)throw new ArgumentException("ManyCandidates");
        return result.ToArray();
    }
}
