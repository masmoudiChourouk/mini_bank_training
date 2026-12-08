using System.Net;
using Polly;

namespace MiniBank.Transfers.Clients;

public sealed record FxRateQuote(string From, string To, decimal Rate, DateTimeOffset QuotedAt, string Provider);

public enum FxLookupStatus
{
    Found,
    UnsupportedPair,
    ProviderUnavailable
}

public sealed record FxLookup(FxLookupStatus Status, FxRateQuote? Quote = null);

public interface IFxRatesClient
{
    Task<FxLookup> GetRateAsync(string from, string to, CancellationToken cancellationToken);
}

public sealed class FxRatesClient(HttpClient http, ILogger<FxRatesClient> logger) : IFxRatesClient
{
    public async Task<FxLookup> GetRateAsync(string from, string to, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync($"api/fx/rates/{from}/{to}", cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new FxLookup(FxLookupStatus.UnsupportedPair);
            }

            response.EnsureSuccessStatusCode();
            var quote = await response.Content.ReadFromJsonAsync<FxRateQuote>(cancellationToken);
            return quote is null
                ? new FxLookup(FxLookupStatus.ProviderUnavailable)
                : new FxLookup(FxLookupStatus.Found, quote);
        }
        catch (Exception ex) when (ex is HttpRequestException or ExecutionRejectedException
                                   || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "FX rate lookup {From}/{To} failed", from, to);
            return new FxLookup(FxLookupStatus.ProviderUnavailable);
        }
    }
}
