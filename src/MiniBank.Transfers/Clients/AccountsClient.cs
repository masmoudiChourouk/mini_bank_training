using System.Net;

namespace MiniBank.Transfers.Clients;

public sealed record AccountInfo(string Id, string CustomerId, string Currency, decimal Balance);

public enum AccountOperationStatus
{
    Done,
    InsufficientFunds,
    NotFound
}

public interface IAccountsClient
{
    Task<AccountInfo?> GetAsync(string accountId, CancellationToken cancellationToken);

    Task<AccountOperationStatus> DebitAsync(string accountId, decimal amount, string label, string reference, CancellationToken cancellationToken);

    Task<AccountOperationStatus> CreditAsync(string accountId, decimal amount, string label, string reference, CancellationToken cancellationToken);
}

public sealed class AccountsClient(HttpClient http) : IAccountsClient
{
    public async Task<AccountInfo?> GetAsync(string accountId, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync($"api/accounts/{Uri.EscapeDataString(accountId)}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AccountInfo>(cancellationToken);
    }

    public Task<AccountOperationStatus> DebitAsync(string accountId, decimal amount, string label, string reference, CancellationToken cancellationToken) =>
        PostOperationAsync(accountId, "debit", amount, label, reference, cancellationToken);

    public Task<AccountOperationStatus> CreditAsync(string accountId, decimal amount, string label, string reference, CancellationToken cancellationToken) =>
        PostOperationAsync(accountId, "credit", amount, label, reference, cancellationToken);

    private async Task<AccountOperationStatus> PostOperationAsync(
        string accountId, string operation, decimal amount, string label, string reference, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(
            $"api/accounts/{Uri.EscapeDataString(accountId)}/{operation}",
            new { amount, label, reference },
            cancellationToken);

        return response.StatusCode switch
        {
            HttpStatusCode.NotFound => AccountOperationStatus.NotFound,
            HttpStatusCode.Conflict => AccountOperationStatus.InsufficientFunds,
            _ when response.IsSuccessStatusCode => AccountOperationStatus.Done,
            _ => throw new HttpRequestException($"Accounts a répondu {(int)response.StatusCode} à l'opération {operation}.")
        };
    }
}
