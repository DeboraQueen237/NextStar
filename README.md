# NextStar · Career & Talent Management

**NextStar** est une plateforme professionnelle de gestion de carrière footballistique, de détection de talents explicable et de simulation tactique, construite en **C# / .NET 10**, **ASP.NET Core Minimal API (SQLite + EF Core)** et **Blazor WebAssembly PWA**.

---

## Signature & Marque de Fabrique : **NextStar Constellation™**

- **Avatars Footballistiques Type FIFA & Cartes Holographiques StarCard™** : chaque joueur possède un avatar vectoriel réaliste personnalisable (teint, 12 coiffures, barbes, 6 motifs de maillot dont *Constellation*, couleurs, numéro, accessoires/gants gardien) affiché dans une carte à paliers (**Supernova 90+**, **Très grand potentiel 80–89**, **Prometteur 70–79**, **Académie <70**) avec ses 6 statistiques clés (`VIT/TIR/PAS/DRI/TAC/PHY` ou `REF/ARR/JAP/SOR/PLA/DIS`).
- **Étoile StarScore™ à 5 Piliers** : SVG dynamique à 5 branches (*Technique, Physique, Mental, Tactique, Régularité*) remplies de 0 à 100 % — deux joueurs de même note globale affichent deux étoiles visuellement distinctes.
- **Explicabilité Totale** : décomposition en cascade (*Waterfall*), facteur d'âge transparent, marge d'incertitude (`±`), niveau de confiance, code ADN (`WG-SPD-DRI-92`), archétype avec règle affichée, Pulse de progression, projection 6/12 mois avec bande d'incertitude, joueurs similaires (cosinus centré), valeur cachée et plan d'entraînement priorisé.
- **NextStar Arena (4 modules intégrés)** :
  1. **Composition Optimale** (`4-3-3`, `4-4-2`, `4-2-3-1`, `3-5-2`, `5-3-2`) avec affectation optimale 2-opt, notes par ligne et échanges interactifs sur terrain.
  2. **Simulation Déterministe & Monte-Carlo (500 matchs)** : terrain 2D animé, vitesse `x1` à `x8`, graine reproductible, réglages tactiques en direct et conseils cliquables *« Appliquer et relancer »*.
  3. **Mode Jeu Type FIFA (60 FPS)** : match 2D jouable au clavier (`WASD`/`ZQSD`/Flèches, `Espace`=Passe, `X`=Tir, `C`=Profondeur, `Shift`=Sprint, `E`=Tacle, `R`/`Tab`=Changer de joueur) et au tactile mobile (D-Pad + boutons d'action), piloté par les vraies notes des joueurs.
  4. **Académie de Coaching** : scénarios tactiques chronométrés évalués sur 40 graines déterministes, CoachScore, badges et historique.

---

## Fonctionnalités Clés

| Module | Détails |
| --- | --- |
| **Tableau de bord** | KPIs avec sparklines, vitrine Cartes FIFA StarCard™, Pulse de progression, alertes urgentes et pépites Valeur Cachée. |
| **Joueurs & Carrière** | Vue Cartes FIFA / Vue Tableau Pro, CRUD complet, détection de doublons flous (Levenshtein), Studio Avatar FIFA, Chronologie vivante (clubs sans chevauchement, blessures, trophées), corbeille & restauration Admin, import CSV transactionnel, export Excel (`.xlsx`) et CSV. |
| **Mode Scout** | Formulaire mobile-first (sliders 1–10), poids du scout, dictée vocale (Web Speech API) et alerte automatique d'écart-type entre recruteurs. |
| **Comparaison** | Face-à-face dynamique entre n'importe quels joueurs, radar 5 piliers superposé, lecture synthétique, compatibilité d'effectif et export CSV. |
| **Statistiques** | Couverture et niveau moyen par poste, classement Pulse, matrice Valeur Cachée et disponibilité de l'effectif. |
| **Rapports Constellation** | Génération PDF bilingue (FR/EN) côté API via **QuestPDF**, export classeur académie via **ClosedXML**. |
| **Bilingue FR/EN & Thèmes** | Bascule instantanée **Français / English** et **Sombre / Clair / Système** depuis la barre supérieure et Paramètres (persistée dans `localStorage` et synchronisée via `Accept-Language`). |
| **Sécurité, Rôles & Audit** | Base **SQLite + EF Core**, authentification **JWT + BCrypt**, 4 rôles (`Admin`, `Recruiter`, `Coach`, `ReadOnly`), éditeur de pondérations (validation 100 %), journal d'audit append-only et sauvegarde SQLite `VACUUM INTO`. |

---

## Démarrage rapide

### Prérequis
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`dotnet --version` -> `10.x`)

### 1. Compiler et exécuter les tests
```powershell
dotnet restore NextStar.slnx
dotnet build NextStar.slnx
dotnet test NextStar.slnx
```

### 2. Lancer l'API et le Client WebAssembly
Dans un premier terminal (API + base SQLite `src/NextStar.Api/data/nextstar.db`) :
```powershell
dotnet run --project src/NextStar.Api --urls http://localhost:5234
```
Dans un second terminal (Client Blazor WebAssembly PWA) :
```powershell
dotnet run --project src/NextStar.Client --urls http://localhost:5277
```

Ouvrir ensuite **`http://localhost:5277`** dans votre navigateur.

### Comptes de démonstration (JWT)
| Rôle | Email | Mot de passe |
| --- | --- | --- |
| Administratrice | `admin@nextstar.app` | `NextStar2026!` |
| Recruteur / Scout | `scout@nextstar.app` | `NextStar2026!` |
| Entraîneur | `coach@nextstar.app` | `NextStar2026!` |
| Lecture seule | `viewer@nextstar.app` | `NextStar2026!` |

> Consultez également [GUIDE_UTILISATEUR.md](GUIDE_UTILISATEUR.md) pour le manuel détaillé pas à pas.

---

## Principes produit

NextStar est un outil d'aide à la décision : aucune note, projection ou simulation n'est présentée comme une prédiction certaine. Chaque résultat expose ses pondérations, ses hypothèses et sa marge d'incertitude.
