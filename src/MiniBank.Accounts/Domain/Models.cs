namespace MiniBank.Accounts.Domain;

public enum CustomerSegment
{
    Particulier,
    Professionnel
}

public sealed record Customer(string Id, string FullName, CustomerSegment Segment, string City);

public sealed record Movement(DateTimeOffset BookedAt, string Label, decimal Amount, string Reference);

/// <summary>
/// Compte bancaire. Le solde et les mouvements sont protégés par un verrou :
/// plusieurs virements peuvent viser le même compte en parallèle.
/// </summary>
public sealed class Account(string id, string customerId, string iban, string currency, decimal balance, DateOnly openedOn)
{
    private readonly Lock _sync = new();
    private readonly List<Movement> _movements = [];

    public string Id { get; } = id;
    public string CustomerId { get; } = customerId;
    public string Iban { get; } = iban;
    public string Currency { get; } = currency;
    public DateOnly OpenedOn { get; } = openedOn;
    public decimal Balance { get; private set; } = balance;

    public bool TryDebit(decimal amount, string label, string reference, DateTimeOffset at)
    {
        lock (_sync)
        {
            if (Balance < amount)
            {
                return false;
            }

            Balance -= amount;
            _movements.Add(new Movement(at, label, -amount, reference));
            return true;
        }
    }

    public void Credit(decimal amount, string label, string reference, DateTimeOffset at)
    {
        lock (_sync)
        {
            Balance += amount;
            _movements.Add(new Movement(at, label, amount, reference));
        }
    }

    public IReadOnlyList<Movement> LatestMovements(int count)
    {
        lock (_sync)
        {
            return _movements.OrderByDescending(m => m.BookedAt).Take(count).ToList();
        }
    }

    internal void AddOpeningMovement(Movement movement)
    {
        lock (_sync)
        {
            _movements.Add(movement);
        }
    }
}
