using MiniBank.Transfers.Application;

namespace MiniBank.Transfers.Endpoints;

public static class TransferEndpoints
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapTransferEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/transfers");

        group.MapPost("/", async (CreateTransferRequest request, TransferService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(request, ct);

            return result.Transfer is { } transfer
                ? Results.Created($"/api/transfers/{transfer.Id}", transfer)
                : ToProblem(result.Error!.Value);
        });

        group.MapGet("/{id:guid}", (Guid id, TransferService service) =>
            service.Get(id) is { } transfer
                ? Results.Ok(transfer)
                : Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Virement introuvable"));

        group.MapGet("/", (string? accountId, int? page, int? pageSize, TransferService service) =>
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Le paramètre accountId est obligatoire");
            }

            var safePage = Math.Max(page ?? 1, 1);
            var safePageSize = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);

            return Results.Ok(service.GetHistory(accountId, safePage, safePageSize));
        });

        return app;
    }

    private static IResult ToProblem(TransferError error) => error switch
    {
        TransferError.InvalidAmount => Problem(StatusCodes.Status400BadRequest, "Le montant doit être strictement positif"),
        TransferError.SameAccount => Problem(StatusCodes.Status400BadRequest, "Les comptes source et cible doivent être différents"),
        TransferError.SourceAccountNotFound => Problem(StatusCodes.Status404NotFound, "Compte source introuvable"),
        TransferError.TargetAccountNotFound => Problem(StatusCodes.Status404NotFound, "Compte cible introuvable"),
        TransferError.InsufficientFunds => Problem(StatusCodes.Status409Conflict, "Solde insuffisant"),
        TransferError.DailyLimitExceeded => Problem(StatusCodes.Status422UnprocessableEntity, "Plafond journalier dépassé"),
        TransferError.UnsupportedCurrency => Problem(StatusCodes.Status422UnprocessableEntity, "Devise non supportée"),
        TransferError.FxProviderUnavailable => Problem(StatusCodes.Status503ServiceUnavailable, "Service de change indisponible"),
        _ => Problem(StatusCodes.Status500InternalServerError, "Erreur inattendue")
    };

    private static IResult Problem(int statusCode, string title) =>
        Results.Problem(statusCode: statusCode, title: title);
}
