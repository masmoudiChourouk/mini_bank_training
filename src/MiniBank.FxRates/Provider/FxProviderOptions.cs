namespace MiniBank.FxRates.Provider;

public sealed class FxProviderOptions
{
    public const string SectionName = "FxProvider";

    public string Name { get; set; } = "FxNova";
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public int SimulatedLatencyMs { get; set; } = 15;
}
