using System.Text;

namespace Board;

/// <summary>Hazır dosyalarda yalnız işaretli yeri değiştirir: sayfadaki ad satırı ve kapaktaki plaka adları.</summary>
internal static class PageText
{
    private const int NamesOnCover = 5;

    /// <summary>En yeni beş adı bağlantı olarak yazar; kimse yoksa boş metin verir.</summary>
    public static string Describe(Ledger ledger, Words words) => ledger.Guests.Count == 0
        ? ""
        : words.Board.Newest.Replace("{names}", string.Join(", ", ledger.Guests.Reverse().Take(5).Select(guest => $"[@{guest.Login}](https://github.com/{guest.Login})")));

    /// <summary>Ziyaret sayısını ve resimde sırada görünecek ayrıntıyı bir cümleyle anlatır.</summary>
    public static string Describe(Facts facts, PrintSheet sheet, Words words)
    {
        var next = sheet.Milestones.TakeWhile(at => facts.Visits >= at).Count();
        var isComplete = next == sheet.Milestones.Count;
        return (isComplete ? words.Print.Complete : words.Print.Line)
            .Replace("{value}", words.Number(facts.Visits))
            .Replace("{next}", isComplete ? "" : words.Print.Details[next])
            .Replace("{at}", isComplete ? "" : words.Number(sheet.Milestones[next]));
    }

    /// <summary>İki işaret arasını değiştirir; başka hiçbir yere dokunmaz. İşaretlerden biri yoksa hata verir.</summary>
    public static string Replace(string text, string mark, string content)
    {
        var (open, close) = ($"<!-- {mark} -->", $"<!-- /{mark} -->");
        var start = text.IndexOf(open, StringComparison.Ordinal);
        var end = text.IndexOf(close, StringComparison.Ordinal);
        if (start < 0 || end < start)
        {
            throw new InvalidDataException($"The {mark} marks are missing.");
        }

        return $"{text[..(start + open.Length)]}\n{content}\n{text[end..]}";
    }

    /// <summary>En yeni adları kapaktaki portrenin plakalarına, kod satırlarının arasına yazar.</summary>
    public static string NameCover(string cover, Ledger ledger, Look look)
    {
        for (var index = 0; index < Ledger.Layers.Count; index++)
        {
            var names = new StringBuilder();
            foreach (var (row, guest) in ledger.Newest(Ledger.Layers[index], NamesOnCover).Index())
            {
                names.Append(Look.Invariant($"<text class=\"guest\" x=\"10\" y=\"{42 + (row * 25)}\" fill=\"{look.Tones[index]}\">{Look.Escape(Paint.Shorten(guest.Login))}</text>"));
            }

            cover = Replace(cover, $"names {Ledger.Layers[index]}", names.ToString());
        }

        return cover;
    }
}
