namespace MiniBank.Transfers.Domain;

public sealed class Transfer
{
    public Guid Id { get; set; }
    public string SourceAccountId { get; set; } = "";
    public string TargetAccountId { get; set; } = "";

    /// <summary>Montant débité du compte source, hors frais, dans la devise source.</summary>
    public decimal Amount { get; set; }

    public string SourceCurrency { get; set; } = "";
    public string TargetCurrency { get; set; } = "";

    /// <summary>Montant crédité sur le compte cible, dans la devise cible.</summary>
    public decimal CreditedAmount { get; set; }

    /// <summary>Frais facturés au compte source, dans la devise source.</summary>
    public decimal Fee { get; set; }

    public string Reference { get; set; } = "";
    public DateTimeOffset BookedAt { get; set; }

    /// <summary>Cotation utilisée pour un virement en devise ; null si même devise.</summary>
    public Guid? FxQuoteId { get; set; }
}

public sealed class FxQuote
{
    public Guid Id { get; set; }
    public string FromCurrency { get; set; } = "";
    public string ToCurrency { get; set; } = "";
    public decimal Rate { get; set; }
    public DateTimeOffset QuotedAt { get; set; }
    public string Provider { get; set; } = "";
}
