using System.Net;
using System.Text.Json;
using System.Xml.Linq;

namespace Board.Tests;

public sealed class BoardTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly Facts Numbers = new(14491, 554, Today);
    private static readonly List<Words> Languages = [.. new[] { "en", "tr" }.Select(name => JsonSerializer.Deserialize<Words>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "files", $"{name}.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!)];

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
    public void Board_is_valid_in_every_language_and_theme(int front, int middle, int back)
    {
        foreach (var words in Languages)
        {
            foreach (var isNight in new[] { true, false })
            {
                var board = Paint.Draw(CreateLedger(front, middle, back), Numbers, words, isNight);

                XDocument.Parse(board);
                Assert.DoesNotMatch(@">[^<]*\{\w+\}[^<]*<", board);
                Assert.Contains(words.Language == "tr" ? "14.491" : "14,491", board);
            }
        }
    }

    [Fact]
    public void Newest_names_come_first_and_long_names_are_cut()
    {
        var ledger = CreateLedger(front: 20);
        ledger.Join("a-very-long-account-name", "front", Today);
        var board = Paint.Draw(ledger, Numbers, Languages[0], isNight: true);

        Assert.Contains("a-very-long-ac…", board);
        Assert.Contains("front-guest-19", board);
        Assert.DoesNotContain(">front-guest-0<", board);
    }

    [Fact]
    public void Page_changes_only_between_the_marks()
    {
        const string page = "before\n<!-- guests -->\nold\n<!-- /guests -->\nafter\n";
        var written = PageText.Write(page, PageText.Describe(CreateLedger(front: 7), Languages[0]));

        Assert.StartsWith("before\n<!-- guests -->\nNewest names: [@front-guest-6](https://github.com/front-guest-6)", written);
        Assert.EndsWith("\n<!-- /guests -->\nafter\n", written);
        Assert.DoesNotContain("old", written);
        Assert.Throws<InvalidDataException>(() => PageText.Write("nothing here", "text"));
    }

    [Theory]
    [InlineData("<text>14,502 hrs 3 mins</text>", "<h2>\n 561 contributions\n in the last year</h2>", 14502, 561, true)]
    [InlineData("<text>14,491 hrs 25 mins</text>", "<h2>554 contributions in the last year</h2>", 14491, 554, false)]
    [InlineData("changed format", null, 14491, 554, false)]
    public async Task Numbers_refresh_but_never_disappear(string badge, string? page, int hours, int contributions, bool isNewDay)
    {
        using var client = new HttpClient(new FakeSource(badge, page));
        var fresh = await Numbers.RefreshAsync(client, Today.AddDays(1));

        Assert.Equal((hours, contributions, isNewDay ? Today.AddDays(1) : Today), (fresh.Hours, fresh.Contributions, fresh.Day));
    }

    private sealed class FakeSource(string badge, string? page) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var text = request.RequestUri!.Host == "wakatime.com" ? badge : page;
            return Task.FromResult(text is null ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : new HttpResponseMessage { Content = new StringContent(text) });
        }
    }
}
