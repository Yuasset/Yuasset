namespace Board;

/// <summary>Danışma masası: isteği okur, deftere işler ve ziyaretçiye kendi dilinde cevap yazar.</summary>
internal static class Desk
{
    /// <summary>Cevap metnini döndürür. İstek panoyla ilgili değilse veya hesap adı geçersizse defteri değiştirmeden boş döner.</summary>
    public static string? Answer(Request request, Ledger ledger, IEnumerable<Words> languages)
    {
        if (!request.HasValidLogin)
        {
            return null;
        }

        foreach (var words in languages)
        {
            foreach (var (layer, command) in words.Join)
            {
                if (request.Asks(command))
                {
                    var (_, isChanged) = ledger.Join(request.Login, layer, request.Day);
                    return (isChanged ? words.Reply.Joined : words.Reply.Same)
                        .Replace("{layer}", words.Layers[layer])
                        .Replace("{color}", Paint.Mix(ledger, isNight: true));
                }
            }

            if (request.Asks(words.Leave))
            {
                return ledger.Leave(request.Login) ? words.Reply.Left : words.Reply.Unknown;
            }
        }

        return null;
    }
}
