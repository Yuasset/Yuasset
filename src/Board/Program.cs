using System.Text.Json;
using Board;

// Kullanım: Board refresh | Board answer <olay dosyası> <cevap dosyası> | Board draw. Depo kökünde çalışır.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };
T Load<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), json) ?? throw new InvalidDataException($"{path} is empty.");
void Save<T>(string path, T value) => File.WriteAllText(path, JsonSerializer.Serialize(value, json) + "\n");
void Rewrite(string path, Func<string, string> change) => File.WriteAllText(path, change(File.ReadAllText(path)));

var ledger = new Ledger(Load<List<Guest>>("data/guests.json"));
var facts = Load<Facts>("data/facts.json");
var sheet = Load<PrintSheet>("data/print.json");
var languages = Directory.GetFiles("words", "*.json").Order(StringComparer.Ordinal).Select(Load<Words>).ToList();

switch (args)
{
    case ["answer", var eventPath, var replyPath]:
        if (Desk.Answer(Request.Read(File.ReadAllText(eventPath)), ledger, languages) is not { } reply)
        {
            Console.WriteLine("Not a request for the board; nothing changed.");
            return 0;
        }

        File.WriteAllText(replyPath, reply);
        Save("data/guests.json", ledger.Guests);
        break;
    case ["refresh"]:
        using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) })
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("profile-board");
            var commands = languages.SelectMany(words => words.Join.Values.Append(words.Leave)).ToList();
            facts = await new Press(client, Environment.GetEnvironmentVariable("GITHUB_TOKEN"), commands, Load<Accounts>("data/accounts.json").WakaTime).RefreshAsync(facts, DateOnly.FromDateTime(DateTime.UtcNow));
        }

        Save("data/facts.json", facts);
        break;
    case ["draw"]:
        break;
    default:
        Console.Error.WriteLine("Use: refresh | answer <event file> <reply file> | draw");
        return 1;
}

foreach (var words in languages)
{
    foreach (var look in new[] { new Look(IsNight: true), new Look(IsNight: false) })
    {
        var ending = $"{words.Language}-{look.Name}.svg";
        File.WriteAllText($"art/board-{ending}", Paint.Draw(ledger, words, look));
        File.WriteAllText($"art/print-{ending}", PrintPaint.Draw(sheet, facts, words, look));
        Rewrite($"art/cover-{ending}", cover => PageText.NameCover(cover, ledger, look));
        foreach (var (name, draw) in MeasurePaint.Cards)
        {
            File.WriteAllText($"art/measure-{name}-{ending}", draw(facts, ledger, words, look));
        }
    }

    Rewrite(words.Page, page => PageText.Replace(PageText.Replace(page, "guests", PageText.Describe(ledger, words)), "visits", PageText.Describe(facts, sheet, words)));
}

Console.WriteLine($"Print no. {facts.Edition}: {facts.Visits} visits ({facts.NewVisits} new), {ledger.Guests.Count} guests, {facts.Languages.Sum(line => line.Value)} lines.");
return 0;
