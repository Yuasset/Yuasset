using System.Globalization;
using System.Text.RegularExpressions;

namespace Board;

/// <summary>Panoda yazan sayılar ve en son değiştikleri gün.</summary>
internal sealed partial record Facts(int Hours, int Contributions, DateOnly Day)
{
    private const string HoursAddress = "https://wakatime.com/badge/user/46b90438-4acb-4c78-9d39-dcc04f80c6ce.svg";
    private const string ContributionsAddress = "https://github.com/users/Yuasset/contributions";

    /// <summary>Sayıları herkese açık sayfalardan yeniler. Kaynak yanıt vermezse veya biçimi değişmişse o sayı eski hâliyle kalır.</summary>
    public async Task<Facts> RefreshAsync(HttpClient client, DateOnly today)
    {
        var hours = Read(await LoadAsync(client, HoursAddress), HoursPattern()) ?? Hours;
        var contributions = Read(await LoadAsync(client, ContributionsAddress), ContributionsPattern()) ?? Contributions;
        return hours == Hours && contributions == Contributions ? this : new Facts(hours, contributions, today);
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

    [GeneratedRegex(@">([\d,]+) hrs")]
    internal static partial Regex HoursPattern();

    [GeneratedRegex(@"([\d,]+)\s+contributions?\s+in the last year")]
    internal static partial Regex ContributionsPattern();
}
