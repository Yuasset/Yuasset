using System.Text;

namespace Board;

/// <summary>Dört ölçüm kartını çizer: kodun dilleri, haftanın günleri, yılın ayları ve sayfanın kendi işleyişi.</summary>
internal static class MeasurePaint
{
    private const int Width = 620, Height = 400, ShownLanguages = 5;

    private static readonly HashSet<string> FrontLanguages = ["Razor", "HTML", "CSS", "JavaScript", "TypeScript", "ASP.NET", "Dart"];

    /// <summary>Kart adları ve çizimleri. Ad, dosya adında kullanılır.</summary>
    public static IReadOnlyDictionary<string, Func<Facts, Ledger, Words, Look, string>> Cards { get; } = new Dictionary<string, Func<Facts, Ledger, Words, Look, string>>
    {
        ["code"] = DrawCode,
        ["week"] = (facts, _, words, look) => DrawWeek(facts.Calendar, words, look),
        ["year"] = (facts, _, words, look) => DrawYear(facts.Calendar, words, look),
        ["work"] = DrawWork,
    };

    private static string DrawCode(Facts facts, Ledger ledger, Words words, Look look)
    {
        var body = new StringBuilder();
        var total = Math.Max(1, facts.Languages.Sum(line => line.Value));
        var shown = facts.Languages.Take(ShownLanguages).ToList();
        if (facts.Languages.Skip(ShownLanguages).Sum(line => line.Value) is > 0 and var rest)
        {
            shown.Add(KeyValuePair.Create(words.Measures.Others, rest));
        }

        var most = shown.Count == 0 ? 1 : shown.Max(line => line.Value);
        for (var row = 0; row < shown.Count; row++)
        {
            var (name, lines) = shown[row];
            var y = 88 + (row * 38);
            var tone = name == words.Measures.Others ? look.Quiet : look.Tones[LayerOf(name)];
            var width = Math.Max(6, 300.0 * lines / most);
            body.Append(look.Text(32, y + 19, name, 18, look.Strong, 600))
                .Append(Look.Slab(158, y, width, 22, 5 * width / 300, tone))
                .Append(look.Text(588, y + 19, words.Percent(100.0 * lines / total), 18, look.Strong, 600, "end"));
        }

        body.Append(look.Sentence(32, 346, words.Measures.CodeLines.Replace("{repos}", words.Number(facts.CodeRepos)), words.Number(total), 18))
            .Append(look.Text(32, 371, words.Measures.CodeNote, 18));
        return look.Card(Width, Height, words.Measures.Code, body);
    }

    private static string DrawWeek(Calendar calendar, Words words, Look look)
    {
        var body = new StringBuilder();
        var most = Math.Max(1, calendar.Weekdays.Max());
        var best = calendar.Weekdays.ToList().IndexOf(calendar.Weekdays.Max());
        for (var day = 0; day < 7; day++)
        {
            var height = 6 + (170.0 * calendar.Weekdays[day] / most);
            var x = 32 + (day * 81);
            body.Append(Look.Slab(x, 286 - height, 62, height, 9, day == best ? look.Tones[1] : look.Tones[2], day == best ? 1 : .55))
                .Append(look.Text(x + 31, 276 - height, words.Number(calendar.Weekdays[day]), 17, look.Strong, 600, "middle"))
                .Append(look.Text(x + 31, 322, words.WeekdaysShort[day], 17, day == best ? look.Strong : null, day == best ? 700 : 400, "middle"));
        }

        body.Append(look.Text(32, 371, words.Measures.WeekdayNote, 18));
        return look.Card(Width, Height, words.Measures.Weekday.Replace("{day}", words.Weekdays[best]), body);
    }

    private static string DrawYear(Calendar calendar, Words words, Look look)
    {
        var body = new StringBuilder();
        var months = calendar.Months.OrderBy(month => month.Key, StringComparer.Ordinal).ToList();
        var most = Math.Max(1, months.Max(month => month.Value));
        for (var index = 0; index < months.Count; index++)
        {
            var (key, count) = months[index];
            var height = count == 0 ? 3 : 8 + (178.0 * count / most);
            var x = 32 + (index * 47.2);
            body.Append(Look.Slab(x, 282 - height, 36, height, 5, count == most ? look.Tones[0] : look.Tones[2], count == 0 ? .35 : count == most ? 1 : .6))
                .Append(count == 0 ? "" : look.Text(x + 18, 273 - height, words.Number(count), 16, look.Strong, 600, "middle"))
                .Append(look.Text(x + 18, 312, words.MonthsShort[int.Parse(key[5..], System.Globalization.CultureInfo.InvariantCulture) - 1], 15, anchor: "middle"));
        }

        body.Append(look.Sentence(32, 346, words.Measures.YearTotal, words.Number(calendar.Total), 18))
            .Append(look.Text(32, 371, words.Measures.YearBest.Replace("{best}", words.Number(calendar.Best)).Replace("{day}", words.Day(calendar.BestDay)), 18));
        return look.Card(Width, Height, words.Measures.Year, body);
    }

    private static string DrawWork(Facts facts, Ledger ledger, Words words, Look look)
    {
        var rows = new List<(string Text, string Value)>
        {
            (words.Measures.Visits, words.Number(facts.Visits)),
            (words.Measures.Guests, words.Number(ledger.Guests.Count)),
            (words.Measures.Answer, words.Number(facts.Answers.Seconds)),
        };
        if (facts.Coding is { Hours: > 0 } coding)
        {
            rows.Add((words.Measures.Coding.Replace("{range}", words.Measures.Ranges[coding.Range]), words.Number(coding.Hours)));
        }

        rows.Add((words.Measures.Edition, words.Number(facts.Edition)));
        var body = new StringBuilder();
        var step = 280.0 / rows.Count;
        for (var row = 0; row < rows.Count; row++)
        {
            var y = 122 + (row * step);
            var tone = look.Tones[row % look.Tones.Count];
            body.Append(Look.Slab(32, y - 28, 150, 40, 9, tone, .16, tone))
                .Append(look.Text(107, y + 3, rows[row].Value, 25, look.Strong, 700, "middle"))
                .Append(look.Text(204, y + 3, rows[row].Text, 20));
        }

        return look.Card(Width, Height, words.Measures.Work, body);
    }

    private static int LayerOf(string language) => language == "SQL" ? 2 : FrontLanguages.Contains(language) ? 0 : 1;
}
