using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Board;

/// <summary>Kaynaklardan gelen metni ölçüme çevirir. Biçim tanınmazsa boş döner; hiçbir zaman tahmin üretmez.</summary>
internal static partial class Readers
{
    private const int LargestFile = 150_000;

    private static readonly Dictionary<string, string> Languages = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = "C#", [".cshtml"] = "Razor", [".razor"] = "Razor", [".html"] = "HTML", [".css"] = "CSS", [".scss"] = "CSS",
        [".js"] = "JavaScript", [".jsx"] = "JavaScript", [".ts"] = "TypeScript", [".tsx"] = "TypeScript", [".java"] = "Java", [".php"] = "PHP",
        [".py"] = "Python", [".cpp"] = "C++", [".c"] = "C", [".h"] = "C", [".l"] = "Lex", [".y"] = "Yacc", [".r"] = "R", [".sql"] = "SQL",
        [".kt"] = "Kotlin", [".aspx"] = "ASP.NET", [".sh"] = "Shell", [".dart"] = "Dart",
    };

    /// <summary>Profil sayfasındaki katkı takviminden ay, gün ve en yoğun gün özetini çıkarır.</summary>
    public static Calendar? ReadCalendar(string page)
    {
        var counts = TipPattern().Matches(page).ToDictionary(tip => tip.Groups[1].Value, tip => ToNumber(tip.Groups[2].Value));
        var days = DayPattern().Matches(page)
            .Select(cell => cell.Value)
            .Select(cell => (Date: DatePattern().Match(cell), Id: IdPattern().Match(cell)))
            .Where(cell => cell.Date.Success && cell.Id.Success)
            .Select(cell => (Day: DateOnly.ParseExact(cell.Date.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture), Count: counts.GetValueOrDefault(cell.Id.Groups[1].Value)))
            .OrderBy(cell => cell.Day)
            .ToList();
        if (days.Count == 0 || TotalPattern().Match(page) is not { Success: true } total)
        {
            return null;
        }

        var months = days.GroupBy(cell => cell.Day.ToString("yyyy-MM", CultureInfo.InvariantCulture)).TakeLast(12).ToDictionary(month => month.Key, month => month.Sum(cell => cell.Count));
        var weekdays = Enumerable.Range(0, 7).Select(index => days.Where(cell => ((int)cell.Day.DayOfWeek + 6) % 7 == index).Sum(cell => cell.Count)).ToList();
        var best = days.MaxBy(cell => cell.Count);
        return new Calendar(ToNumber(total.Groups[1].Value), months, weekdays, best.Day, best.Count);
    }

    /// <summary>Ziyaret sayacının rozetindeki son sayıyı okur.</summary>
    public static int? ReadVisits(string badge) => BadgePattern().Matches(badge) is { Count: > 0 } found ? ToNumber(found[^1].Groups[1].Value) : null;

    /// <summary>Sayfada adı bulunan süre aralıkları. Başka aralık gelirse sayı yazılmaz; neyin toplamı olduğu bilinmez.</summary>
    public static readonly IReadOnlyList<string> Ranges = ["last_7_days", "last_30_days", "last_6_months", "last_year", "all_time"];

    /// <summary>Editör süresini okur. Hesaba bağlı GitHub adı beklenen kişi değilse veya süre gizliyse boş döner.</summary>
    public static Coding? ReadCoding(string profile, string stats, string owner)
    {
        if (!profile.StartsWith('{') || !stats.StartsWith('{'))
        {
            return null;
        }

        using var account = JsonDocument.Parse(profile);
        using var time = JsonDocument.Parse(stats);
        if (!account.RootElement.TryGetProperty("data", out var person) || !time.RootElement.TryGetProperty("data", out var data)
            || !person.TryGetProperty("github_username", out var name) || !string.Equals(name.GetString(), owner, StringComparison.OrdinalIgnoreCase)
            || !data.TryGetProperty("total_seconds", out var seconds) || seconds.ValueKind != JsonValueKind.Number
            || !data.TryGetProperty("range", out var range) || !Ranges.Contains(range.GetString()))
        {
            return null;
        }

        return new Coding((int)(seconds.GetDouble() / 3600), range.GetString()!);
    }

    /// <summary>Kapanmış pano kayıtlarından ortalama cevap süresini hesaplar.</summary>
    public static Answers? ReadAnswers(string json, IReadOnlyCollection<string> commands)
    {
        if (!json.StartsWith('['))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        var times = document.RootElement.EnumerateArray()
            .Where(issue => commands.Contains(issue.GetProperty("title").GetString()?.Trim() ?? "", StringComparer.OrdinalIgnoreCase) && issue.GetProperty("closed_at").ValueKind == JsonValueKind.String)
            .Select(issue => (issue.GetProperty("closed_at").GetDateTime() - issue.GetProperty("created_at").GetDateTime()).TotalSeconds)
            .Where(time => time is > 0 and < 3600)
            .ToList();
        return times.Count == 0 ? null : new Answers(times.Count, (int)Math.Round(times.Average()));
    }

    /// <summary>Depo arşivindeki boş olmayan satırları dile göre sayar. Hazır tema, kütüphane, üretilmiş dosya, çok büyük dosya ve deponun `.gitattributes` içinde hazır diye işaretlediği dosya sayılmaz.</summary>
    public static IReadOnlyDictionary<string, int> CountLines(Stream archive)
    {
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read);
        var lines = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var marked = ReadMarks(zip);
        foreach (var entry in zip.Entries)
        {
            var path = entry.FullName[(entry.FullName.IndexOf('/') + 1)..];
            if (entry.Length > LargestFile || IsReadyMade(path) || marked.Any(mark => mark.IsMatch(path)) || !Languages.TryGetValue(Path.GetExtension(path), out var language))
            {
                continue;
            }

            using var reader = new StreamReader(entry.Open());
            var count = 0;
            while (reader.ReadLine() is { } line)
            {
                count += string.IsNullOrWhiteSpace(line) ? 0 : 1;
            }

            if (count > 0)
            {
                lines[language] = lines.GetValueOrDefault(language) + count;
            }
        }

        return lines;
    }

    /// <summary>Deponun kökündeki `.gitattributes` dosyasından hazır veya üretilmiş diye işaretlenen yolları okur; GitHub da dil etiketinde aynı işaretlere uyar.</summary>
    private static List<Regex> ReadMarks(ZipArchive zip)
    {
        if (zip.Entries.FirstOrDefault(entry => entry.FullName.EndsWith("/.gitattributes", StringComparison.Ordinal) && entry.FullName.Count(letter => letter == '/') == 1) is not { } file)
        {
            return [];
        }

        using var reader = new StreamReader(file.Open());
        return [.. reader.ReadToEnd().Split('\n')
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length > 1 && !parts[0].StartsWith('#') && parts.Skip(1).Any(part => part is "linguist-vendored" or "linguist-vendored=true" or "linguist-generated" or "linguist-generated=true"))
            .Select(parts => ToPattern(parts[0]))];
    }

    /// <summary>Git yol kalıbını düzenli ifadeye çevirir. İçinde `/` olmayan kalıp her klasörde geçerlidir.</summary>
    private static Regex ToPattern(string glob)
    {
        var body = Regex.Escape(glob.TrimStart('/')).Replace(@"\*\*/", "(.*/)?").Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*").Replace(@"\?", "[^/]");
        return new Regex($"{(glob.Contains('/') ? "^" : "(^|/)")}{body}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

    /// <summary>Dosya hazır tema, kütüphane veya araç çıktısı mı?</summary>
    public static bool IsReadyMade(string path) => ReadyMadePattern().IsMatch(path);

    private static int ToNumber(string text) => int.TryParse(text, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var value) ? value : 0;

    [GeneratedRegex("""<tool-tip[^>]*\bfor="([^"]+)"[^>]*>\s*([\d,]+|No)\s+contributions?""")]
    private static partial Regex TipPattern();

    [GeneratedRegex("""<td[^>]*\bContributionCalendar-day\b[^>]*>""")]
    private static partial Regex DayPattern();

    [GeneratedRegex("""\bdata-date="(\d{4}-\d{2}-\d{2})["]""")]
    private static partial Regex DatePattern();

    [GeneratedRegex("""\bid="([^"]+)["]""")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"([\d,]+)\s+contributions?\s+in the last year")]
    private static partial Regex TotalPattern();

    [GeneratedRegex(@">([\d,]+)</text>")]
    private static partial Regex BadgePattern();

    [GeneratedRegex(@"(^|/)(wwwroot|dist|libs?|node_modules|vendor|bin|obj|packages|Migrations|android|ios|build|assets)/|\.min\.|\.Designer\.|\.g\.|\.(l|y)\.(c|h)$|AssemblyInfo|bootstrap|jquery|extension\.js$|(^|/)lang/[^/]+/(auth|pagination|passwords|validation)\.php$", RegexOptions.IgnoreCase)]
    private static partial Regex ReadyMadePattern();
}
