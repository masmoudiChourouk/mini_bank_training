using Microsoft.Extensions.Http.Resilience;
using MiniBank.Transfers.Application;
using MiniBank.Transfers.Clients;
using MiniBank.Transfers.Data;
using MiniBank.Transfers.Diagnostics;
using MiniBank.Transfers.Endpoints;
using Polly;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<InMemoryTransferStore>();
builder.Services.AddSingleton<TransfersMetrics>();
builder.Services.AddScoped<TransferService>();

builder.Services.AddHttpClient<IAccountsClient, AccountsClient>(client =>
    client.BaseAddress = new Uri("https+http://accounts"));

// Le fournisseur de taux répond parfois lentement : on relance vite plutôt que d'attendre.
builder.Services.AddHttpClient<IFxRatesClient, FxRatesClient>(client =>
        client.BaseAddress = new Uri("https+http://fxrates"))
    .AddResilienceHandler("fx-rates-fast-retry", pipeline =>
    {
        pipeline.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 6,
            Delay = TimeSpan.Zero,
            BackoffType = DelayBackoffType.Constant,
            UseJitter = false
        });
        pipeline.AddTimeout(TimeSpan.FromMilliseconds(300));
    });

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints();
app.MapTransferEndpoints();

app.Run();

public partial class Program;
