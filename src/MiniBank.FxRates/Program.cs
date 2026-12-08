using MiniBank.FxRates.Endpoints;
using MiniBank.FxRates.Provider;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.Configure<FxProviderOptions>(builder.Configuration.GetSection(FxProviderOptions.SectionName));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ChaosSettings>();
builder.Services.AddSingleton<SimulatedFxProvider>();

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints();
app.MapFxEndpoints();
app.MapChaosEndpoints();

app.Run();

public partial class Program;
