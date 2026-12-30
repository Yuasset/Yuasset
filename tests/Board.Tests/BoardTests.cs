using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Xml.Linq;

namespace Board.Tests;

public sealed class BoardTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly List<Words> Languages = [Load<Words>("en"), Load<Words>("tr")];
    private static readonly PrintSheet Sheet = Load<PrintSheet>("print");
    private static readonly Look[] Themes = [new(IsNight: true), new(IsNight: false)];

    private static readonly Facts Numbers = new(
        Visits: 2753, NewVisits: 12, OwnReads: 4,
        new Calendar(1554, new Dictionary<string, int> { ["2026-11"] = 0, ["2026-12"] = 1554 }, [0, 1, 2, 3, 4, 5, 6], new DateOnly(2026, 12, 10), 123),
        new Dictionary<string, RepoCode> { ["shop"] = new("2026-01-01T00:00:00Z", new Dictionary<string, int> { ["C#"] = 900, ["Razor"] = 600, ["SQL"] = 20 }) },
        new Answers(1, 34), Coding: null, Today, Edition: 7);

    private static T Load<T>(string name) => JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "files", $"{name}.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    private static Ledger CreateLedger(int front = 0, int middle = 0, int back = 0)
    {
        var ledger = new Ledger([]);
        foreach (var (layer, count) in new[] { ("front", front), ("middle", middle), ("back", back) })
        {
            for (var i = 0; i < count; i++)
            {
                ledger.Join($"{layer}-guest-{i}", layer, Today);
            }
        }

        return ledger;
    }

    private static Request CreateRequest(string login, string title) => Request.Read(JsonSerializer.Serialize(new { issue = new { title, created_at = "2026-12-31T09:00:00Z", user = new { login } } }));

    [Fact]
    public void One_account_stays_on_one_plate()
    {
        var ledger = CreateLedger();

        Assert.True(ledger.Join("Octocat", "front", Today).IsChanged);
        Assert.False(ledger.Join("octoCAT", "front", Today).IsChanged);
        Assert.True(ledger.Join("octocat", "back", Today).IsChanged);
        Assert.Equal("back", Assert.Single(ledger.Guests).Layer);
    }

    [Fact]
    public void Leaving_removes_the_name()
    {
        var ledger = CreateLedger(front: 2);

        Assert.True(ledger.Leave("FRONT-GUEST-0"));
        Assert.False(ledger.Leave("front-guest-0"));
        Assert.Single(ledger.Guests);
    }

    [Theory]
    [InlineData(0, 0, 0, "#30363D", "#D1D9E0")]
    [InlineData(5, 0, 0, "#FF4040", "#40FFFF")]
    [InlineData(3, 3, 3, "#FFFFFF", "#404040")]
    [InlineData(4, 2, 0, "#FFA040", "#40A0FF")]
    public void Layers_mix_like_light_at_night_and_like_ink_by_day(int front, int middle, int back, string night, string day)
    {
        var ledger = CreateLedger(front, middle, back);

        Assert.Equal(night, Paint.Mix(ledger, isNight: true));
        Assert.Equal(day, Paint.Mix(ledger, isNight: false));
    }

    [Theory]
    [InlineData("I work on the front layer", "**Front** plate")]
    [InlineData("  i WORK on the back layer ", "**Back** plate")]
    [InlineData("Orta katmanda çalışıyorum", "**Orta** plakasında")]
    [InlineData("Take my name off", "was not on the board")]
    [InlineData("Adımı silin", "panoda yoktu")]
    public void Guest_is_answered_in_their_own_language(string title, string expected)
    {
        var reply = Desk.Answer(CreateRequest("octocat", title), CreateLedger(), Languages);

        Assert.Contains(expected, reply);
        Assert.DoesNotMatch(@"\{\w+\}", reply);
    }

    [Theory]
    [InlineData("octocat", "Your build is broken")]
    [InlineData("octocat", "I work on the front layer; rm -rf /")]
    [InlineData("a](https://example.com)", "I work on the front layer")]
    [InlineData("<script>", "I work on the front layer")]
    [InlineData("octocat\n", "I work on the front layer")]
    [InlineData("", "I work on the front layer")]
    public void Anything_else_leaves_the_board_alone(string login, string title)
    {
        var ledger = CreateLedger();

        Assert.Null(Desk.Answer(CreateRequest(login, title), ledger, Languages));
        Assert.Empty(ledger.Guests);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(40, 12, 25)]
    public void Board_is_valid_in_every_language_and_theme(int front, int middle, int back) =>
        EveryLook((words, look) => AssertDrawing(Paint.Draw(CreateLedger(front, middle, back), words, look)));

    [Fact]
    public void Newest_names_come_first_and_long_names_are_cut()
    {
        var ledger = CreateLedger(front: 20);
        ledger.Join("a-very-long-account-name", "front", Today);
        var board = Paint.Draw(ledger, Languages[0], Themes[0]);

        Assert.Contains("a-very-long-ac…", board);
        Assert.Contains("front-guest-19", board);
        Assert.DoesNotContain(">front-guest-0<", board);
    }

    [Fact]
    public void Page_changes_only_between_the_marks()
    {
        const string page = "before\n<!-- guests -->\nold\n<!-- /guests -->\nafter\n";
        var written = PageText.Replace(page, "guests", PageText.Describe(CreateLedger(front: 7), Languages[0]));

        Assert.StartsWith("before\n<!-- guests -->\nNewest names: [@front-guest-6](https://github.com/front-guest-6)", written);
        Assert.EndsWith("\n<!-- /guests -->\nafter\n", written);
        Assert.DoesNotContain("old", written);
        Assert.Throws<InvalidDataException>(() => PageText.Replace("nothing here", "guests", "text"));
    }

    [Fact]
    public void Portrait_carries_the_newest_names_until_they_leave()
    {
        const string cover = "a<!-- names front -->\nold\n<!-- /names front -->b<!-- names middle -->\n\n<!-- /names middle -->c<!-- names back -->\n\n<!-- /names back -->d";
        var ledger = CreateLedger(front: 8);
        var named = PageText.NameCover(cover, ledger, Themes[0]);

        Assert.Contains(">front-guest-7</text>", named);
        Assert.DoesNotContain(">front-guest-2</text>", named);
        Assert.DoesNotContain("old", named);

        ledger.Leave("front-guest-7");
        Assert.DoesNotContain("front-guest-7", PageText.NameCover(named, ledger, Themes[0]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(2753)]
    public void Every_visit_adds_exactly_one_dot(int visits)
    {
        int CountAll(int count) => Enumerable.Range(0, 3).Sum(plate => PrintPaint.CountDots(count, plate));

        Assert.Equal(visits, CountAll(visits));
        Assert.Equal(visits + 1, CountAll(visits + 1));
    }

    [Fact]
    public void Dots_stay_inside_the_picture()
    {
        for (var dot = 0; dot < Sheet.Milestones[^1]; dot += 7)
        {
            var (x, y) = PrintPaint.Place(dot, Sheet);

            Assert.All(Enumerable.Range(0, 3), plate => Assert.InRange(Sheet.Light(plate, x, y), 0, 1));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2753, 12)]
    [InlineData(29_999, 40)]
    [InlineData(90_000, 40)]
    public void Picture_is_valid_from_the_first_visit_to_the_last(int visits, int newVisits)
    {
        var facts = Numbers with { Visits = visits, NewVisits = newVisits };

        EveryLook((words, look) =>
        {
            AssertDrawing(PrintPaint.Draw(Sheet, facts, words, look));
            Assert.Equal(Sheet.Milestones.Count, words.Print.Details.Count);
            var line = PageText.Describe(facts, Sheet, words);
            Assert.Contains(words.Number(visits), line);
            Assert.DoesNotMatch(@"\{\w+\}", line);
        });
    }

    [Fact]
    public void Cards_are_valid_on_good_days_and_empty_days()
    {
        var empty = Numbers with { Code = new Dictionary<string, RepoCode>(), Calendar = Numbers.Calendar with { Total = 0, Best = 0, Weekdays = [0, 0, 0, 0, 0, 0, 0], Months = new Dictionary<string, int> { ["2026-12"] = 0 } } };

        foreach (var facts in new[] { Numbers, empty, Numbers with { Coding = new Coding(1321, "last_6_months") } })
        {
            foreach (var draw in MeasurePaint.Cards.Values)
            {
                EveryLook((words, look) => AssertDrawing(draw(facts, CreateLedger(front: 1), words, look)));
            }
        }
    }

    [Fact]
    public void Calendar_is_read_day_by_day()
    {
        const string page = """
            <h2>1,561 contributions
              in the last year</h2>
            <td data-date="2026-12-10" id="d-4-1" class="ContributionCalendar-day"></td><tool-tip for="d-4-1">1,123 contributions on December 10th.</tool-tip>
            <td data-date="2026-12-14" id="d-1-1" class="ContributionCalendar-day"></td><tool-tip for="d-1-1">1 contribution on December 14th.</tool-tip>
            <td data-date="2026-11-30" id="d-1-0" class="ContributionCalendar-day"></td><tool-tip for="d-1-0">No contributions on November 30th.</tool-tip>
            """;
        var calendar = Readers.ReadCalendar(page)!;

        Assert.Equal((1561, new DateOnly(2026, 12, 10), 1123), (calendar.Total, calendar.BestDay, calendar.Best));
        Assert.Equal([1, 0, 0, 1123, 0, 0, 0], calendar.Weekdays);
        Assert.Equal((0, 1124), (calendar.Months["2026-11"], calendar.Months["2026-12"]));
        Assert.Null(Readers.ReadCalendar("changed format"));
    }

    [Theory]
    [InlineData("Yuasset", 7200, "last_30_days", 2)]
    [InlineData("yuasset", 7200, "all_time", 2)]
    [InlineData("somebody-else", 7200, "last_30_days", null)]
    [InlineData(null, 7200, "last_30_days", null)]
    [InlineData("Yuasset", null, "last_30_days", null)]
    [InlineData("Yuasset", 7200, "a_new_range", null)]
    public void Editor_hours_count_only_when_the_account_is_mine(string? github, int? seconds, string range, int? hours)
    {
        var profile = JsonSerializer.Serialize(new { data = new { username = (string?)null, github_username = github } });
        var stats = JsonSerializer.Serialize(new { data = new { total_seconds = seconds, range } });

        Assert.Equal(hours, Readers.ReadCoding(profile, stats, Press.Owner)?.Hours);
    }

    [Fact]
    public async Task Editor_hours_need_a_connected_account()
    {
        const string id = "11111111-2222-3333-4444-555555555555";
        string? Reply(Uri address) => address.Host != "wakatime.com" ? null : address.AbsolutePath.EndsWith("/stats", StringComparison.Ordinal)
            ? """{"data":{"total_seconds":36000,"range":"last_7_days"}}"""
            : """{"data":{"github_username":"Yuasset"}}""";
        var source = new FakeSource(Reply);
        using var client = new HttpClient(source);

        var connected = await new Press(client, null, [], id).RefreshAsync(Numbers, Today);
        Assert.Equal(new Coding(10, "last_7_days"), connected.Coding);

        using var silent = new HttpClient(new FakeSource(_ => null));
        Assert.Equal(connected.Coding, (await new Press(silent, null, [], id).RefreshAsync(connected, Today)).Coding);

        source.Addresses.Clear();
        Assert.Null((await new Press(client, null, []).RefreshAsync(connected, Today)).Coding);
        Assert.DoesNotContain(source.Addresses, address => address.Host == "wakatime.com");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Empty_editor_hours_are_not_shown(int hours, bool isShown) => EveryLook((words, look) =>
        Assert.Equal(isShown, MeasurePaint.Cards["work"](Numbers with { Coding = new Coding(hours, "last_year") }, CreateLedger(), words, look).Contains("WakaTime")));

    [Fact]
    public void Every_range_has_words_in_every_language() =>
        Assert.All(Languages, words => Assert.All(Readers.Ranges, range => Assert.NotEmpty(words.Measures.Ranges[range])));

    [Fact]
    public void Only_my_own_lines_are_counted()
    {
        using var archive = CreateArchive(
            ("Program.cs", "one\n\n  \ntwo\n"), ("Views/Home.cshtml", "one\n"), ("wwwroot/theme.css", "theme\n"),
            ("Migrations/First.cs", "made by a tool\n"), ("js/jquery.js", "library\n"), ("lang/tr/validation.php", "framework\n"), ("photo.png", "not code\n"));

        Assert.Equal(new Dictionary<string, int> { ["C#"] = 2, ["Razor"] = 1 }, Readers.CountLines(archive));
    }

    [Fact]
    public void Files_marked_as_ready_made_are_left_out()
    {
        using var archive = CreateArchive(
            (".gitattributes", "# theme\r\n* text=auto\r\nAreas/**/Panel.cshtml linguist-vendored\r\n/site/** linguist-vendored=true\r\n*.gen.cs linguist-generated\r\nMine.cs -linguist-vendored\r\n"),
            ("Areas/Admin/Views/Panel.cshtml", "theme\n"), ("Areas/Panel.cshtml", "theme\n"), ("Areas/Admin/Views/List.cshtml", "mine\n"),
            ("site/app/main.ts", "theme\n"), ("src/site/main.ts", "mine\n"), ("src/Api.gen.cs", "tool\n"), ("Mine.cs", "mine\n"));

        Assert.Equal(new Dictionary<string, int> { ["C#"] = 1, ["Razor"] = 1, ["TypeScript"] = 1 }, Readers.CountLines(archive));
    }

    private static MemoryStream CreateArchive(params (string Path, string Text)[] files)
    {
        var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, text) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry($"shop-main/{path}").Open());
                writer.Write(text);
            }
        }

        file.Position = 0;
        return file;
    }

    [Fact]
    public async Task Silent_sources_change_nothing()
    {
        using var client = new HttpClient(new FakeSource(_ => null));
        var fresh = await new Press(client, "secret", []).RefreshAsync(Numbers, Today.AddDays(1));

        Assert.Equal(Numbers, fresh);
    }

    [Theory]
    [InlineData(2770, 2765, 12, 8)] // Programın dört eski okuması ve bu okuması düşülür.
    [InlineData(2758, 2753, 12, 7)]
    [InlineData(10, 2753, 12, 7)] // Sayaç sıfırlanırsa basılan noktalar silinmez.
    public async Task Own_reads_are_not_visits(int shown, int visits, int newVisits, int edition)
    {
        using var client = new HttpClient(new FakeSource(address => address.Host == "komarev.com" ? $"<svg><text>Profile views</text><text>{shown:#,0}</text></svg>" : null));
        var fresh = await new Press(client, "secret", []).RefreshAsync(Numbers, Today.AddDays(1));

        Assert.Equal((visits, newVisits, 5, edition), (fresh.Visits, fresh.NewVisits, fresh.OwnReads, fresh.Edition));
    }

    [Fact]
    public async Task Key_is_sent_only_to_github()
    {
        var source = new FakeSource(_ => null);
        using var client = new HttpClient(source);
        await new Press(client, "secret", []).RefreshAsync(Numbers, Today);

        Assert.NotEmpty(source.HostsWithKey);
        Assert.All(source.HostsWithKey, host => Assert.Equal("api.github.com", host));
    }

    [Fact]
    public void Answer_time_comes_from_the_board_requests()
    {
        const string issues = """
            [{"title":"I work on the front layer","created_at":"2026-12-31T09:00:00Z","closed_at":"2026-12-31T09:00:30Z"},
             {"title":"Take my name off","created_at":"2026-12-31T09:00:00Z","closed_at":"2026-12-31T09:00:50Z"},
             {"title":"Something else","created_at":"2026-12-01T09:00:00Z","closed_at":"2026-12-01T09:01:00Z"}]
            """;

        Assert.Equal(new Answers(2, 40), Readers.ReadAnswers(issues, ["I work on the front layer", "Take my name off"]));
        Assert.Null(Readers.ReadAnswers("[]", []));
        Assert.Null(Readers.ReadAnswers("", []));
    }

    private static void EveryLook(Action<Words, Look> check)
    {
        foreach (var words in Languages)
        {
            foreach (var look in Themes)
            {
                check(words, look);
            }
        }
    }

    private static void AssertDrawing(string svg)
    {
        var root = XDocument.Parse(svg).Root!;
        Assert.DoesNotContain(root.Descendants().Where(part => part.Name.LocalName is "text" or "tspan"), part => part.Value.Contains('{'));
        Assert.DoesNotContain("NaN", svg);
        Assert.DoesNotContain("∞", svg);
    }

    private sealed class FakeSource(Func<Uri, string?> answer) : HttpMessageHandler
    {
        public List<string> HostsWithKey { get; } = [];

        public List<Uri> Addresses { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Addresses.Add(request.RequestUri!);
            if (request.Headers.Authorization is not null)
            {
                HostsWithKey.Add(request.RequestUri!.Host);
            }

            return Task.FromResult(answer(request.RequestUri!) is { } text ? new HttpResponseMessage { Content = new StringContent(text) } : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
