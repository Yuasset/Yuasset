using System.Globalization;
using System.Text;

namespace Board;

/// <summary>Ziyaretçi adlarının basıldığı üç plakayı ve ekibin ortak rengini çizer.</summary>
internal static class Paint
{
    private const int Width = 1200, Height = 540, PlateWidth = 236, PlateHeight = 400, Slope = 62, NamesPerPlate = 11, LongestName = 15;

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

    /// <summary>Uzun hesap adını plakaya sığacak kadar kısaltır.</summary>
    public static string Shorten(string login) => login.Length > LongestName ? login[..(LongestName - 1)] + "…" : login;

    /// <summary>Panonun SVG metnini üretir.</summary>
    public static string Draw(Ledger ledger, Words words, Look look)
    {
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Width} {Height}\" width=\"{Width}\" height=\"{Height}\"><style>.p{{mix-blend-mode:{look.Blend}}}@media(max-width:560px){{.side{{display:none}}.plates{{transform:translate(232px,0)}}}}</style><g class=\"plates\" style=\"isolation:isolate\">");

        // Arkadaki plaka solda ve yukarıda, öndeki sağda ve aşağıda durur; kapaktaki dizilişin aynısı.
        for (var index = Ledger.Layers.Count - 1; index >= 0; index--)
        {
            var layer = Ledger.Layers[index];
            var depth = Ledger.Layers.Count - 1 - index;
            var tone = look.Tones[index];
            svg.Append(CultureInfo.InvariantCulture, $"<g class=\"p\" transform=\"matrix(1,{-(double)Slope / PlateWidth:0.####},0,1,{6 + (depth * 216)},{76 + (depth * 30)})\"><rect width=\"{PlateWidth}\" height=\"{PlateHeight}\" fill=\"{tone}\" fill-opacity=\".1\" stroke=\"{tone}\" stroke-width=\"1.5\"/>")
                .Append(look.Text(16, 36, words.Layers[layer], 22, tone, 600))
                .Append(look.Text(PlateWidth - 16, 36, words.Number(ledger.Count(layer)), 22, tone, 400, "end"));
            var names = ledger.Newest(layer, NamesPerPlate).Select(guest => Shorten(guest.Login)).ToList();
            for (var row = 0; row < NamesPerPlate; row++)
            {
                var y = 74 + (row * 29);
                svg.Append(row < names.Count
                    ? look.Text(16, y, names[row], 20, tone, 600, isMono: true)
                    : $"<path d=\"M16 {y - 5}H{PlateWidth - 16}\" stroke=\"{tone}\" stroke-opacity=\".22\"/>");
            }

            svg.Append(names.Count == 0 ? look.Text(16, 74, words.Board.Waiting, 20, tone, 400, isMono: true) : "").Append("</g>");
        }

        var count = ledger.Guests.Count;
        var title = count switch { 0 => words.Board.Nobody, 1 => words.Board.One, _ => words.Board.Many.Replace("{count}", words.Number(count)) };
        var color = Mix(ledger, look.IsNight);
        return svg.Append($"</g><g class=\"side\"><rect x=\"748\" y=\"120\" width=\"432\" height=\"190\" rx=\"10\" fill=\"{color}\"/>")
            .Append(look.Text(748, 358, title, 26, look.Strong, 700))
            .Append(look.Text(748, 394, count == 0 ? words.Board.NobodyHint : words.Board.Color.Replace("{color}", color), 21))
            .Append("</g></svg>\n")
            .ToString();
    }
}
