using System.Globalization;

namespace Board;

/// <summary>Bir dildeki metinler. `words` klasöründeki dosyadan okunur; süslü ayraçlı yerler sayı ve adla dolar.</summary>
internal sealed record Words(
    string Language, string Page, IReadOnlyDictionary<string, string> Layers, IReadOnlyDictionary<string, string> Join, string Leave,
    IReadOnlyList<string> Weekdays, IReadOnlyList<string> WeekdaysShort, IReadOnlyList<string> Months, IReadOnlyList<string> MonthsShort,
    BoardWords Board, PrintWords Print, MeasureWords Measures, ReplyWords Reply)
{
    /// <summary>Sayıyı o dilin binlik ayracıyla yazar.</summary>
    public string Number(int value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", Language == "tr" ? "." : ",");

    /// <summary>Yüzdeyi o dilde yazar: `28%` veya `%28`.</summary>
    public string Percent(double value) => Language == "tr" ? $"%{Math.Round(value)}" : $"{Math.Round(value)}%";

    /// <summary>Günü o dilde yazar: `31 December 2026` veya `31 Aralık 2026`.</summary>
    public string Day(DateOnly day) => $"{day.Day} {Months[day.Month - 1]} {day.Year}";
}

/// <summary>Plaka panosunun metinleri.</summary>
internal sealed record BoardWords(string Nobody, string NobodyHint, string One, string Many, string Color, string Waiting, string Newest);

/// <summary>Ziyaretle basılan resmin metinleri.</summary>
/// <param name="Details">Resimde sırayla seçilen ayrıntılar; `print.json` içindeki basamaklarla aynı sıradadır.</param>
/// <param name="Line">Sayfada resmin altında duran cümle; resmi göremeyen de sayıyı okur.</param>
/// <param name="Complete">Resim tamamlanınca aynı yerde duran cümle.</param>
internal sealed record PrintWords(string Visits, string Each, IReadOnlyList<string> Details, string New, string Edition, string Line, string Complete);

/// <summary>Ölçüm kartlarının metinleri.</summary>
internal sealed record MeasureWords(
    string Code, string CodeLines, string CodeNote, string Others, string Weekday, string WeekdayNote, string Year, string YearTotal, string YearBest,
    string Work, string Answer, string Guests, string Visits, string Coding, IReadOnlyDictionary<string, string> Ranges, string Edition);

/// <summary>Ziyaretçiye yazılan cevaplar.</summary>
internal sealed record ReplyWords(string Joined, string Same, string Left, string Unknown);
