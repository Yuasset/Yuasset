using System.Text.Json;
using System.Text.RegularExpressions;

namespace Board;

/// <summary>Ziyaretçinin isteği. Başlık yalnız bilinen komutlarla karşılaştırılır; metnin içeriği hiçbir yerde kullanılmaz.</summary>
internal sealed partial record Request(string Login, string Title, DateOnly Day)
{
    /// <summary>GitHub'ın olay dosyasını okur. Beklenen alan yoksa hata verir.</summary>
    public static Request Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var issue = document.RootElement.GetProperty("issue");
        return new Request(
            issue.GetProperty("user").GetProperty("login").GetString() ?? "",
            (issue.GetProperty("title").GetString() ?? "").Trim(),
            DateOnly.FromDateTime(issue.GetProperty("created_at").GetDateTime()));
    }

    /// <summary>Ad, GitHub hesap adı biçiminde mi? Sayfaya yazılacağı için başka karakter kabul edilmez.</summary>
    public bool HasValidLogin => LoginPattern().IsMatch(Login);

    /// <summary>Başlık verilen komutla aynı mı? Büyük ve küçük harf ayrılmaz.</summary>
    public bool Asks(string command) => string.Equals(Title, command, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,38}\z")]
    private static partial Regex LoginPattern();
}
