namespace Board;

/// <summary>Panoya adını yazdıran ziyaretçi: hesabı, seçtiği katman ve geldiği gün.</summary>
internal sealed record Guest(string Login, string Layer, DateOnly Since);

/// <summary>Panonun defteri. Her hesap bir kez yer alır; katmanını değiştirebilir veya adını sildirebilir.</summary>
internal sealed class Ledger
{
    /// <summary>Önden arkaya üç katman. Kayıtlarda ve dosya adlarında bu sözcükler kullanılır.</summary>
    public static readonly IReadOnlyList<string> Layers = ["front", "middle", "back"];

    private readonly List<Guest> _guests;

    /// <summary>Defteri açar. Kayıtlar eskiden yeniye sıralı olmalıdır; bilinmeyen katman varsa hata verir.</summary>
    public Ledger(IEnumerable<Guest> guests)
    {
        _guests = [.. guests];
        if (_guests.Find(guest => !Layers.Contains(guest.Layer)) is { } wrong)
        {
            throw new InvalidDataException($"guests.json names an unknown layer: {wrong.Layer}");
        }
    }

    /// <summary>Bütün ziyaretçiler, eskiden yeniye.</summary>
    public IReadOnlyList<Guest> Guests => _guests;

    /// <summary>Bir katmanı seçen kişi sayısı.</summary>
    public int Count(string layer) => _guests.Count(guest => guest.Layer == layer);

    /// <summary>Bir katmandaki en yeni adlar, yeniden eskiye.</summary>
    public IEnumerable<Guest> Newest(string layer, int limit) => _guests.Where(guest => guest.Layer == layer).Reverse().Take(limit);

    /// <summary>Ziyaretçiyi katmana yazar. Zaten o katmandaysa bir şey değişmez; başka katmandaysa oraya taşınır.</summary>
    public (Guest Guest, bool IsChanged) Join(string login, string layer, DateOnly day)
    {
        if (Find(login) is { } known)
        {
            if (known.Layer == layer)
            {
                return (known, false);
            }

            _guests.Remove(known);
        }

        var guest = new Guest(login, layer, day);
        _guests.Add(guest);
        return (guest, true);
    }

    /// <summary>Ziyaretçinin adını siler. Kayıtlı değilse yanlış döner.</summary>
    public bool Leave(string login) => Find(login) is { } guest && _guests.Remove(guest);

    private Guest? Find(string login) => _guests.Find(guest => string.Equals(guest.Login, login, StringComparison.OrdinalIgnoreCase));
}
