using MiniBank.Accounts.Data;
using MiniBank.Accounts.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<InMemoryAccountStore>();

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints();
app.MapCustomerEndpoints();
app.MapAccountEndpoints();

app.Run();

public partial class Program;
