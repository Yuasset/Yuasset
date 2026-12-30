using System.Net.Http.Headers;
using System.Text.Json;

namespace Board;

/// <summary>Ölçümleri kaynaklarından toplar. Yanıt vermeyen veya biçimi değişen kaynakta son bilinen değer korunur.</summary>
/// <param name="wakaTimeId">WakaTime hesabının herkese açık kimliği. Boşsa hesap bağlı değildir ve hiç sorulmaz.</param>
internal sealed class Press(HttpClient client, string? token, IReadOnlyCollection<string> commands, string? wakaTimeId = null)
{
    /// <summary>Bütün sorguların sahibi. Başka hesaba ait sayı bu ad tutmadığı için sayfaya giremez.</summary>
    public const string Owner = "Yuasset";

    private const string Api = "https://api.github.com";

    /// <summary>Yeni ölçümleri getirir. Bir şey değiştiyse baskı numarası ve gün de ilerler.</summary>
    public async Task<Facts> RefreshAsync(Facts known, DateOnly today)
    {
        var counter = Readers.ReadVisits(await LoadAsync($"https://komarev.com/ghpvc/?username={Owner}-st&style=flat"));
        var reads = known.OwnReads + (counter is null ? 0 : 1);
        var visits = counter is { } shown ? Math.Max(known.Visits, shown - reads) : known.Visits;
        var fresh = known with
        {
            Visits = visits,
            Calendar = Readers.ReadCalendar(await LoadAsync($"https://github.com/users/{Owner}/contributions")) ?? known.Calendar,
            Code = await CountCodeAsync(known.Code),
            Answers = Readers.ReadAnswers(await LoadAsync($"{Api}/repos/{Owner}/{Owner}/issues?state=closed&per_page=100"), commands) ?? known.Answers,
            Coding = await ReadCodingAsync(known.Coding),
        };
        return JsonSerializer.Serialize(fresh) == JsonSerializer.Serialize(known)
            ? known with { OwnReads = reads }
            : fresh with { OwnReads = reads, NewVisits = visits - known.Visits, Day = today, Edition = known.Edition + 1 };
    }

    private async Task<Coding?> ReadCodingAsync(Coding? known)
    {
        if (!Guid.TryParse(wakaTimeId, out var id))
        {
            return null;
        }

        var address = $"https://wakatime.com/api/v1/users/{id}";
        return Readers.ReadCoding(await LoadAsync(address), await LoadAsync($"{address}/stats"), Owner) ?? known;
    }

    private async Task<IReadOnlyDictionary<string, RepoCode>> CountCodeAsync(IReadOnlyDictionary<string, RepoCode> known)
    {
        var list = await LoadAsync($"{Api}/users/{Owner}/repos?per_page=100");
        if (!list.StartsWith('['))
        {
            return known;
        }

        using var document = JsonDocument.Parse(list);
        var code = new SortedDictionary<string, RepoCode>(StringComparer.Ordinal);
        foreach (var repo in document.RootElement.EnumerateArray())
        {
            var name = repo.GetProperty("name").GetString()!;
            var pushed = repo.GetProperty("pushed_at").GetString() ?? "";
            // Bu sayfanın kendi deposu sayılmaz; sayfa kendi programıyla rakam şişirmesin.
            if (repo.GetProperty("fork").GetBoolean() || name == Owner)
            {
                continue;
            }

            if (known.TryGetValue(name, out var counted) && counted.Pushed == pushed)
            {
                code[name] = counted;
                continue;
            }

            try
            {
                var archive = await client.GetByteArrayAsync($"https://codeload.github.com/{Owner}/{name}/zip/refs/heads/{repo.GetProperty("default_branch").GetString()}");
                code[name] = new RepoCode(pushed, Readers.CountLines(new MemoryStream(archive)));
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException or InvalidDataException)
            {
                Console.WriteLine($"{name} could not be counted; the last known lines stay.");
                if (counted is not null)
                {
                    code[name] = counted;
                }
            }
        }

        return code;
    }

    private async Task<string> LoadAsync(string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        // Anahtar yalnız GitHub'ın kendi adresine gider.
        if (token is { Length: > 0 } && address.StartsWith(Api + "/", StringComparison.Ordinal))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        try
        {
            using var response = await client.SendAsync(request);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : Missing(address);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            return Missing(address);
        }
    }

    private static string Missing(string address)
    {
        Console.WriteLine($"{new Uri(address).Host} did not answer; the last known value stays.");
        return "";
    }
}
