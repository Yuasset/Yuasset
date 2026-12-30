using System.Globalization;
using System.Text.RegularExpressions;

namespace Board;

/// <summary>Panoda yazan sayılar ve en son değiştikleri gün.</summary>
internal sealed partial record Facts(int Contributions, DateOnly Day)
{
    private const string ContributionsAddress = "https://github.com/users/Yuasset/contributions";

    /// <summary>Sayıları herkese açık profil sayfasından yeniler. Kaynak yanıt vermezse veya biçimi değişmişse o sayı eski hâliyle kalır.</summary>
    public async Task<Facts> RefreshAsync(HttpClient client, DateOnly today)
    {
        var contributions = Read(await LoadAsync(client, ContributionsAddress), ContributionsPattern()) ?? Contributions;
        return contributions == Contributions ? this : new Facts(contributions, today);
    }

    /// <summary>Metindeki ilk sayıyı okur; bulamazsa boş döner.</summary>
    internal static int? Read(string text, Regex pattern) =>
        pattern.Match(text) is { Success: true } match && int.TryParse(match.Groups[1].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static async Task<string> LoadAsync(HttpClient client, string address)
    {
        try
        {
            return await client.GetStringAsync(address);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            Console.WriteLine($"{new Uri(address).Host} did not answer; the last known number stays.");
            return "";
        }
    }

    [GeneratedRegex(@"([\d,]+)\s+contributions?\s+in the last year")]
    internal static partial Regex ContributionsPattern();
}
