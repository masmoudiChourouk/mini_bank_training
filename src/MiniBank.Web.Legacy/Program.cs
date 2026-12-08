// Hébergement statique du frontend historique (AngularJS 1.x).
// Il est servi derrière la gateway, qui expose aussi les API sous /api.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var app = builder.Build();

app.MapDefaultEndpoints();
app.UseDefaultFiles();
app.UseStaticFiles();

app.Run();
