using System.Globalization;
using System.Net;
using System.Text;

namespace Board;

/// <summary>Panoyu çizer. Koyu temada katmanlar ışık, açık temada mürekkep gibi karışır.</summary>
internal static class Paint
{
    private const int Width = 1200, Height = 540, PlateWidth = 236, PlateHeight = 400, Slope = 62, NamesPerPlate = 11;
    private const string Sans = "-apple-system,BlinkMacSystemFont,'Segoe UI','Noto Sans',Helvetica,Arial,sans-serif";
    private const string Mono = "ui-monospace,SFMono-Regular,Menlo,Consolas,monospace";

    /// <summary>Ekibin ortak rengi. Her katman kendi rengini, seçen kişi sayısı oranında ekler. Kimse yoksa renk nötrdür.</summary>
    public static string Mix(Ledger ledger, bool isNight)
    {
        var counts = Ledger.Layers.Select(ledger.Count).ToArray();
        var top = counts.Max();
        if (top == 0)
        {
            return isNight ? "#30363D" : "#D1D9E0";
        }

        // Işıkta çok seçilen katman kanalını açar, mürekkepte kapatır.
        var channels = counts.Select(count => (double)count / top).Select(share => isNight ? 64 + (share * 191) : 255 - (share * 191));
        return "#" + string.Concat(channels.Select(value => ((int)Math.Round(value)).ToString("X2", CultureInfo.InvariantCulture)));
    }

    /// <summary>Panonun SVG metnini üretir.</summary>
    public static string Draw(Ledger ledger, Facts facts, Words words, bool isNight)
    {
        string[] tones = isNight ? ["#ff5a4f", "#3fdc6a", "#5b8cff"] : ["#0089a7", "#c2247d", "#967a00"];
        var (strong, quiet, line) = isNight ? ("#f0f6fc", "#9198a1", "#3d444d") : ("#1f2328", "#59636e", "#d1d9e0");
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Width} {Height}\" width=\"{Width}\" height=\"{Height}\"><style>text{{font-family:{Sans}}}.n{{font-family:{Mono};font-weight:600}}.p{{mix-blend-mode:{(isNight ? "screen" : "multiply")}}}@media(max-width:560px){{.side{{display:none}}.plates{{transform:translate(232px,0)}}}}</style><g class=\"plates\" style=\"isolation:isolate\">");

        // Arkadaki plaka solda ve yukarıda, öndeki sağda ve aşağıda durur; kapaktaki dizilişin aynısı.
        for (var index = Ledger.Layers.Count - 1; index >= 0; index--)
        {
            var layer = Ledger.Layers[index];
            var depth = Ledger.Layers.Count - 1 - index;
            var tone = tones[index];
            svg.Append(CultureInfo.InvariantCulture, $"<g class=\"p\" transform=\"matrix(1,{-(double)Slope / PlateWidth:0.####},0,1,{6 + (depth * 216)},{76 + (depth * 30)})\"><rect width=\"{PlateWidth}\" height=\"{PlateHeight}\" fill=\"{tone}\" fill-opacity=\".1\" stroke=\"{tone}\" stroke-width=\"1.5\"/><text x=\"16\" y=\"36\" font-size=\"22\" font-weight=\"600\" fill=\"{tone}\">{Escape(words.Layers[layer])}</text><text x=\"{PlateWidth - 16}\" y=\"36\" font-size=\"22\" text-anchor=\"end\" fill=\"{tone}\">{words.Number(ledger.Count(layer))}</text>");
            var names = ledger.Newest(layer, NamesPerPlate).Select(guest => guest.Login.Length > 15 ? guest.Login[..14] + "…" : guest.Login).ToList();
            for (var row = 0; row < NamesPerPlate; row++)
            {
                var y = 74 + (row * 29);
                svg.Append(row < names.Count
                    ? $"<text class=\"n\" x=\"16\" y=\"{y}\" font-size=\"20\" fill=\"{tone}\">{Escape(names[row])}</text>"
                    : $"<path d=\"M16 {y - 5}H{PlateWidth - 16}\" stroke=\"{tone}\" stroke-opacity=\".22\"/>");
            }

            if (names.Count == 0)
            {
                svg.Append($"<text class=\"n\" x=\"16\" y=\"74\" font-size=\"20\" fill=\"{tone}\" fill-opacity=\".75\">{Escape(words.Waiting)}</text>");
            }

            svg.Append("</g>");
        }

        var count = ledger.Guests.Count;
        var title = count switch { 0 => words.Nobody, 1 => words.One, _ => words.Many.Replace("{count}", words.Number(count)) };
        var color = Mix(ledger, isNight);
        svg.Append($"</g><g class=\"side\"><rect x=\"748\" y=\"60\" width=\"432\" height=\"132\" rx=\"10\" fill=\"{color}\"/>")
            .Append($"<text x=\"748\" y=\"232\" font-size=\"24\" font-weight=\"600\" fill=\"{strong}\">{Escape(title)}</text>")
            .Append($"<text x=\"748\" y=\"264\" font-size=\"20\" fill=\"{quiet}\">{Escape(count == 0 ? words.NobodyHint : words.ColorHint.Replace("{color}", color))}</text>")
            .Append($"<path d=\"M748 300H1180\" stroke=\"{line}\"/>");
        var rows = new[] { (words.Hours, facts.Hours), (words.Contributions, facts.Contributions) };
        for (var row = 0; row < rows.Length; row++)
        {
            var (text, value) = rows[row];
            var parts = text.Split("{value}");
            svg.Append($"<text x=\"748\" y=\"{346 + (row * 38)}\" font-size=\"21\" fill=\"{quiet}\">{Escape(parts[0])}<tspan font-weight=\"700\" fill=\"{strong}\">{words.Number(value)}</tspan>{Escape(parts[1])}</text>");
        }

        svg.Append($"<text x=\"748\" y=\"422\" font-size=\"21\" fill=\"{quiet}\">{Escape(words.Since)}</text><text x=\"748\" y=\"470\" font-size=\"18\" fill=\"{quiet}\">{Escape(words.AsOf.Replace("{day}", Day(facts.Day, words.Language)))}</text></g></svg>\n");
        return svg.ToString();
    }

    private static string Day(DateOnly day, string language) => day.ToString(language == "tr" ? "dd.MM.yyyy" : "d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Escape(string text) => WebUtility.HtmlEncode(text).Replace("&#39;", "'");
}
