using System.Globalization;
using System.Text;

namespace Board;

/// <summary>Basılacak resmin ışık haritası. Her plakanın satırlarında kare başına `0`–`f` arası bir ışık değeri durur.</summary>
/// <param name="Cell">Bir karenin kenarı, piksel.</param>
/// <param name="Milestones">Resimde yeni bir ayrıntının seçildiği ziyaret sayıları; sonuncusunda resim tamamlanır.</param>
internal sealed record PrintSheet(int Width, int Height, int Cell, IReadOnlyList<int> Milestones, IReadOnlyList<string> Front, IReadOnlyList<string> Middle, IReadOnlyList<string> Back)
{
    /// <summary>Bir plakanın verilen noktadaki ışığı, 0–1 arası.</summary>
    public double Light(int plate, double x, double y)
    {
        var row = (plate switch { 0 => Front, 1 => Middle, _ => Back })[(int)(y / Cell)];
        return Convert.ToInt32(row[(int)(x / Cell)].ToString(), 16) / 15.0;
    }
}

/// <summary>Her ziyaretin bir nokta bastığı resmi çizer. Ziyaretler plakalara sırayla dağılır; nokta arttıkça küçülür ve resim netleşir.</summary>
internal static class PrintPaint
{
    private const int Width = 1200, Height = 600, Edge = 20, Sizes = 14;

    /// <summary>İki boyutta eşit dağılan dizinin adımı. Yeni nokta her zaman en boş yere yakın düşer.</summary>
    private const double Step = 1.32471795724474602596;

    /// <summary>Bir plakaya düşen nokta sayısı. İlk ziyaret arkaya, ikincisi ortaya, üçüncüsü öne basar.</summary>
    public static int CountDots(int visits, int plate) => (visits + plate) / Ledger.Layers.Count;

    /// <summary>Bir noktanın yeri. Üç plaka aynı yere basar; peş peşe üç ziyaret tam renkli bir nokta eder.</summary>
    public static (double X, double Y) Place(int dot, PrintSheet sheet) =>
        (((dot / Step) + .5) % 1 * sheet.Width, ((dot / Step / Step) + .5) % 1 * sheet.Height);

    /// <summary>Resmin SVG metnini üretir.</summary>
    public static string Draw(PrintSheet sheet, Facts facts, Words words, Look look)
    {
        var visits = Math.Min(facts.Visits, sheet.Milestones[^1]);
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Width} {Height}\" width=\"{Width}\" height=\"{Height}\"><style>.ink{{mix-blend-mode:{look.Blend};stroke-linecap:round;fill:none}}.new{{stroke-linecap:round;fill:none;animation:new .9s ease-in-out 8 alternate}}@keyframes new{{from{{opacity:0}}}}@media(max-width:560px){{.side{{display:none}}.sheet{{transform:translate(0,-104px) scale(1.43)}}}}@media(prefers-reduced-motion:reduce){{*{{animation:none!important}}}}</style>")
            .Append(CultureInfo.InvariantCulture, $"<clipPath id=\"c\"><rect width=\"{sheet.Width}\" height=\"{sheet.Height}\" rx=\"10\"/></clipPath><g class=\"sheet\"><g transform=\"translate({Edge} {Edge})\"><g clip-path=\"url(#c)\" style=\"isolation:isolate\"><rect width=\"{sheet.Width}\" height=\"{sheet.Height}\" fill=\"{(look.IsNight ? "#010409" : "#ffffff")}\"/>");

        var plates = Ledger.Layers.Count;
        var fresh = new StringBuilder();
        for (var plate = plates - 1; plate >= 0; plate--)
        {
            AppendPlate(svg, fresh, sheet, plate, CountDots(visits, plate), CountDots(Math.Max(0, visits - facts.NewVisits), plate), look);
        }

        var size = Math.Max(6, Gap(sheet, visits / plates) * .6);
        svg.Append(fresh.Length == 0 ? "" : Look.Invariant($"<g class=\"new\"><path stroke=\"#000\" stroke-width=\"{size + 4:0.#}\" d=\"{fresh}\"/><path stroke=\"#fff\" stroke-width=\"{size:0.#}\" d=\"{fresh}\"/></g>"))
            .Append(CultureInfo.InvariantCulture, $"</g><rect width=\"{sheet.Width}\" height=\"{sheet.Height}\" rx=\"10\" fill=\"none\" stroke=\"{look.Line}\" stroke-width=\"2\"/></g></g><g class=\"side\">");
        AppendSide(svg, sheet, facts, words, look);
        return svg.Append("</g></svg>\n").ToString();
    }

    private static void AppendPlate(StringBuilder svg, StringBuilder fresh, PrintSheet sheet, int plate, int count, int known, Look look)
    {
        // Nokta sayısı arttıkça aralık daralır; noktalar aralığa göre küçülür ve kapladıkları alan aynı kalır.
        var gap = Gap(sheet, count);
        var largest = 1.22 * gap;
        // Plakalar gerçek baskıdaki gibi azıcık kayar; noktanın kenarında renk görünür.
        var shift = (1 - plate) * gap * .12;
        var bySize = new SortedDictionary<int, StringBuilder>();
        for (var dot = 0; dot < count; dot++)
        {
            var (x, y) = Place(dot, sheet);
            var light = sheet.Light(plate, x, y);
            var size = (int)Math.Round(Sizes * Math.Sqrt(look.IsNight ? Math.Pow(light, 1.7) : 1 - Math.Pow(light, .85)));
            var mark = Look.Invariant($"M{x + shift:0.#} {y + (shift * .6):0.#}h.01");
            if (size > 0)
            {
                (bySize.TryGetValue(size, out var path) ? path : bySize[size] = new StringBuilder()).Append(mark);
            }

            fresh.Append(dot >= known ? Look.Invariant($"M{x:0.#} {y:0.#}h.01") : "");
        }

        svg.Append($"<g class=\"ink\" stroke=\"{look.Inks[plate]}\">");
        foreach (var (size, path) in bySize)
        {
            svg.Append(CultureInfo.InvariantCulture, $"<path stroke-width=\"{largest * size / Sizes:0.##}\" d=\"{path}\"/>");
        }

        svg.Append("</g>");
    }

    private static double Gap(PrintSheet sheet, int count) => Math.Sqrt((double)sheet.Width * sheet.Height / Math.Max(1, count));

    private static void AppendSide(StringBuilder svg, PrintSheet sheet, Facts facts, Words words, Look look)
    {
        const int x = 852;
        svg.Append(look.Text(x, 72, words.Number(facts.Visits), 58, look.Strong, 700))
            .Append(look.Text(x, 108, words.Print.Visits, 22))
            .Append(look.Text(x, 138, words.Print.Each, 22));
        var next = sheet.Milestones.TakeWhile(at => facts.Visits >= at).Count();
        for (var row = 0; row < sheet.Milestones.Count; row++)
        {
            var y = 206 + (row * 50);
            var isSeen = row < next;
            var tone = look.Tones[Ledger.Layers.Count - 1 - (row % Ledger.Layers.Count)];
            svg.Append(Look.Slab(x, y - 21, 22, 22, 6, tone, isSeen ? 1 : .12, tone))
                .Append(look.Text(x + 38, y, words.Print.Details[row], 21, isSeen || row == next ? look.Strong : null, row == next ? 700 : 400))
                .Append(look.Text(x + 328, y, words.Number(sheet.Milestones[row]), 19, row == next ? look.Strong : null, anchor: "end"));
        }

        svg.Append(facts.NewVisits == 0 ? "" : look.Sentence(x, 524, words.Print.New, words.Number(facts.NewVisits), 20))
            .Append(look.Text(x, 570, words.Print.Edition.Replace("{value}", words.Number(facts.Edition)).Replace("{day}", words.Day(facts.Day)), 18));
    }
}
