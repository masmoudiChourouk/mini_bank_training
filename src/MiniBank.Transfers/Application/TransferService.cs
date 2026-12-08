using MiniBank.Transfers.Clients;
using MiniBank.Transfers.Data;
using MiniBank.Transfers.Diagnostics;
using MiniBank.Transfers.Domain;

namespace MiniBank.Transfers.Application;

public sealed class TransferService(
    InMemoryTransferStore store,
    IAccountsClient accounts,
    IFxRatesClient fxRates,
    TimeProvider clock,
    TransfersMetrics metrics,
    ILogger<TransferService> logger)
{
    /// <summary>Plafond des virements émis par un compte sur une journée calendaire (UTC), hors frais.</summary>
    public const decimal DailyLimit = 10_000m;

    public async Task<TransferResult> CreateAsync(CreateTransferRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0)
        {
            return Reject(TransferError.InvalidAmount);
        }

        if (string.Equals(request.SourceAccountId, request.TargetAccountId, StringComparison.OrdinalIgnoreCase))
        {
            return Reject(TransferError.SameAccount);
        }

        var source = await accounts.GetAsync(request.SourceAccountId, cancellationToken);
        if (source is null)
        {
            return Reject(TransferError.SourceAccountNotFound);
        }

        var target = await accounts.GetAsync(request.TargetAccountId, cancellationToken);
        if (target is null)
        {
            return Reject(TransferError.TargetAccountNotFound);
        }

        var now = clock.GetUtcNow();
        var startOfDay = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var sentToday = store.SumSentSince(source.Id, startOfDay);

        if (sentToday + request.Amount > DailyLimit)
        {
            return Reject(TransferError.DailyLimitExceeded);
        }

        var crossCurrency = source.Currency != target.Currency;
        FxQuote? quote = null;
        var credited = request.Amount;

        if (crossCurrency)
        {
            var lookup = await fxRates.GetRateAsync(source.Currency, target.Currency, cancellationToken);
            switch (lookup.Status)
            {
                case FxLookupStatus.UnsupportedPair:
                    return Reject(TransferError.UnsupportedCurrency);
                case FxLookupStatus.ProviderUnavailable:
                    return Reject(TransferError.FxProviderUnavailable);
            }

            var rate = lookup.Quote!;
            quote = new FxQuote
            {
                Id = Guid.CreateVersion7(),
                FromCurrency = rate.From,
                ToCurrency = rate.To,
                Rate = rate.Rate,
                QuotedAt = rate.QuotedAt,
                Provider = rate.Provider
            };
            credited = Math.Round(request.Amount * rate.Rate, 2, MidpointRounding.AwayFromZero);
        }

        var fee = TransferFeeCalculator.Compute(request.Amount, crossCurrency);
        var transferId = Guid.CreateVersion7();
        var reference = string.IsNullOrWhiteSpace(request.Reference) ? $"VIR-{transferId:N}"[..16] : request.Reference.Trim();

        var debit = await accounts.DebitAsync(source.Id, request.Amount + fee, $"Virement vers {target.Id}", reference, cancellationToken);
        if (debit == AccountOperationStatus.InsufficientFunds)
        {
            return Reject(TransferError.InsufficientFunds);
        }

        await accounts.CreditAsync(target.Id, credited, $"Virement de {source.Id}", reference, cancellationToken);

        var transfer = new Transfer
        {
            Id = transferId,
            SourceAccountId = source.Id,
            TargetAccountId = target.Id,
            Amount = request.Amount,
            SourceCurrency = source.Currency,
            TargetCurrency = target.Currency,
            CreditedAmount = credited,
            Fee = fee,
            Reference = reference,
            BookedAt = now,
            FxQuoteId = quote?.Id
        };

        store.Add(transfer, quote);

        metrics.TransferCreated(source.Currency, crossCurrency, request.Amount);
        logger.LogInformation(
            "Transfer {TransferId} booked: {Amount} {Currency} from {Source} to {Target}, fee {Fee}",
            transfer.Id, transfer.Amount, transfer.SourceCurrency, transfer.SourceAccountId, transfer.TargetAccountId, transfer.Fee);

        return TransferResult.Success(TransferDto.From(transfer, quote));
    }

    public TransferDto? Get(Guid id) =>
        store.Find(id) is (var transfer, var quote) ? TransferDto.From(transfer, quote) : null;

    /// <summary>Virements émis par un compte, du plus récent au plus ancien.</summary>
    public TransferHistoryPage GetHistory(string accountId, int page, int pageSize)
    {
        var rows = store.SentBy(accountId, skip: (page - 1) * pageSize, take: pageSize + 1);

        var items = rows
            .Take(pageSize)
            .Select(row => TransferDto.From(row.Transfer, row.Quote))
            .ToList();

        return new TransferHistoryPage(accountId, page, pageSize, rows.Count > pageSize, items);
    }

    private TransferResult Reject(TransferError error)
    {
        metrics.TransferRejected(error.ToString());
        return TransferResult.Failure(error);
    }
}
