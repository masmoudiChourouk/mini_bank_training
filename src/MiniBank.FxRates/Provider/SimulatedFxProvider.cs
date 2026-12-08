using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace MiniBank.FxRates.Provider;

public sealed record FxRate(string From, string To, decimal Rate, DateTimeOffset QuotedAt, string Provider);

public sealed class FxProviderUnavailableException(string message) : Exception(message);

/// <summary>
/// Simule le fournisseur externe de taux de change : il renvoie une réponse JSON
/// dans le format du fournisseur, que l'on désérialise comme on le ferait avec la vraie API.
/// </summary>
public sealed class SimulatedFxProvider(
    IOptions<FxProviderOptions> options,
    ChaosSettings chaos,
    TimeProvider clock,
    ILogger<SimulatedFxProvider> logger)
{
    private static readonly ActivitySource ActivitySource = new("MiniBank.FxRates");

    // Taux de référence contre 1 EUR.
    private static readonly IReadOnlyDictionary<string, decimal> ReferenceRates = new Dictionary<string, decimal>
    {
        ["EUR"] = 1.000000m,
        ["USD"] = 1.085000m,
        ["GBP"] = 0.855000m,
        ["CHF"] = 0.940000m,
        ["TND"] = 3.380000m
    };

    public static IReadOnlyCollection<string> SupportedCurrencies => ReferenceRates.Keys.ToList();

    public static bool IsSupported(string currency) => ReferenceRates.ContainsKey(currency.ToUpperInvariant());

    public async Task<ProviderSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity("fx-provider.fetch-rates");
        var settings = options.Value;
        activity?.SetTag("fx.provider", settings.Name);

        if (string.IsNullOrEmpty(settings.ApiKey))
        {
            logger.LogWarning("No API key configured for FX provider {Provider}", settings.Name);
        }

        await Task.Delay(settings.SimulatedLatencyMs + chaos.ExtraLatencyMs, cancellationToken);

        if (chaos.FailureRate > 0 && Random.Shared.NextDouble() < chaos.FailureRate)
        {
            throw new FxProviderUnavailableException($"Le fournisseur {settings.Name} ne répond pas.");
        }

        var payload = BuildProviderPayload(clock.GetUtcNow());
        return JsonConvert.DeserializeObject<ProviderSnapshot>(payload)
               ?? throw new FxProviderUnavailableException("Réponse du fournisseur illisible.");
    }

    public async Task<FxRate?> GetRateAsync(string from, string to, CancellationToken cancellationToken)
    {
        from = from.ToUpperInvariant();
        to = to.ToUpperInvariant();

        if (!IsSupported(from) || !IsSupported(to))
        {
            return null;
        }

        var snapshot = await GetSnapshotAsync(cancellationToken);
        var rate = Math.Round(snapshot.Rates[to] / snapshot.Rates[from], 6, MidpointRounding.AwayFromZero);

        return new FxRate(from, to, rate, snapshot.Timestamp, options.Value.Name);
    }

    private string BuildProviderPayload(DateTimeOffset now)
    {
        // Légère variation intrajournalière, déterministe à la minute près.
        var drift = 1m + (now.Minute % 10 - 5) / 10_000m;
        var rates = ReferenceRates.ToDictionary(
            r => r.Key,
            r => r.Key == "EUR" ? 1m : Math.Round(r.Value * drift, 6));

        return JsonConvert.SerializeObject(new
        {
            @base = "EUR",
            provider = options.Value.Name,
            timestamp = now.ToString("O", CultureInfo.InvariantCulture),
            rates
        });
    }
}

public sealed class ProviderSnapshot
{
    [JsonProperty("base")]
    public string Base { get; set; } = "EUR";

    [JsonProperty("provider")]
    public string Provider { get; set; } = "";

    [JsonProperty("timestamp")]
    public DateTimeOffset Timestamp { get; set; }

    [JsonProperty("rates")]
    public Dictionary<string, decimal> Rates { get; set; } = [];
}
