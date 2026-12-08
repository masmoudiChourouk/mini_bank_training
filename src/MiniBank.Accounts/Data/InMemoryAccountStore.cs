using System.Collections.Frozen;
using MiniBank.Accounts.Domain;

namespace MiniBank.Accounts.Data;

/// <summary>
/// Stockage en mémoire des clients et des comptes. Les données sont perdues à chaque redémarrage.
/// </summary>
public sealed class InMemoryAccountStore
{
    private readonly FrozenDictionary<string, Customer> _customers;
    private readonly FrozenDictionary<string, Account> _accounts;

    public InMemoryAccountStore()
    {
        _customers = SeedData.BuildCustomers().ToFrozenDictionary(c => c.Id);
        _accounts = SeedData.BuildAccounts().ToFrozenDictionary(a => a.Id);
    }

    public IEnumerable<Customer> Customers => _customers.Values.OrderBy(c => c.Id);

    public Customer? FindCustomer(string id) => _customers.GetValueOrDefault(id);

    public Account? FindAccount(string id) => _accounts.GetValueOrDefault(id);

    public IEnumerable<Account> AccountsOf(string? customerId) =>
        _accounts.Values
            .Where(a => customerId is null || a.CustomerId == customerId)
            .OrderBy(a => a.Id);
}
