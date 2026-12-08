namespace MiniBank.FxRates.Provider;

/// <summary>
/// Perturbations injectables à chaud pour simuler un fournisseur de taux dégradé :
/// latence ajoutée à chaque appel et proportion d'appels en échec.
/// </summary>
public sealed class ChaosSettings
{
    private int _extraLatencyMs;
    private double _failureRate;

    public int ExtraLatencyMs => Volatile.Read(ref _extraLatencyMs);

    public double FailureRate => Volatile.Read(ref _failureRate);

    public void Apply(int extraLatencyMs, double failureRate)
    {
        Volatile.Write(ref _extraLatencyMs, Math.Clamp(extraLatencyMs, 0, 30_000));
        Volatile.Write(ref _failureRate, Math.Clamp(failureRate, 0d, 1d));
    }

    public void Reset() => Apply(0, 0);
}
