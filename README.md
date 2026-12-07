# NextStar Constellation™ Desktop v3.0

**Application Native Windows Desktop (100% WPF · `.NET 10 Windows` · Zéro interface web)** dédiée à la **gestion de carrière footballistique**, au **scouting explicable StarScore™**, à la **détection vidéo de jeunes talents par Intelligence Artificielle (`Vision AI™`)**, à la **médiathèque football (`NextStar TV`)** et au **réseau social de club (`Pulse Social™`)**.

---

## Signature & Architecture 100% Desktop (Eco-CPU)

- **100% Application de Bureau Native Windows (WPF)** : aucune interface web, aucun serveur HTTP local, aucun navigateur requis.
- **Installateur Graphique Windows Natif (`installer/NextStarSetup.exe`)** : assistant d'installation de bureau moderne qui installe l'application dans `%LOCALAPPDATA%\Programs\NextStar`, crée les raccourcis **Bureau** et **Menu Démarrer**, enregistre la désinstallation dans Windows (*Applications & Fonctionnalités*) et lance l'application.
- **Conception Eco-CPU (Zéro surchauffe processeur)** :
  - Échantillonnage vidéo intelligent plafonné à **28 images clés basse consommation (`160x90`)** avec suivi cinématique OpenCV en **moins de 100 ms**.
  - Boucle de jeu Arena plafonnée à **30 FPS (`DispatcherTimer`)** et mise en veille automatique (`0% CPU`) dès que l'utilisateur quitte l'écran ou met en pause.
  - Lecteurs vidéo natifs en mode manuel (aucun décodage vidéo en arrière-plan).

---

## Fonctionnalités Clés

### 1. Gestion des Joueurs, Carrières & StarScore™ Constellation (Mission Première)
- **18 Footballeurs Réels préchargés avec leurs vraies photographies officielles** (*Lamine Yamal, Kylian Mbappé, Achraf Hakimi, Carlos Baleba, Jude Bellingham, Vinícius Júnior, Erling Haaland, Désiré Doué, Warren Zaïre-Emery, Pau Cubarsí, Estêvão Willian, Endrick, Kobbie Mainoo, Leny Yoro, Gianluigi Donnarumma, Mike Maignan, Ademola Lookman, Serhou Guirassy*) et contexte d'actualité 2026/2027.
- **Double signature visuelle** : vraies photos portrait officielles **et** éditeur interactif d'**Avatar FIFA Vectoriel** (coiffure, barbe, couleurs et motifs du maillot, numéro) sur des **Cartes Holographiques FIFA StarCard™**.
- **Étoile Vectorielle 5 Piliers StarScore™** (*Technique, Physique, Mental, Tactique, Régularité*) + **Décomposition explicable Waterfall** (critère × pondération = contribution exacte) + **Indice Pulse**, **Projections à 6 et 12 mois**, **Joueurs réels similaires (cosinus)** et **Plan d'entraînement ciblé**.
- **Gestion complète de carrière** : CRUD joueur avec anti-doublon flou, étapes de carrière sans chevauchement, suivi médical des blessures, palmarès/trophées, observations Mode Scout avec alerte de divergence, corbeille avec restauration, journal d'audit SQLite, sauvegarde atomique `VACUUM INTO`, exports **PDF QuestPDF**, **Excel (.xlsx ClosedXML)** et **import/export CSV**.

### 2. Détection de Talents Vidéo par IA en 1 Clic (`NextStar Vision AI™`)
- Chargez en **1 clic** l'une des séquences réelles intégrées (match U16 US Torcy, Coupe U20 Paris, Coupe du Monde FIFA U-17) ou importez n'importe quelle vidéo `.mp4 / .mov / .avi / .mkv` depuis votre PC.
- **Analyse IA Hybride Multimodale** :
  - **Cloud Vision IA** : compatible **Google Gemini Vision (`gemini-2.5-flash`)** et **OpenAI Vision (`gpt-4o-mini`)** sur les images clés extraites + télémétrie OpenCV, ou **Ollama Vision** en local.
  - **NextStar Eco-Neural IA (Local · Sans clé API · 0% Surchauffe)** : moteur embarqué actif immédiatement hors-ligne ou en relais automatique.
- **Verdict complet** : verrouillage visuel du joueur (*Target Lock-On HUD*), établissement automatique des **10 statistiques**, **Pourcentage de Talent (`%`)**, badge **Talent Remarquable**, prédiction de progression (**Actuel → +1 an → +3 ans → Prime**), **Probabilité de belle carrière pro (`%`)**, **Valeur marchande Prime estimée (`€`)**, **Footballeur pro le plus proche**, publication automatique sur le réseau social, **export PDF Vision AI™** et **intégration en 1 clic dans l'effectif & suivi de carrière**.

### 3. Réseau Social Football & Vestiaire d'Équipe (`NextStar Pulse Social™`)
- Fil interactif par canaux (*Tout, Actualités, Pépites, Vestiaire, Mercato, Favoris*) avec synchronisation en direct du flux RSS **BBC Sport Football**.
- Publication de posts avec **identification d'un joueur de l'effectif**, **photos/vidéos**, `#hashtags` tendances cliquables, réactions (`❤️`, `🔥`), sauvegarde en favoris (`★`) et fil de commentaires.
- **Salons de discussion d'équipe** (*Vestiaire Pro, Cellule Scouting, Staff Tactique, Suivi Carrière*) et suivi de clubs/académies partenaires (*EFBC Douala, La Masia U19, Campus PSG, Chelsea Cobham*).

### 4. Médiathèque Vidéo (`NextStar TV`) & Arena Tactique
- **NextStar TV** : vidéos réelles de jeunes talents en action, extraits FIFA U-17 World Cup, coulisses Premier League, import de vidéos locales et bascule en 1 clic vers `Vision AI™`.
- **Arena Tactique** : optimiseur d'équipe sur terrain vectoriel, simulateur Monte-Carlo (500 matchs), **mini-jeu FIFA jouable au clavier/souris** (`ZQSD/Flèches`, `Espace` Passe, `X` Tir, `E` Tacle, `R` Changer) et **Coaching Academy**.
- **Bilingue FR / EN & Thème Sombre / Clair interactifs** : changement instantané en direct depuis la barre supérieure ou l'écran Paramètres, avec persistance locale.

---

## Installation & Lancement Rapide

### Option A — Via l'Installateur Graphique Windows (`NextStarSetup.exe`)
Double-cliquez sur **`installer\NextStarSetup.exe`** (ou régénérez-le via `powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1`), choisissez vos options de raccourcis Bureau / Menu Démarrer et cliquez sur **Installer NextStar Desktop**.

### Option B — En ligne de commande développeur (Eco-CPU `-m:1`)
Prérequis : **Windows 10/11 (x64)** et **.NET 10 SDK**.

```powershell
dotnet build NextStar.slnx -m:1 /p:BuildInParallel=false
dotnet test NextStar.slnx -m:1
dotnet run --project src/NextStar.Desktop/NextStar.Desktop.csproj
```

---

## Structure de la Solution Clean Architecture

- `src/NextStar.Domain` : Entités métier, profils d'avatars FIFA, modèles sociaux et rapports vidéo IA.
- `src/NextStar.Application` : Calculateur explicable `StarScoreCalculator`, `PlayerInsightsService`, suivi vidéo Eco-CPU `VideoFrameAnalysisService`, `VideoTalentAnalyzerService` et connecteur IA multimodal `AiScoutingProviderService`.
- `src/NextStar.Engine` : Moteur déterministe `ArenaSimulator`, Monte-Carlo, `FormationOptimizer` et `CoachingAcademyEngine`.
- `src/NextStar.Infrastructure` : Persistance SQLite EF Core (`nextstar_desktop_v3.db`), générateur PDF `ConstellationPdfGenerator` (QuestPDF), `ExcelCsvService` (ClosedXML) et `NextStarDesktopRepository`.
- `src/NextStar.Desktop` : Application native Windows WPF (vues Constellation, Cartes FIFA, Vision AI™, Pulse Social™, NextStar TV, Arena).
- `src/NextStar.Installer` : Assistant graphique Windows Setup & Désinstallateur (`NextStarSetup.exe`).
- `tests/` : Suites de tests unitaires xUnit (`NextStar.Domain.Tests`, `NextStar.Application.Tests`, `NextStar.Engine.Tests`).

Consultez **[GUIDE_UTILISATEUR.md](GUIDE_UTILISATEUR.md)** pour le guide complet d'utilisation et le protocole détaillé de tests.
