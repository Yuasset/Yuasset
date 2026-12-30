namespace Board;

/// <summary>Bir dildeki metinler. `words` klasöründeki dosyadan okunur; süslü ayraçlı yerler sayı ve adla dolar.</summary>
internal sealed record Words(
    string Language, string Page, IReadOnlyDictionary<string, string> Layers, IReadOnlyDictionary<string, string> Join, string Leave,
    string Nobody, string NobodyHint, string One, string Many, string ColorHint, string Waiting, string Hours, string Contributions, string Since, string AsOf,
    string Newest, string ReplyJoined, string ReplySame, string ReplyLeft, string ReplyUnknown)
{
    /// <summary>Sayıyı o dilin binlik ayracıyla yazar.</summary>
    public string Number(int value) => value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", Language == "tr" ? "." : ",");
}
