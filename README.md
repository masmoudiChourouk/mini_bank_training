# MiniBank

MiniBank est une banque fictive : des clients, leurs comptes en plusieurs devises, des virements avec frais et conversion de change. C'est l'application fil rouge de la formation **« Agentic coding avec GitHub Copilot »** : chaque lab s'y déroule.

Pile technique : **.NET 10**, **Aspire 13**, microservices ASP.NET Core, frontend **AngularJS 1.8** hérité.

L'application tourne **uniquement en local, en processus natifs** : ni Docker, ni base de données. Toutes les données sont gardées en mémoire. Le reste (Git et GitHub, tests, base de données, conteneurs, CI/CD, Kubernetes) est construit pendant les labs, avec les skills et les agents de GitHub Copilot.

- [Architecture](#architecture)
- [Données de démonstration](#données-de-démonstration)
- [API](#api)
- [Règles métier](#règles-métier)
- [Prérequis](#prérequis)
- [Installation](#installation)
- [Lancer l'application en local](#lancer-lapplication-en-local)
- [Arborescence](#arborescence)
- [Dépannage](#dépannage)

## Architecture

```mermaid
flowchart LR
  client(["Navigateur"]) --> gw["Gateway (YARP) :5080"]
  gw --> web["Web.Legacy (AngularJS)"]
  gw --> acc["Accounts : clients, comptes, relevés"]
  gw --> trf["Transfers : virements, frais, historique"]
  trf --> acc
  trf --> fx["FxRates : taux de change"]
  fx -.-> ext[("Fournisseur de taux simulé")]
  acc -.-> mem1[("Mémoire")]
  trf -.-> mem2[("Mémoire")]
  gw & acc & trf & fx -. OTLP .-> dash["Tableau de bord Aspire"]
```

| Projet | Rôle |
|---|---|
| `src/MiniBank.AppHost` | Orchestration Aspire : lance les services et le tableau de bord, injecte les adresses des services |
| `src/MiniBank.ServiceDefaults` | Socle commun : OpenTelemetry (traces, métriques, logs), health checks, résilience HTTP, découverte de services |
| `src/MiniBank.Gateway` | Point d'entrée unique (YARP) : sert le frontend et route les appels `/api/*` |
| `src/MiniBank.Accounts` | Clients, comptes, soldes et relevés, conservés en mémoire |
| `src/MiniBank.Transfers` | Virements : contrôles, plafond journalier, frais, conversion de devise, historique, conservés en mémoire |
| `src/MiniBank.FxRates` | Taux de change, servis par un fournisseur externe simulé dont on peut dégrader la latence et la fiabilité |
| `src/MiniBank.Web.Legacy` | Frontend AngularJS 1.8, jQuery 1.12 et Bootstrap 3, bibliothèques incluses dans `wwwroot/lib` |

Le navigateur ne parle qu'au **Gateway**. Les services se trouvent entre eux par la découverte de services d'Aspire (`https+http://accounts`, `https+http://fxrates`).

## Données de démonstration

Tout est généré de façon **déterministe** au démarrage : les mêmes identifiants et les mêmes montants à chaque lancement.

| Donnée | Contenu |
|---|---|
| Clients | 200, de `CUS-001` à `CUS-200` (particuliers et professionnels) |
| Comptes | 500, de `ACC-0001` à `ACC-0500`, deux ou trois par client : `CUS-001` détient `ACC-0001`, `ACC-0201` et `ACC-0401` |
| Devises des comptes | EUR (majorité), TND, USD, GBP, CHF et quelques comptes en MAD |
| Historique | 50 000 virements sur les 365 derniers jours (réglage `Seed:TransferCount` de Transfers) |

Quelques comptes utiles pour les essais :

| Compte | Devise |
|---|---|
| `ACC-0001`, `ACC-0002`, `ACC-0003` | EUR |
| `ACC-0012` | TND |
| `ACC-0016`, `ACC-0017` | USD |
| `ACC-0018` | GBP |
| `ACC-0019` | CHF |
| `ACC-0049` | MAD |

Rien n'est persisté : soldes et virements reviennent à leur état initial à chaque lancement. L'historique de démonstration de Transfers n'est pas répercuté sur les soldes d'Accounts.

## API

Toutes les routes ci-dessous passent par le Gateway, `http://localhost:5080`.

| Méthode | Route | Service | Description |
|---|---|---|---|
| GET | `/api/customers?search=` | Accounts | Clients, filtrés par nom ou identifiant |
| GET | `/api/customers/{id}` | Accounts | Un client |
| GET | `/api/accounts?customerId=` | Accounts | Comptes d'un client |
| GET | `/api/accounts/{id}` | Accounts | Un compte et son solde |
| GET | `/api/accounts/{id}/statement` | Accounts | Relevé : derniers mouvements du compte |
| POST | `/api/transfers` | Transfers | Émettre un virement |
| GET | `/api/transfers/{id}` | Transfers | Un virement |
| GET | `/api/transfers?accountId=&page=&pageSize=` | Transfers | Virements émis par un compte, du plus récent au plus ancien (50 par page par défaut, 100 au plus) |
| GET | `/api/fx/currencies` | FxRates | Devises prises en charge |
| GET | `/api/fx/rates` | FxRates | Tous les taux contre l'euro |
| GET | `/api/fx/rates/{from}/{to}` | FxRates | Taux d'une paire de devises |

Le Gateway n'expose pas les opérations internes de débit et de crédit d'Accounts, ni l'administration de FxRates.

Exemple de virement :

```bash
curl -s -X POST http://localhost:5080/api/transfers \
  -H 'Content-Type: application/json' \
  -d '{"sourceAccountId":"ACC-0001","targetAccountId":"ACC-0002","amount":150,"reference":"Loyer"}'
```

Les erreurs sont renvoyées au format **ProblemDetails** (RFC 9457), avec un titre en français :

| Code | Cas |
|---|---|
| 400 | Montant nul ou négatif ; comptes source et cible identiques ; `accountId` manquant dans l'historique |
| 404 | Compte source ou cible introuvable ; virement introuvable |
| 409 | Solde insuffisant |
| 422 | Plafond journalier dépassé ; devise non supportée |
| 503 | Service de change indisponible |

## Règles métier

- **Frais de virement**, dans la devise du compte source, débités en plus du montant :
  - même devise : 0,50 ;
  - devises différentes : 0,5 % du montant, au minimum 2,00, arrondi au centime le plus proche, la demi-unité étant arrondie au centime supérieur (2,125 donne 2,13).
- **Conversion** : le montant crédité est converti au taux du fournisseur, arrondi au centime.
- **Plafond journalier** : 10 000 émis par compte et par jour calendaire UTC, frais exclus.
- **Devises** : le fournisseur de taux connaît EUR, USD, GBP, CHF et TND. Un virement entre devises différentes vers ou depuis une devise inconnue du fournisseur est refusé.
- **Référence** : texte libre ; à défaut, MiniBank génère une référence `VIR-…`.

## Prérequis

| Outil | Version | Usage |
|---|---|---|
| SDK .NET | 10.0.100 ou plus récent (`global.json`) | compiler et lancer |

C'est tout : ni Docker, ni base de données, ni Python. La CLI Aspire (`aspire`) est facultative, `dotnet run` suffit. Les outils propres à certains labs sont indiqués dans leurs énoncés.

Ports utilisés sur le poste : 5080 à 5084 (services), 15080 (tableau de bord Aspire), 19080 et 20080 (Aspire).

## Installation

1. **Récupérer le dossier MiniBank** remis par le formateur, puis se placer à sa racine :

   ```bash
   cd minibank
   ```

2. **Vérifier le SDK et compiler** :

   ```bash
   dotnet --version          # 10.0.100 ou plus récent
   dotnet build MiniBank.slnx
   ```

## Lancer l'application en local

Depuis la racine du dossier :

```bash
dotnet run --project src/MiniBank.AppHost
```

Le démarrage prend quelques secondes. La console affiche alors l'adresse de connexion au tableau de bord, du type `http://localhost:15080/login?t=…`.

| Adresse | Contenu |
|---|---|
| http://localhost:5080 | Frontend MiniBank et API, par le Gateway |
| http://localhost:15080 | Tableau de bord Aspire : état des ressources, logs, traces, métriques. Se connecter par le lien affiché dans la console |
| http://localhost:5083/admin/chaos | Administration du fournisseur de taux simulé (FxRates en direct) |

Arrêter : `Ctrl+C` dans le terminal de l'AppHost.

## Arborescence

```text
.
├── MiniBank.slnx                 solution
├── global.json                   version du SDK .NET
├── Directory.Build.props         réglages communs des projets
├── Directory.Packages.props      versions centralisées des paquets NuGet
├── src/                          AppHost, ServiceDefaults et les cinq services
└── scripts/issues.yaml           backlog des labs : Copilot en tire les issues GitHub au lab 1.4
```

## Dépannage

| Symptôme | Cause probable et solution |
|---|---|
| Port 5080 ou 15080 déjà utilisé | Une autre instance tourne encore. L'arrêter, ou trouver le processus avec `lsof -i :5080` |
| Le tableau de bord demande un jeton | Ouvrir le lien `…/login?t=…` affiché dans la console de l'AppHost |
| Le frontend reste sur « Chargement... » | La page a été ouverte par l'adresse directe de Web.Legacy (port 5084), qui ne sert pas l'API. Passer par le Gateway : http://localhost:5080, lien « MiniBank (frontend et API) » de la ressource `gateway` dans le tableau de bord |
| Soldes et virements revenus à leur état initial | Normal : les données sont en mémoire et repartent de zéro à chaque lancement |
| Avertissement NU1903 à la compilation | Signalement d'un paquet NuGet vulnérable : il est traité pendant la formation |
