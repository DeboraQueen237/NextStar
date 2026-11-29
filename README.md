# NextStar

NextStar est une plateforme de gestion de carrière footballistique et de détection de talents, construite avec .NET 10, ASP.NET Core Minimal API et Blazor WebAssembly PWA.

## Ce qui est livré

- Dashboard de pilotage avec KPIs, signaux et pulse de progression.
- Base joueurs filtrable avec fiches détaillées, StarScore, ADN, archétype, forces/faiblesses et chronologie.
- Calcul explicable par poste : pondérations, facteur d'âge, incertitude et niveau de confiance.
- Module de scouting terrain mobile-first.
- Comparaison de profils et lecture de compatibilité.
- NextStar Arena : composition visuelle, simulation déterministe à graine et événements expliqués.
- Rapports, paramètres de pondération, responsive desktop/tablette/mobile.
- API `/api/health`, `/api/dashboard`, `/api/players`, `/api/players/{id}`, `/api/players/{id}/evaluations` et `/api/arena/simulate`.
- Tests unitaires du domaine, du StarScore et du moteur Arena.

## Démarrer

Prérequis : .NET SDK 10.

```powershell
dotnet restore
dotnet build NextStar.slnx
dotnet test NextStar.slnx
dotnet run --project src/NextStar.Api --urls http://localhost:5234
dotnet run --project src/NextStar.Client --urls http://localhost:5277
```

Ouvrir ensuite `http://localhost:5277`. L'API répond sur `http://localhost:5234`.

Les données de démonstration du client permettent de parcourir l'interface sans configuration externe. Le store API utilise un jeu de données seed en mémoire pour le prototype ; la prochaine étape de production consiste à brancher le modèle sur SQLite/EF Core, l'authentification JWT et la persistance des imports/rapports.

## Principes produit

Les notes, projections et simulations sont des aides à la décision. Elles affichent leurs hypothèses et leur incertitude et ne sont jamais présentées comme des prédictions certaines.
