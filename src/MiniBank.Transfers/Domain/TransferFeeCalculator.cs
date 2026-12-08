namespace MiniBank.Transfers.Domain;

/// <summary>
/// Grille tarifaire des virements.
/// <list type="bullet">
///   <item>Même devise : frais fixes de 0,50.</item>
///   <item>
///     Devises différentes : 0,5 % du montant, avec un minimum de 2,00 ; le résultat est arrondi
///     au centime le plus proche, la demi-unité étant arrondie au centime supérieur
///     (exemple : 2,125 donne 2,13).
///   </item>
/// </list>
/// Les frais sont exprimés dans la devise du compte source.
/// </summary>
public static class TransferFeeCalculator
{
    public const decimal SameCurrencyFee = 0.50m;
    public const decimal CrossCurrencyRate = 0.005m;
    public const decimal CrossCurrencyMinimumFee = 2.00m;

    public static decimal Compute(decimal amount, bool crossCurrency)
    {
        if (!crossCurrency)
        {
            return SameCurrencyFee;
        }

        var fee = Math.Round(amount * CrossCurrencyRate, 2, MidpointRounding.AwayFromZero);

        return Math.Max((decimal)fee, CrossCurrencyMinimumFee);
    }
}
