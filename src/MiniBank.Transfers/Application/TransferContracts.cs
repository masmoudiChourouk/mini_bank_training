using MiniBank.Transfers.Domain;

namespace MiniBank.Transfers.Application;

public sealed record CreateTransferRequest(string SourceAccountId, string TargetAccountId, decimal Amount, string? Reference);

public sealed record FxQuoteDto(string From, string To, decimal Rate, DateTimeOffset QuotedAt, string Provider);

public sealed record TransferDto(
    Guid Id,
    string SourceAccountId,
    string TargetAccountId,
    decimal Amount,
    string SourceCurrency,
    decimal Fee,
    decimal CreditedAmount,
    string TargetCurrency,
    string Reference,
    DateTimeOffset BookedAt,
    FxQuoteDto? FxQuote)
{
    public static TransferDto From(Transfer transfer, FxQuote? quote) => new(
        transfer.Id,
        transfer.SourceAccountId,
        transfer.TargetAccountId,
        transfer.Amount,
        transfer.SourceCurrency,
        transfer.Fee,
        transfer.CreditedAmount,
        transfer.TargetCurrency,
        transfer.Reference,
        transfer.BookedAt,
        quote is null ? null : new FxQuoteDto(quote.FromCurrency, quote.ToCurrency, quote.Rate, quote.QuotedAt, quote.Provider));
}

public sealed record TransferHistoryPage(string AccountId, int Page, int PageSize, bool HasMore, IReadOnlyList<TransferDto> Items);

public enum TransferError
{
    InvalidAmount,
    SameAccount,
    SourceAccountNotFound,
    TargetAccountNotFound,
    DailyLimitExceeded,
    UnsupportedCurrency,
    FxProviderUnavailable,
    InsufficientFunds
}

public sealed record TransferResult(TransferDto? Transfer, TransferError? Error)
{
    public static TransferResult Success(TransferDto transfer) => new(transfer, null);

    public static TransferResult Failure(TransferError error) => new(null, error);
}
