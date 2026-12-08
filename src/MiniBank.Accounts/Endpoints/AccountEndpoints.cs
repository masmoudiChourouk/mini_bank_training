using MiniBank.Accounts.Data;
using MiniBank.Accounts.Domain;

namespace MiniBank.Accounts.Endpoints;

public sealed record AccountDto(string Id, string CustomerId, string Iban, string Currency, decimal Balance, DateOnly OpenedOn)
{
    public static AccountDto From(Account account) =>
        new(account.Id, account.CustomerId, account.Iban, account.Currency, account.Balance, account.OpenedOn);
}

public sealed record StatementLineDto(DateTimeOffset BookedAt, string Label, decimal Amount, string Reference);

public sealed record StatementDto(string AccountId, decimal Balance, IReadOnlyList<StatementLineDto> Lines);

public sealed record AccountOperationRequest(decimal Amount, string Label, string Reference);

public static class AccountEndpoints
{
    private const int StatementSize = 50;

    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/accounts");

        group.MapGet("/", (string? customerId, InMemoryAccountStore store) =>
            store.AccountsOf(customerId).Select(AccountDto.From));

        group.MapGet("/{id}", (string id, InMemoryAccountStore store) =>
            store.FindAccount(id) is { } account
                ? Results.Ok(AccountDto.From(account))
                : AccountNotFound());

        group.MapGet("/{id}/statement", (string id, InMemoryAccountStore store) =>
        {
            if (store.FindAccount(id) is not { } account)
            {
                return AccountNotFound();
            }

            var lines = account.LatestMovements(StatementSize)
                .Select(m => new StatementLineDto(m.BookedAt, m.Label, m.Amount, m.Reference))
                .ToList();

            return Results.Ok(new StatementDto(account.Id, account.Balance, lines));
        });

        // Opérations internes, appelées par le service Transfers (non exposées par la gateway).
        group.MapPost("/{id}/debit", (string id, AccountOperationRequest request, InMemoryAccountStore store, TimeProvider clock) =>
        {
            if (request.Amount <= 0)
            {
                return InvalidAmount();
            }

            if (store.FindAccount(id) is not { } account)
            {
                return AccountNotFound();
            }

            return account.TryDebit(request.Amount, request.Label, request.Reference, clock.GetUtcNow())
                ? Results.Ok(AccountDto.From(account))
                : Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Solde insuffisant");
        });

        group.MapPost("/{id}/credit", (string id, AccountOperationRequest request, InMemoryAccountStore store, TimeProvider clock) =>
        {
            if (request.Amount <= 0)
            {
                return InvalidAmount();
            }

            if (store.FindAccount(id) is not { } account)
            {
                return AccountNotFound();
            }

            account.Credit(request.Amount, request.Label, request.Reference, clock.GetUtcNow());
            return Results.Ok(AccountDto.From(account));
        });

        return app;
    }

    private static IResult AccountNotFound() =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Compte introuvable");

    private static IResult InvalidAmount() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Le montant doit être strictement positif");
}
