using MiniBank.Accounts.Domain;

namespace MiniBank.Accounts.Data;

/// <summary>
/// Référentiel clients et comptes, codé en dur et déterministe : les mêmes
/// identifiants, devises et soldes sont produits à chaque démarrage.
/// </summary>
/// <remarks>
/// Le service Transfers s'appuie sur les mêmes conventions (ACC-0001 à ACC-0500,
/// règle de devise par numéro de compte) pour générer son historique.
/// </remarks>
public static class SeedData
{
    public const int CustomerCount = 200;
    public const int AccountCount = 500;

    private static readonly string[] FirstNames =
    [
        "Amira", "Youssef", "Camille", "Mehdi", "Léa", "Karim", "Sarah", "Hichem", "Inès", "Thomas",
        "Nour", "Julien", "Salma", "Antoine", "Rania", "Hugo", "Yasmine", "Lucas", "Mariem", "Nicolas"
    ];

    private static readonly string[] LastNames =
    [
        "Ben Salah", "Martin", "Trabelsi", "Bernard", "Gharbi", "Dubois", "Jebali", "Moreau", "Haddad", "Laurent",
        "Mansour", "Lefebvre", "Chaabane", "Garnier", "Bouaziz", "Rousseau", "Karray", "Fontaine", "Zouari", "Chevalier"
    ];

    private static readonly string[] Cities =
    [
        "Tunis", "Sfax", "Sousse", "Paris", "Lyon", "Genève", "Lausanne", "Marseille", "Bizerte", "Nabeul"
    ];

    private static readonly string[] Companies =
    [
        "Atlas Négoce", "Carthage Logistique", "Médina Conseil", "Olivia Export", "Sahel Tech",
        "Jasmin Textile", "Phénix Industrie", "Azur Distribution", "Cap Bon Agro", "Kairouan Services"
    ];

    public static string AccountId(int index) => $"ACC-{index:D4}";

    public static string CustomerId(int index) => $"CUS-{index:D3}";

    /// <summary>Devise d'un compte, déduite de son numéro (1 à 500).</summary>
    public static string CurrencyFor(int accountIndex)
    {
        if (accountIndex % 50 == 49)
        {
            return "MAD";
        }

        return (accountIndex % 20) switch
        {
            < 12 => "EUR",
            < 16 => "TND",
            < 18 => "USD",
            18 => "GBP",
            _ => "CHF"
        };
    }

    public static IReadOnlyList<Customer> BuildCustomers()
    {
        var random = new Random(2024);
        var customers = new List<Customer>(CustomerCount);

        for (var i = 1; i <= CustomerCount; i++)
        {
            var isCompany = i % 8 == 0;
            var name = isCompany
                ? Companies[random.Next(Companies.Length)]
                : $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}";

            customers.Add(new Customer(
                CustomerId(i),
                name,
                isCompany ? CustomerSegment.Professionnel : CustomerSegment.Particulier,
                Cities[random.Next(Cities.Length)]));
        }

        return customers;
    }

    public static IReadOnlyList<Account> BuildAccounts()
    {
        var random = new Random(4242);
        var accounts = new List<Account>(AccountCount);
        var openingDate = new DateTimeOffset(2025, 1, 1, 8, 0, 0, TimeSpan.Zero);

        for (var i = 1; i <= AccountCount; i++)
        {
            var balance = random.Next(1_000_00, 50_000_00) / 100m;
            var openedOn = new DateOnly(2015, 1, 1).AddDays(random.Next(0, 3650));
            var account = new Account(
                AccountId(i),
                CustomerId((i - 1) % CustomerCount + 1),
                $"MB76 1000 0000 {i:D4} {random.Next(10, 99)}",
                CurrencyFor(i),
                balance,
                openedOn);

            account.AddOpeningMovement(new Movement(openingDate, "Solde d'ouverture", balance, "INIT"));
            accounts.Add(account);
        }

        return accounts;
    }
}
