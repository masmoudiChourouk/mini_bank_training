using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace MiniBank.Transfers.Diagnostics;

public sealed class TransfersMetrics
{
    public const string MeterName = "MiniBank.Transfers";

    private readonly Counter<long> _created;
    private readonly Counter<long> _rejected;
    private readonly Histogram<double> _amount;

    public TransfersMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _created = meter.CreateCounter<long>("minibank.transfers.created", description: "Virements exécutés");
        _rejected = meter.CreateCounter<long>("minibank.transfers.rejected", description: "Virements refusés, par motif");
        _amount = meter.CreateHistogram<double>("minibank.transfers.amount", unit: "{currency}", description: "Montant des virements exécutés");
    }

    public void TransferCreated(string sourceCurrency, bool crossCurrency, decimal amount)
    {
        var tags = new TagList
        {
            { "source_currency", sourceCurrency },
            { "cross_currency", crossCurrency }
        };
        _created.Add(1, tags);
        _amount.Record((double)amount, tags);
    }

    public void TransferRejected(string reason) =>
        _rejected.Add(1, new KeyValuePair<string, object?>("reason", reason));
}
