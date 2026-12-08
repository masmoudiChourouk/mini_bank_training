namespace MiniBank.Transfers.Domain;

/// <summary>
/// Conventions du référentiel de comptes, partagées avec le service Accounts :
/// comptes ACC-0001 à ACC-0500, devise déduite du numéro de compte.
/// Utilisées uniquement pour générer l'historique de démonstration.
/// </summary>
internal static class AccountCatalog
{
    public const int AccountCount = 500;

    public static string AccountId(int index) => $"ACC-{index:D4}";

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
}
