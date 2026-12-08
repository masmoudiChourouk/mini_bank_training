var builder = DistributedApplication.CreateBuilder(args);

// Tous les services tournent en processus natifs sur le poste : ni conteneur, ni base de données.
// Les données sont gardées en mémoire et reviennent à leur état initial à chaque lancement.

// Seul le Gateway sert l'application complète (frontend et /api). Les adresses directes des autres
// services restent visibles dans le détail de chaque ressource, pas dans la liste du tableau de bord.
var fxRates = builder.AddProject<Projects.MiniBank_FxRates>("fxrates")
    .WithUrlForEndpoint("http", url => url.DisplayLocation = UrlDisplayLocation.DetailsOnly);

var accounts = builder.AddProject<Projects.MiniBank_Accounts>("accounts")
    .WithUrlForEndpoint("http", url => url.DisplayLocation = UrlDisplayLocation.DetailsOnly);

var transfers = builder.AddProject<Projects.MiniBank_Transfers>("transfers")
    .WithReference(accounts)
    .WithReference(fxRates)
    .WithUrlForEndpoint("http", url => url.DisplayLocation = UrlDisplayLocation.DetailsOnly);

var webLegacy = builder.AddProject<Projects.MiniBank_Web_Legacy>("web-legacy")
    .WithUrlForEndpoint("http", url => url.DisplayLocation = UrlDisplayLocation.DetailsOnly);

builder.AddProject<Projects.MiniBank_Gateway>("gateway")
    .WithReference(accounts)
    .WithReference(transfers)
    .WithReference(fxRates)
    .WithReference(webLegacy)
    .WaitFor(transfers)
    .WithExternalHttpEndpoints()
    .WithUrlForEndpoint("http", url => url.DisplayText = "MiniBank (frontend et API)");

builder.Build().Run();
