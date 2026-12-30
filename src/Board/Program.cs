using System.Text.Json;
using Board;

// Kullanım: Board refresh | Board answer <olay dosyası> <cevap dosyası> | Board draw. Depo kökünde çalışır.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
T Load<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), json) ?? throw new InvalidDataException($"{path} is empty.");
void Save<T>(string path, T value) => File.WriteAllText(path, JsonSerializer.Serialize(value, json) + "\n");

var ledger = new Ledger(Load<List<Guest>>("data/guests.json"));
var facts = Load<Facts>("data/facts.json");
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
        using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("profile-board");
            facts = await facts.RefreshAsync(client, DateOnly.FromDateTime(DateTime.UtcNow));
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
    File.WriteAllText($"art/board-{words.Language}-dark.svg", Paint.Draw(ledger, facts, words, isNight: true));
    File.WriteAllText($"art/board-{words.Language}-light.svg", Paint.Draw(ledger, facts, words, isNight: false));
    File.WriteAllText(words.Page, PageText.Write(File.ReadAllText(words.Page), PageText.Describe(ledger, words)));
}

Console.WriteLine($"{ledger.Guests.Count} guests, {facts.Hours} hours, {facts.Contributions} contributions.");
return 0;
