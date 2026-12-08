# Architecture MiniBank

## 1. Vue d'ensemble

**MiniBank** est une application bancaire fictive développée en **.NET 10** avec l'orchestrateur **Aspire 13**, composée de **7 projets microservices** exécutés en processus natifs sur une seule machine, sans conteneurs ni base de données persistante.

Toutes les données (clients, comptes, virements, taux de change) sont stockées **en mémoire** et réinitialisées à chaque démarrage. L'application illustre une architecture microservices avec découverte de services, télémétrie distribuée et résilience HTTP.

| Aspect | Détail |
|--------|--------|
| **Framework** | ASP.NET Core 10 |
| **Orchestration** | .NET Aspire 13 |
| **Frontend** | AngularJS 1.8, jQuery 1.12, Bootstrap 3 |
| **Exécution** | Processus natifs, en mémoire |
| **Port principal** | 5080 (Gateway) |

---

## 2. Topologie et flux

```mermaid
flowchart LR
    browser["🌐 Navigateur<br/>(http://localhost:5080)"]
    
    browser -->|GET/POST /api/\*<br/>GET / (frontend)| gateway["🚪 GATEWAY<br/>(YARP Reverse Proxy)<br/>Port 5080"]
    
    gateway -->|/api/customers<br/>/api/accounts<br/>/api/accounts/*/statement| accounts["📊 ACCOUNTS<br/>Clients, Comptes<br/>Port 5081"]
    
    gateway -->|/api/transfers| transfers["💸 TRANSFERS<br/>Virements, Frais<br/>Port 5082"]
    
    gateway -->|/api/fx| fxrates["💱 FXRATES<br/>Taux de Change<br/>Port 5083"]
    
    gateway -->|/ (statiques)| web["🎨 WEB.LEGACY<br/>Frontend AngularJS<br/>Port 5084"]
    
    transfers -->|GET /api/accounts<br/>GET /api/accounts/*/statement| accounts
    transfers -->|GET /api/fx/rates/*| fxrates
    
    accounts -.->|InMemoryAccountStore| mem1["💾 Mémoire"]
    transfers -.->|InMemoryTransferStore| mem2["💾 Mémoire"]
    fxrates -.->|SimulatedFxProvider| mem3["💾 Mémoire"]
    
    gateway & accounts & transfers & fxrates & web -.->|OpenTelemetry/OTLP| dashboard["📈 Tableau de bord<br/>Aspire<br/>Port 15080"]
    
    orchestrator["🎼 APPHOST<br/>(Orchéstrateur Aspire)"]
    orchestrator -.->|Lance & Injecte DNS| gateway
    orchestrator -.->|Génère données seed| accounts
    orchestrator -.->|Génère données seed| transfers
    
    style gateway fill:#ff9999
    style accounts fill:#99ccff
    style transfers fill:#99ff99
    style fxrates fill:#ffcc99
    style web fill:#cc99ff
    style orchestrator fill:#ffff99
    style browser fill:#eeeeee
    style dashboard fill:#ffffcc
```

### Flux principal : un virement

1. **Utilisateur** → soumet un virement via le frontend (POST `/api/transfers`)
2. **Gateway** → route vers Transfers (YARP)
3. **Transfers** :
   - Valide le montant et les comptes (accès Accounts)
   - Récupère le taux de change via FxRates si devises différentes
   - Déduit le montant + frais du compte source
   - Crédite le montant converti sur le compte cible
   - Stocke le virement en mémoire
4. **Accounts** → débite/crédite les comptes avec verrous pour concurrence
5. **FxRates** → retourne le taux via fournisseur simulé configurable

---

## 3. Projets et responsabilités

| Projet | Type | Rôle | Endpoints clés |
|--------|------|------|---|
| **MiniBank.AppHost** | Orchestrateur | Lance tous les services, injecte les adresses DNS, configure Aspire, lance le tableau de bord | Aucun (orchestration) |
| **MiniBank.ServiceDefaults** | Librairie partagée | Socle commun : OpenTelemetry (traces, métriques, logs), résilience HTTP (Polly), service discovery, health checks | Aucun (extensions) |
| **MiniBank.Gateway** | ASP.NET Core API | Reverse proxy unique (YARP) : route `/api/*` vers services, sert le frontend statique | Toutes les routes publiques |
| **MiniBank.Accounts** | ASP.NET Core API | Gestion des clients et comptes : soldes, relevés (mouvements), débit/crédit thread-safe | `GET /api/customers`, `GET /api/accounts`, `GET /api/accounts/{id}/statement` |
| **MiniBank.Transfers** | ASP.NET Core API | Virements : validation, calcul frais, conversion devises, historique, appels synchrones aux autres services | `POST /api/transfers`, `GET /api/transfers/{id}`, `GET /api/transfers` |
| **MiniBank.FxRates** | ASP.NET Core API | Taux de change : fournisseur simulé, support chaos-testing (latence/erreur injectables) | `GET /api/fx/currencies`, `GET /api/fx/rates`, `GET /api/fx/rates/{from}/{to}`, `POST /admin/chaos` |
| **MiniBank.Web.Legacy** | ASP.NET Core Static | Frontend historique : fichiers statiques AngularJS, jQuery, Bootstrap | `GET /` (serveur statique) |

---

## 4. Point d'entrée : AppHost (Orchestrateur Aspire)

### Rôle

[AppHost.cs](../src/MiniBank.AppHost/AppHost.cs) orchestre tous les services :
- Crée une application distribuée (DistributedApplication)
- Ajoute chaque service comme un projet managé
- Injecte les références (dépendances) entre services
- Configure la visibilité des endpoints dans le tableau de bord
- Applique les ordres d'attente (`.WaitFor()`)

### Configuration clé

```csharp
var fxRates = builder.AddProject<Projects.MiniBank_FxRates>("fxrates");
var accounts = builder.AddProject<Projects.MiniBank_Accounts>("accounts");
var transfers = builder.AddProject<Projects.MiniBank_Transfers>("transfers")
    .WithReference(accounts)
    .WithReference(fxRates);
var webLegacy = builder.AddProject<Projects.MiniBank_Web_Legacy>("web-legacy");
builder.AddProject<Projects.MiniBank_Gateway>("gateway")
    .WithReference(accounts)
    .WithReference(transfers)
    .WithReference(fxRates)
    .WithReference(webLegacy)
    .WaitFor(transfers);
```

**Découverte de services** : Aspire injecte dans les variables d'environnement et la configuration les adresses DNS-SD :
- `https+http://accounts` → Accounts
- `https+http://transfers` → Transfers
- `https+http://fxrates` → FxRates
- `https+http://web-legacy` → Web.Legacy

Le Gateway attend que Transfers soit prêt avant de démarrer (`.WaitFor(transfers)`).

---

## 5. Socle commun : ServiceDefaults

[Extensions.cs](../src/MiniBank.ServiceDefaults/Extensions.cs) fournit la méthode `AddServiceDefaults()` appelée par chaque service.

### Composants

| Composant | Fonction |
|-----------|----------|
| **OpenTelemetry** | Exporte traces, métriques et logs via OTLP vers Aspire<br/>Métriques : ASP.NET Core, HttpClient, Runtime<br/>Traces : sources `MiniBank.*` |
| **Health Checks** | Endpoints `/health` et `/alive` (tag `live`) en développement |
| **Service Discovery** | Résout les noms DNS-SD (ex: `https+http://accounts`) en adresses réelles |
| **Résilience HTTP** | HttpClientFactory + Polly : retry, timeout, circuit breaker standard |
| **ProblemDetails** | Middleware de gestion des erreurs (RFC 9457) |

### Exemple d'intégration dans Transfers

```csharp
builder.AddServiceDefaults();
builder.Services.AddHttpClient<IAccountsClient, AccountsClient>(client =>
    client.BaseAddress = new Uri("https+http://accounts"));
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
```

**Résilience FxRates** : 6 tentatives immédiates, timeout 300ms (car le fournisseur est lent ; on relance vite plutôt que d'attendre).

---

## 6. Gateway : Reverse Proxy YARP

[Program.cs](../src/MiniBank.Gateway/Program.cs) et [appsettings.json](../src/MiniBank.Gateway/appsettings.json) :

### Routing

```json
"Routes": {
  "customers": {
    "ClusterId": "accounts",
    "Match": { "Path": "/api/customers/{**rest}", "Methods": [ "GET" ] }
  },
  "accounts": {
    "ClusterId": "accounts",
    "Match": { "Path": "/api/accounts/{**rest}", "Methods": [ "GET" ] }
  },
  "transfers": {
    "ClusterId": "transfers",
    "Match": { "Path": "/api/transfers/{**rest}" }
  },
  "fx": {
    "ClusterId": "fxrates",
    "Match": { "Path": "/api/fx/{**rest}", "Methods": [ "GET" ] }
  },
  "web": {
    "ClusterId": "web",
    "Order": 1000,
    "Match": { "Path": "{**rest}" }
  }
}
```

### Points clés

- **Route `customers`** et **`accounts`** → Accounts (GET uniquement, pas de mutations)
- **Route `transfers`** → Transfers (GET et POST)
- **Route `fx`** → FxRates (GET uniquement)
- **Route `web`** (ordre 1000) → Web.Legacy (par défaut, plus basse priorité)

Chaque cluster pointe sur l'adresse DNS-SD du service.

---

## 7. Accounts : Gestion clients et comptes

[Program.cs](../src/MiniBank.Accounts/Program.cs)

### Responsabilités

- Stocke en mémoire 200 clients (CUS-001 à CUS-200) et 500 comptes (ACC-0001 à ACC-0500)
- Chaque client possède 2-3 comptes en devises variées (EUR, USD, GBP, CHF, TND, MAD)
- Thread-safe : verrous (`Lock`) sur chaque compte pour débit/crédit concurrents
- Génère les données au boot ([SeedData.cs](../src/MiniBank.Accounts/Data/SeedData.cs))

### Modèle de domaine

```csharp
// Clients
public sealed record Customer(string Id, string FullName, CustomerSegment Segment, string City);

// Comptes avec verrous internes
public sealed class Account
{
    public string Id { get; }
    public string CustomerId { get; }
    public string Iban { get; }
    public string Currency { get; }
    public decimal Balance { get; private set; }  // Protégé par Lock
    public DateOnly OpenedOn { get; }
    
    public bool TryDebit(decimal amount, ...);     // Retourne false si solde insuffisant
    public void Credit(decimal amount, ...);
    public IReadOnlyList<Movement> LatestMovements(int count);
}

public sealed record Movement(DateTimeOffset BookedAt, string Label, decimal Amount, string Reference);
```

### Endpoints

| Méthode | Route | Description |
|---------|-------|-------------|
| GET | `/api/customers` | Tous les clients (filtrable par `search=nom/id`) |
| GET | `/api/customers/{id}` | Un client |
| GET | `/api/accounts` | Comptes d'un client (`customerId` requis) |
| GET | `/api/accounts/{id}` | Compte et solde |
| GET | `/api/accounts/{id}/statement` | Relevé : 50 derniers mouvements |

Les opérations de débit/crédit ne sont pas exposées directement ; seuls Transfers peut les invoquer en interne.

---

## 8. Transfers : Virements et conversion

[Program.cs](../src/MiniBank.Transfers/Program.cs)

### Responsabilités

- Crée, valide et persiste les virements (en mémoire, sans BDD)
- Communique avec Accounts (débit/crédit) et FxRates (conversion) **de façon synchrone**
- Applique les règles métier : frais, plafond journalier, conversion devises
- Génère l'historique au boot (50 000 virements sur 365 jours)

### Dépendances

```csharp
builder.Services.AddSingleton<TransfersMetrics>();
builder.Services.AddScoped<TransferService>();
builder.Services.AddHttpClient<IAccountsClient, AccountsClient>(
    client => client.BaseAddress = new Uri("https+http://accounts"));
builder.Services.AddHttpClient<IFxRatesClient, FxRatesClient>(
    client => client.BaseAddress = new Uri("https+http://fxrates"))
    .AddResilienceHandler("fx-rates-fast-retry", ...);
```

### Modèle de domaine

```csharp
public sealed class Transfer
{
    public Guid Id { get; set; }
    public string SourceAccountId { get; set; }
    public string TargetAccountId { get; set; }
    public decimal Amount { get; set; }                  // Hors frais, devise source
    public string SourceCurrency { get; set; }
    public string TargetCurrency { get; set; }
    public decimal CreditedAmount { get; set; }         // En devise cible
    public decimal Fee { get; set; }                     // Devise source
    public string Reference { get; set; }                // Généré si absent
    public DateTimeOffset BookedAt { get; set; }
    public Guid? FxQuoteId { get; set; }                 // null si même devise
}

public sealed class FxQuote
{
    public Guid Id { get; set; }
    public string FromCurrency { get; set; }
    public string ToCurrency { get; set; }
    public decimal Rate { get; set; }
    public DateTimeOffset QuotedAt { get; set; }
    public string Provider { get; set; }
}
```

### Règles métier

| Règle | Détail |
|-------|--------|
| **Frais** | Même devise : 0,50 fixe<br/>Devises différentes : 0,5 % du montant, min 2,00, arrondi à la demi-unité supérieure |
| **Conversion** | Taux du fournisseur, arrondi au centime |
| **Plafond journalier** | 10 000 par compte et par jour UTC, **hors frais** |
| **Devises** | EUR, USD, GBP, CHF, TND supportées<br/>Virement entre devises inconnues du fournisseur = refusé |
| **Validation** | Montant > 0 ; source ≠ cible ; comptes existants ; solde suffisant |

### Endpoints

| Méthode | Route | Description |
|---------|-------|-------------|
| POST | `/api/transfers` | Créer un virement |
| GET | `/api/transfers/{id}` | Récupérer un virement |
| GET | `/api/transfers` | Historique d'un compte (`accountId`, `page`, `pageSize`) |

**Codes d'erreur** :
- 400 : validation de base (montant, comptes)
- 404 : compte ou virement inexistant
- 409 : solde insuffisant
- 422 : plafond dépassé, devise non supportée
- 503 : service de change indisponible

---

## 9. FxRates : Taux de change simulé

[Program.cs](../src/MiniBank.FxRates/Program.cs)

### Responsabilités

- Fournit les taux de change de référence (EUR comme base)
- Simule un fournisseur externe configurable en latence et fiabilité
- Supporte le chaos-testing : injection de délai et d'erreurs

### Fournisseur simulé

[SimulatedFxProvider.cs](../src/MiniBank.FxRates/Provider/SimulatedFxProvider.cs) :

```csharp
private static readonly IReadOnlyDictionary<string, decimal> ReferenceRates = new Dictionary<string, decimal>
{
    ["EUR"] = 1.000000m,
    ["USD"] = 1.085000m,
    ["GBP"] = 0.855000m,
    ["CHF"] = 0.940000m,
    ["TND"] = 3.380000m
};

public static IReadOnlyCollection<string> SupportedCurrencies => ReferenceRates.Keys.ToList();
public static bool IsSupported(string currency) => ReferenceRates.ContainsKey(currency.ToUpperInvariant());
```

Calculer un taux : EUR→USD = 1.085 ; USD→EUR = 1/1.085 ≈ 0.922.

### Chaos-testing

L'endpoint `POST /admin/chaos` permet d'injecter :
- Délai de réponse (`latencyMs`)
- Probabilité d'erreur 503 (`failureRate`)
- Réinitialiser aux valeurs par défaut

### Endpoints

| Méthode | Route | Description |
|---------|-------|-------------|
| GET | `/api/fx/currencies` | Devises supportées |
| GET | `/api/fx/rates` | Tous les taux contre EUR |
| GET | `/api/fx/rates/{from}/{to}` | Taux d'une paire |
| POST | `/admin/chaos` | Configurer les injections de chaos |

---

## 10. Web.Legacy : Frontend statique

[Program.cs](../src/MiniBank.Web.Legacy/Program.cs)

Serveur minimal ASP.NET Core :
- Sert les fichiers statiques du dossier `wwwroot/`
- AngularJS 1.8, jQuery 1.12, Bootstrap 3 (libs incluses dans `wwwroot/lib/`)
- Pas d'endpoints métier : uniquement des ressources HTML, CSS, JS

Le Gateway route les requêtes non-matchées (par défaut) vers Web.Legacy.

---

## 11. Dépendances externes et technologies

### Paquets NuGet clés (versions centralisées dans [Directory.Packages.props](../Directory.Packages.props))

**Télémétrie et observabilité**

| Package | Version | Rôle |
|---------|---------|------|
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | 1.21.0 | Export OTLP |
| `OpenTelemetry.Extensions.Hosting` | 1.21.0 | Intégration Aspire |
| `OpenTelemetry.Instrumentation.AspNetCore` | 1.21.0 | Traces HTTP |
| `OpenTelemetry.Instrumentation.Http` | 1.21.0 | Traces HttpClient |
| `OpenTelemetry.Instrumentation.Runtime` | 1.21.0 | Métriques runtime |

**Résilience et discovery**

| Package | Version | Rôle |
|---------|---------|------|
| `Microsoft.Extensions.ServiceDiscovery` | 10.11.1 | Résolution DNS-SD |
| `Microsoft.Extensions.ServiceDiscovery.Yarp` | 10.11.1 | Integration avec YARP |
| `Microsoft.Extensions.Http.Resilience` | 10.11.1 | Polly + retry/timeout |

**Reverse proxy**

| Package | Version | Rôle |
|---------|---------|------|
| `Yarp.ReverseProxy` | 2.3.0 | Routing et proxying |

**Sérialisation**

| Package | Version | Rôle |
|---------|---------|------|
| `Newtonsoft.Json` | 12.0.3 | JSON (parsing fournisseur FxRates) |

### Runtime et frameworks

| Technologie | Version | Rôle |
|-------------|---------|------|
| **.NET SDK** | 10.0.100+ | Compilation et runtime |
| **.NET Runtime** | 10.0.0+ | Exécution |
| **ASP.NET Core** | 10.0 | Framework web |
| **.NET Aspire** | 13.0 | Orchestration et tableau de bord |

---

## 12. Flux détaillés

### A. Démarrage de l'application

1. `dotnet run --project src/MiniBank.AppHost`
2. **AppHost** : crée la `DistributedApplication`, ajoute les 6 projets
3. **AppHost** : injecte les adresses DNS dans chaque service
4. **AppHost** : attend que Transfers soit prêt (`.WaitFor(transfers)`)
5. **ServiceDefaults** : chaque service active OpenTelemetry, health checks, service discovery
6. **Accounts** : génère 200 clients, 500 comptes, seed de mouvements initiaux
7. **Transfers** : génère 50 000 virements historiques
8. **FxRates** : charge les taux de référence
9. **Web.Legacy** : prêt à servir les fichiers statiques
10. **Gateway** : prêt, route les requêtes
11. **AppHost** : affiche l'URL du tableau de bord Aspire (port 15080)

### B. Consultation d'un client et ses comptes

1. Navigateur : `GET http://localhost:5080/api/customers?search=Alice`
2. Gateway (YARP) : route vers Accounts (match route `customers`)
3. Accounts : filtre les clients en mémoire
4. Réponse : tableau de ClientDto

### C. Création et validation d'un virement

1. Navigateur : `POST http://localhost:5080/api/transfers` + JSON
2. Gateway : route vers Transfers (match route `transfers`)
3. **Transfers.TransferService** :
   - Valide montant > 0, source ≠ cible
   - Appelle **Accounts** : récupère source et cible (via IAccountsClient)
   - Vérifie solde suffisant
   - Si devises différentes :
     - Appelle **FxRates** : `GET /api/fx/rates/{from}/{to}` (via IFxRatesClient)
     - Retrys rapides si lent (6×, timeout 300ms)
     - Crée une FxQuote
   - Calcule les frais selon la devise
   - Vérifie plafond journalier (via historique en mémoire)
   - Appelle **Accounts.TryDebit()** : débite source (montant + frais)
   - Appelle **Accounts.Credit()** : crédite cible (montant converti)
   - Crée et persiste le Transfer en mémoire
4. Réponse : Transfer + code 201

### D. Consultation du relevé d'un compte

1. Navigateur : `GET http://localhost:5080/api/accounts/ACC-0001/statement`
2. Gateway : route vers Accounts
3. Accounts : récupère les 50 derniers mouvements du compte (synchronisé par Lock)
4. Réponse : StatementDto avec solde et mouvements

---

## 13. Incertitudes et éléments à confirmer

| Point | Statut | Détail |
|-------|--------|--------|
| Format exact des DTOs | ⚠️ À confirmer | Les fichiers de modèle n'ont pas été tous lus ; structure probable correcte mais à valider sur endpoints concrets |
| Gestion des erreurs métier | ⚠️ À confirmer | Mapping exact des codes HTTP (400/409/422) aux cas métier dans TransferService |
| Génération des données seed | ⚠️ À confirmer | Algorithme de génération des 200 clients, 500 comptes, 50 000 virements (à lire dans SeedData.cs) |
| Concurrence et transactions | ⚠️ Vérifié | Verrous par compte (Lock) ; **pas de transactions distribuées** entre services (c'est asynchrone implicite) |
| Persistance à l'arrêt | ✅ Vérifié | Aucune persistance : tout disparaît à l'arrêt |
| Tracing distribué | ⚠️ À confirmer | ActivitySource configurée (MiniBank.*) ; détails des spans et corrélations à confirmer |
| Endpoints d'admin FxRates | ⚠️ À confirmer | Exact des paramètres pour `/admin/chaos` (latencyMs, failureRate, etc.) à valider |
| Authentification/autorisation | ✅ Vérifié | Aucune : application de démonstration non sécurisée |

---

## 14. Diagramme architectural en Mermaid

Voir section 2 ci-dessus.

---

## Conclusion

**MiniBank** est une architecture microservices bien structurée pour l'apprentissage :
- **Découverte de services** et **DNS-SD** via Aspire
- **Reverse proxy** (YARP) comme point d'entrée unique
- **Télémétrie distribuée** (OpenTelemetry) pour l'observabilité
- **Résilience HTTP** (Polly) pour la robustesse
- **En mémoire** pour la simplicité de déploiement local
- **Thread-safe** au niveau des modèles de domaine (Account, Transfer)

Chaque service a une responsabilité claire, et les flux sont tracés d'un bout à l'autre.
