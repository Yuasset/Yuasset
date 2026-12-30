namespace Board;

/// <summary>Sayfadaki "en yeni adlar" satırını günceller.</summary>
internal static class PageText
{
    private const string Start = "<!-- guests -->", End = "<!-- /guests -->";

    /// <summary>En yeni beş adı bağlantı olarak yazar; kimse yoksa boş metin verir.</summary>
    public static string Describe(Ledger ledger, Words words) => ledger.Guests.Count == 0
        ? ""
        : words.Newest.Replace("{names}", string.Join(", ", ledger.Guests.Reverse().Take(5).Select(guest => $"[@{guest.Login}](https://github.com/{guest.Login})")));

    /// <summary>İki işaret arasını değiştirir; başka hiçbir yere dokunmaz. İşaretlerden biri yoksa hata verir.</summary>
    public static string Write(string page, string sentence)
    {
        var start = page.IndexOf(Start, StringComparison.Ordinal);
        var end = page.IndexOf(End, StringComparison.Ordinal);
        if (start < 0 || end < start)
        {
            throw new InvalidDataException("The page has no guest marks.");
        }

        return $"{page[..(start + Start.Length)]}\n{sentence}\n{page[end..]}";
    }
}
