using MiniBank.Transfers.Domain;

namespace MiniBank.Transfers.Data;

/// <summary>
/// Stockage en mémoire des virements et des cotations de change.
/// Les données sont perdues à chaque redémarrage.
/// </summary>
public sealed class InMemoryTransferStore
{
    private readonly Lock _gate = new();
    private readonly List<Transfer> _transfers;
    private readonly Dictionary<Guid, Transfer> _transfersById;
    private readonly Dictionary<Guid, FxQuote> _quotesById;

    public InMemoryTransferStore(IConfiguration configuration, TimeProvider clock)
    {
        var count = configuration.GetValue("Seed:TransferCount", DemoHistory.DefaultCount);

        // Historique arrêté à la veille : la journée en cours reste vierge pour le plafond journalier.
        var historyEnd = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);

        _transfers = new List<Transfer>(Math.Max(count, 0));
        _transfersById = new Dictionary<Guid, Transfer>(Math.Max(count, 0));
        _quotesById = new Dictionary<Guid, FxQuote>();

        foreach (var (transfer, quote) in DemoHistory.Generate(count, historyEnd))
        {
            AddUnsafe(transfer, quote);
        }
    }

    public void Add(Transfer transfer, FxQuote? quote)
    {
        lock (_gate)
        {
            AddUnsafe(transfer, quote);
        }
    }

    public (Transfer Transfer, FxQuote? Quote)? Find(Guid id)
    {
        lock (_gate)
        {
            return _transfersById.TryGetValue(id, out var transfer)
                ? (transfer, QuoteOf(transfer))
                : null;
        }
    }

    /// <summary>Total émis par un compte depuis l'instant donné, hors frais.</summary>
    public decimal SumSentSince(string accountId, DateTimeOffset since)
    {
        lock (_gate)
        {
            return _transfers
                .Where(t => t.SourceAccountId == accountId && t.BookedAt >= since)
                .Sum(t => t.Amount);
        }
    }

    /// <summary>Virements émis par un compte, du plus récent au plus ancien.</summary>
    public IReadOnlyList<(Transfer Transfer, FxQuote? Quote)> SentBy(string accountId, int skip, int take)
    {
        lock (_gate)
        {
            return _transfers
                .Where(t => t.SourceAccountId == accountId)
                .OrderByDescending(t => t.BookedAt)
                .Skip(skip)
                .Take(take)
                .Select(t => (t, QuoteOf(t)))
                .ToList();
        }
    }

    private void AddUnsafe(Transfer transfer, FxQuote? quote)
    {
        if (quote is not null)
        {
            _quotesById[quote.Id] = quote;
        }

        _transfers.Add(transfer);
        _transfersById[transfer.Id] = transfer;
    }

    private FxQuote? QuoteOf(Transfer transfer) =>
        transfer.FxQuoteId is { } quoteId ? _quotesById.GetValueOrDefault(quoteId) : null;
}
