# Guide Complet d'Utilisation & de Déploiement · NextStar Constellation

Bienvenue dans le guide officiel de **NextStar**, plateforme de gestion de carrière footballistique, de détection de talents et de simulation tactique.

---

## 1. Architecture du projet

```text
NextStar/
├─ src/
│  ├─ NextStar.Domain/         # Entités pures, enums, AvatarProfile FIFA, StarScoreResult
│  ├─ NextStar.Application/    # StarScoreCalculator, PlayerInsightsService, FluentValidation
│  ├─ NextStar.Infrastructure/ # EF Core SQLite (NextStarDbContext), QuestPDF, ClosedXML/CSV
│  ├─ NextStar.Engine/         # ArenaSimulator (Monte-Carlo), FormationOptimizer, CoachingAcademy
│  ├─ NextStar.Shared/         # Contrats DTO partagés API <-> Client
│  ├─ NextStar.Api/            # ASP.NET Core Minimal API, JWT + BCrypt, Serilog, SQLite VACUUM backup
│  └─ NextStar.Client/         # Blazor WebAssembly PWA, Design System Dark/Light, i18n FR/EN, Canvas 60 FPS
└─ tests/
   ├─ NextStar.Domain.Tests/
   ├─ NextStar.Application.Tests/
   └─ NextStar.Engine.Tests/
```

---

## 2. Lancer l'application en local

### Étape A — Lancer l'API backend (SQLite + QuestPDF + JWT)
```powershell
dotnet run --project src/NextStar.Api --urls http://localhost:5234
```
- Au premier démarrage, la base `src/NextStar.Api/data/nextstar.db` est créée automatiquement et pré-remplie avec **15 profils complets** (tous les postes couverts pour jouer immédiatement dans Arena), leurs évaluations historiques, performances, carrières, trophées, observations scouts et alertes.
- Vérification santé : `http://localhost:5234/api/health`.

### Étape B — Lancer l'interface Blazor WebAssembly
```powershell
dotnet run --project src/NextStar.Client --urls http://localhost:5277
```
- Ouvrez `http://localhost:5277`.
- **Résilience hybride** : si l'API est active, le badge latéral affiche `● SQLite API Live` et toutes les opérations persistent en base SQLite. Si vous ouvrez le client seul, il bascule automatiquement en `● PWA Local Engine` pour rester 100 % utilisable sans erreur.

---

## 3. Découvrir chaque module pas à pas

### 3.1 Barre supérieure & Navigation
- **Changement de langue (`🇫🇷 FR` / `🇬🇧 EN`)** : bascule immédiatement toute l'interface, les labels de postes, les archétypes, les conseils Arena et la langue des PDF générés.
- **Changement de thème (`☀️` / `🌙`)** : bascule instantanément entre le mode **Sombre (Midnight Constellation)** et le mode **Clair (Executive Stadium)**.
- **Recherche globale (`⌕`)** : recherche instantanée par nom, club, code ADN ou archétype.
- **Alertes (`🔔`)** : ouvre le tiroir d'alertes (blessures > 30 jours, fin de contrat < 90 jours, Pulse en baisse, divergence scout) avec bouton *Tout lire* et accès direct aux fiches.
- **Profil & Rôles** : cliquez sur votre avatar pour basculer entre **Admin**, **Recruteur**, **Entraîneur**, **Lecture seule** ou vous connecter via **JWT** (`admin@nextstar.app` / `NextStar2026!`).

### 3.2 Joueurs, Cartes FIFA StarCard™ & Studio Avatar
1. Ouvrez **Joueurs & Cartes** : basculez entre **Vue Cartes FIFA** et **Vue Tableau Pro**.
2. Cliquez sur **＋ Nouveau joueur** :
   - La détection de **doublons flous (Levenshtein)** vous avertit si un nom similaire existe déjà.
   - Personnalisez l'avatar FIFA (teint, 12 coiffures, barbe, motif de maillot, couleurs, numéro, bandeau/gants) ou cliquez sur **🎲 Générer aléatoirement**.
3. Cliquez sur n'importe quelle carte pour ouvrir la **Fiche Constellation** :
   - Inspectez l'**Étoile 5 Piliers StarScore™**, la décomposition Waterfall, le Radar et les projections 6/12 mois.
   - Ajoutez une **Nouvelle évaluation** (historique immuable), une étape de **Carrière** (validation anti-chevauchement), une **Blessure** ou un **Trophée**.
   - Téléchargez le **Rapport Constellation PDF** ou cliquez sur **✎ Modifier & Avatar**.
4. Utilisez **⇧ Importer CSV** (transaction atomique avec rapport d'erreurs ligne par ligne), **⇩ CSV**, **⇩ Excel** et l'onglet **🗑 Corbeille** (Admin) pour restaurer un joueur archivé.

### 3.3 Mode Scout (Terrain)
- Sélectionnez un joueur, ajustez les 4 sliders (Technique, Physique, Tactique, Mental), le poids du scout et utilisez **🎙 Dictée vocale** sur navigateur compatible (Chrome/Edge).
- Si plusieurs scouts évaluent un même joueur avec un écart-type ≥ 0,8, un badge d'alerte s'affiche automatiquement.

### 3.4 Comparaison & Statistiques
- Dans **Comparaison**, choisissez librement deux joueurs pour visualiser leurs **StarCards™**, leur **Radar superposé**, le tableau d'écarts et la compatibilité tactique, puis exportez en CSV.
- Dans **Statistiques**, consultez la profondeur par poste, le classement **Pulse** et la matrice **Valeur Cachée**.

### 3.5 NextStar Arena
1. **Composition Optimale** : choisissez votre formation (`4-3-3`, `4-4-2`, `4-2-3-1`, `3-5-2`, `5-3-2`), cliquez sur **⚡ Auto-Optimiser**, puis cliquez sur deux joueurs pour les permuter en direct.
2. **Simulation & Monte-Carlo** : cliquez sur **▶ Lancer la simulation**, ajustez la vitesse (`x1` à `x8`), le pressing, la hauteur de bloc et le tempo en direct. Testez les conseils tactiques via **⚡ Appliquer et relancer**.
3. **Mode Jeu FIFA (60 FPS)** : cliquez sur **▶ Coup d'envoi !**
   - **Clavier** : `WASD` / `ZQSD` / `↑↓←→` (Déplacement), `Espace` (Passe), `X` (Tir), `C` (Passe en profondeur), `Shift` (Sprint), `E` (Tacle), `R` / `Tab` (Changer de joueur).
   - **Mobile / Souris** : utilisez le D-Pad et les boutons d'action situés sous le terrain.
4. **Académie de Coaching** : sélectionnez un scénario tactique, choisissez formation, style, curseurs et remplacement, puis validez pour obtenir votre **CoachScore** (évalué sur 40 graines) et débloquer vos badges.

### 3.6 Paramètres & Administration
- Ajustez les **pondérations StarScore™ par poste** (validation en direct à 100 % exact) et observez le recalcul immédiat sur toute la base.
- Consultez le **Journal d'audit** et déclenchez une **Sauvegarde SQLite (`VACUUM INTO`)** en un clic.

---

## 4. Tests & Qualité

Pour exécuter l'ensemble des tests unitaires (Domaine, Algorithme StarScore/Insights, Moteur Arena/Monte-Carlo/Coaching) :
```powershell
dotnet test NextStar.slnx
```
