namespace Board;

/// <summary>Son 12 ayın katkı özeti. Ay anahtarı `2026-12` biçimindedir; hafta pazartesiyle başlar.</summary>
internal sealed record Calendar(int Total, IReadOnlyDictionary<string, int> Months, IReadOnlyList<int> Weekdays, DateOnly BestDay, int Best);

/// <summary>Bir deponun dillere göre satır sayısı ve sayımın yapıldığı son gönderim zamanı.</summary>
internal sealed record RepoCode(string Pushed, IReadOnlyDictionary<string, int> Lines);

/// <summary>Panonun cevap hızı: kaç ziyaretçiye, ortalama kaç saniyede.</summary>
internal sealed record Answers(int Count, int Seconds);

/// <summary>Editörde geçen süre ve hangi aralığın toplamı olduğu.</summary>
internal sealed record Coding(int Hours, string Range);

/// <summary>Sayfaya bağlanan dış hesaplar. Yalnız herkese açık kimlikler durur; anahtar yazılmaz.</summary>
internal sealed record Accounts(string WakaTime);

/// <summary>Sayfada yazan bütün ölçümler.</summary>
/// <param name="Visits">Sayacın gösterdiği ziyaret; programın kendi okumaları düşülmüştür.</param>
/// <param name="NewVisits">Bir önceki baskıdan sonra gelen ziyaret.</param>
/// <param name="OwnReads">Programın sayacı okuduğu kez; her okuma sayacı bir artırdığı için tutulur.</param>
/// <param name="Edition">Baskı numarası. Ölçümlerden biri değiştikçe artar.</param>
internal sealed record Facts(int Visits, int NewVisits, int OwnReads, Calendar Calendar, IReadOnlyDictionary<string, RepoCode> Code, Answers Answers, Coding? Coding, DateOnly Day, int Edition)
{
    /// <summary>Bütün depoların dillere göre toplam satırı, çoktan aza.</summary>
    public IReadOnlyList<KeyValuePair<string, int>> Languages => [.. Code.Values
        .SelectMany(repo => repo.Lines)
        .GroupBy(line => line.Key, line => line.Value)
        .Select(group => KeyValuePair.Create(group.Key, group.Sum()))
        .OrderByDescending(line => line.Value).ThenBy(line => line.Key, StringComparer.Ordinal)];

    /// <summary>İçinde sayılabilir kod bulunan depo sayısı.</summary>
    public int CodeRepos => Code.Values.Count(repo => repo.Lines.Count > 0);
}
