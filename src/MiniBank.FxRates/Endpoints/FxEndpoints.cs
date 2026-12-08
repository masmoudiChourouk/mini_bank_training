using MiniBank.FxRates.Provider;

namespace MiniBank.FxRates.Endpoints;

public sealed record ChaosRequest(int ExtraLatencyMs, double FailureRate);

public sealed record ChaosStatus(int ExtraLatencyMs, double FailureRate);

public static class FxEndpoints
{
    public static IEndpointRouteBuilder MapFxEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/fx");

        group.MapGet("/currencies", () => SimulatedFxProvider.SupportedCurrencies);

        group.MapGet("/rates", async (SimulatedFxProvider provider, CancellationToken ct) =>
        {
            try
            {
                var snapshot = await provider.GetSnapshotAsync(ct);
                return Results.Ok(new { snapshot.Base, snapshot.Provider, snapshot.Timestamp, snapshot.Rates });
            }
            catch (FxProviderUnavailableException ex)
            {
                return ProviderUnavailable(ex);
            }
        });

        group.MapGet("/rates/{from}/{to}", async (string from, string to, SimulatedFxProvider provider, CancellationToken ct) =>
        {
            try
            {
                return await provider.GetRateAsync(from, to, ct) is { } rate
                    ? Results.Ok(rate)
                    : Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Paire de devises non supportée",
                        detail: $"{from.ToUpperInvariant()}/{to.ToUpperInvariant()}");
            }
            catch (FxProviderUnavailableException ex)
            {
                return ProviderUnavailable(ex);
            }
        });

        return app;
    }

    /// <summary>
    /// Pilotage des pannes simulées (scripts/chaos.py). Non exposé par la gateway.
    /// </summary>
    public static IEndpointRouteBuilder MapChaosEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/admin/chaos");

        group.MapGet("/", (ChaosSettings chaos) => new ChaosStatus(chaos.ExtraLatencyMs, chaos.FailureRate));

        group.MapPost("/", (ChaosRequest request, ChaosSettings chaos, ILogger<ChaosSettings> logger) =>
        {
            chaos.Apply(request.ExtraLatencyMs, request.FailureRate);
            logger.LogWarning("Chaos enabled: +{ExtraLatencyMs} ms, failure rate {FailureRate:P0}",
                chaos.ExtraLatencyMs, chaos.FailureRate);
            return new ChaosStatus(chaos.ExtraLatencyMs, chaos.FailureRate);
        });

        group.MapDelete("/", (ChaosSettings chaos, ILogger<ChaosSettings> logger) =>
        {
            chaos.Reset();
            logger.LogInformation("Chaos disabled");
            return new ChaosStatus(0, 0);
        });

        return app;
    }

    private static IResult ProviderUnavailable(FxProviderUnavailableException ex) =>
        Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Fournisseur de taux indisponible", detail: ex.Message);
}
