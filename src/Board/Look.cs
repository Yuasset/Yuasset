using System.Globalization;
using System.Net;
using System.Text;

namespace Board;

/// <summary>Bir temanın renkleri ve ortak çizim parçaları. Koyu temada renkler ışık, açık temada mürekkep gibi karışır.</summary>
internal sealed record Look(bool IsNight)
{
    private const string Sans = "-apple-system,BlinkMacSystemFont,'Segoe UI','Noto Sans',Helvetica,Arial,sans-serif";
    private const string Mono = "ui-monospace,SFMono-Regular,Menlo,Consolas,monospace";

    /// <summary>Dosya adında kullanılan tema adı.</summary>
    public string Name => IsNight ? "dark" : "light";

    /// <summary>Önden arkaya üç katmanın rengi. Yazıda da okunacak kadar koyu veya açıktır.</summary>
    public IReadOnlyList<string> Tones => IsNight ? ["#ff5a4f", "#3fdc6a", "#5b8cff"] : ["#0089a7", "#c2247d", "#967a00"];

    /// <summary>Baskı noktalarının rengi; yazıdan daha canlıdır.</summary>
    public IReadOnlyList<string> Inks => IsNight ? ["#ff3c32", "#28e150", "#3c6eff"] : ["#00aacd", "#dc288c", "#f0cd00"];

    /// <summary>Renklerin üst üste gelince nasıl karışacağı.</summary>
    public string Blend => IsNight ? "screen" : "multiply";

    public string Strong => IsNight ? "#f0f6fc" : "#1f2328";

    public string Quiet => IsNight ? "#9198a1" : "#59636e";

    public string Line => IsNight ? "#3d444d" : "#d1d9e0";

    public string Ground => IsNight ? "#151b23" : "#f6f8fa";

    /// <summary>Tek satır yazı.</summary>
    public string Text(double x, double y, string text, double size, string? fill = null, int weight = 400, string anchor = "start", bool isMono = false) =>
        Invariant($"<text x=\"{x:0.##}\" y=\"{y:0.##}\" style=\"font:{weight} {size:0.##}px {(isMono ? Mono : Sans)};fill:{fill ?? Quiet}\" text-anchor=\"{anchor}\">{Escape(text)}</text>");

    /// <summary>İçinde kalın bir değer bulunan yazı. Metindeki `{value}` yerine değer gelir.</summary>
    public string Sentence(double x, double y, string text, string value, double size)
    {
        var parts = text.Split("{value}");
        return Invariant($"<text x=\"{x:0.##}\" y=\"{y:0.##}\" style=\"font:400 {size:0.##}px {Sans};fill:{Quiet}\">{Escape(parts[0])}<tspan style=\"font-weight:700;fill:{Strong}\">{Escape(value)}</tspan>{Escape(parts.Length > 1 ? parts[1] : "")}</text>");
    }

    /// <summary>Kapaktaki plakaların eğimini taşıyan dolu biçim.</summary>
    public static string Slab(double x, double y, double width, double height, double slope, string fill, double opacity = 1, string stroke = "none") =>
        Invariant($"<path d=\"M{x:0.#} {y + slope:0.#}L{x + width:0.#} {y:0.#}V{y + height:0.#}L{x:0.#} {y + height + slope:0.#}Z\" fill=\"{fill}\" fill-opacity=\"{opacity:0.##}\" stroke=\"{stroke}\" stroke-width=\"1.5\"/>");

    /// <summary>Kenarlıklı kart ve başlığı.</summary>
    public string Card(int width, int height, string title, StringBuilder body) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" width=\"{width}\" height=\"{height}\"><rect x=\"1\" y=\"1\" width=\"{width - 2}\" height=\"{height - 2}\" rx=\"16\" fill=\"{Ground}\" stroke=\"{Line}\"/>{Text(32, 56, title, 27, Strong, 700)}{body}</svg>\n";

    /// <summary>Sayıları nokta ayracıyla yazan biçimlendirme; çizim her bilgisayarda aynı çıkar.</summary>
    public static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>Metni çizime güvenle yerleştirir.</summary>
    public static string Escape(string text) => WebUtility.HtmlEncode(text).Replace("&#39;", "'");
}
