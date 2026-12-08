using MiniBank.Transfers.Domain;

namespace MiniBank.Transfers.Data;

/// <summary>
/// Historique de virements de démonstration, déterministe : même graine,
/// mêmes identifiants, mêmes montants à chaque démarrage.
/// </summary>
public static class DemoHistory
{
    public const int DefaultCount = 50_000;

    private const int RandomSeed = 20251;
    private const int HistoryDays = 365;

    private static readonly IReadOnlyDictionary<string, decimal> RatesAgainstEur = new Dictionary<string, decimal>
    {
        ["EUR"] = 1.000000m, ["USD"] = 1.085000m, ["GBP"] = 0.855000m, ["CHF"] = 0.940000m, ["TND"] = 3.380000m
    };

    private static readonly string[] References =
    [
        "Loyer", "Facture", "Remboursement", "Salaire", "Prestation", "Fournisseur", "Épargne", "Cotisation"
    ];

    public static IEnumerable<(Transfer Transfer, FxQuote? Quote)> Generate(int count, DateTimeOffset historyEnd)
    {
        var random = new Random(RandomSeed);

        for (var i = 1; i <= count; i++)
        {
            // Seuls les comptes dans une devise cotée ont un historique de virements.
            var sourceIndex = NextQuotedAccount(random);
            int targetIndex;
            do
            {
                targetIndex = NextQuotedAccount(random);
            } while (targetIndex == sourceIndex);

            var sourceCurrency = AccountCatalog.CurrencyFor(sourceIndex);
            var targetCurrency = AccountCatalog.CurrencyFor(targetIndex);
            var bookedAt = historyEnd
                .AddDays(-random.Next(1, HistoryDays + 1))
                .AddSeconds(random.Next(0, 86_400));
            var amount = random.Next(10_00, 2_000_00) / 100m;
            var reference = $"{References[random.Next(References.Length)]} {random.Next(1000, 9999)}";

            var crossCurrency = sourceCurrency != targetCurrency;
            FxQuote? quote = null;
            var credited = amount;

            if (crossCurrency)
            {
                quote = new FxQuote
                {
                    Id = DeterministicId(i, kind: 2),
                    FromCurrency = sourceCurrency,
                    ToCurrency = targetCurrency,
                    Rate = Math.Round(RatesAgainstEur[targetCurrency] / RatesAgainstEur[sourceCurrency], 6, MidpointRounding.AwayFromZero),
                    QuotedAt = bookedAt.AddSeconds(-2),
                    Provider = "FxNova"
                };
                credited = Math.Round(amount * quote.Rate, 2, MidpointRounding.AwayFromZero);
            }

            var transfer = new Transfer
            {
                Id = DeterministicId(i, kind: 1),
                SourceAccountId = AccountCatalog.AccountId(sourceIndex),
                TargetAccountId = AccountCatalog.AccountId(targetIndex),
                Amount = amount,
                SourceCurrency = sourceCurrency,
                TargetCurrency = targetCurrency,
                CreditedAmount = credited,
                Fee = TransferFeeCalculator.Compute(amount, crossCurrency),
                Reference = reference,
                BookedAt = bookedAt,
                FxQuoteId = quote?.Id
            };

            yield return (transfer, quote);
        }
    }

    private static int NextQuotedAccount(Random random)
    {
        int index;
        do
        {
            index = random.Next(1, AccountCatalog.AccountCount + 1);
        } while (!RatesAgainstEur.ContainsKey(AccountCatalog.CurrencyFor(index)));

        return index;
    }

    private static Guid DeterministicId(int index, byte kind) =>
        new(index, 0, 0, 0, 0, 0, 0, 0, 0, 0, kind);
}
