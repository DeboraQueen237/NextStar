# Guide Utilisateur & Protocole Complet de Tests · NextStar Constellation™ Desktop v3.0

Bienvenue dans **NextStar Constellation™ Desktop v3.0**, votre application **100% native Windows Desktop (WPF)** dédiée à la gestion de carrière footballistique, au scouting explicable, au réseau social d'équipe et à la détection vidéo de jeunes talents par Intelligence Artificielle — conçue pour fonctionner de manière fluide **sans jamais faire surchauffer votre processeur (architecture Eco-CPU)**.

---

## 1. Installation & Démarrage sur Windows

### A. Installation via le Setup Bureau (`NextStarSetup.exe`)
1. Ouvrez le dossier `installer\` du projet et lancez **`NextStarSetup.exe`**.
2. Vérifiez le dossier cible (par défaut `%LOCALAPPDATA%\Programs\NextStar`) et cochez :
   - *Créer une icône de lancement sur le Bureau Windows*
   - *Ajouter NextStar Constellation Desktop au Menu Démarrer*
   - *Lancer l'application immédiatement après l'installation*
3. Cliquez sur **⚡ Installer NextStar Desktop** : l'application s'ouvre dans sa propre fenêtre Windows native (aucun navigateur web, aucun serveur local).
4. Pour régénérer l'installateur à tout moment en mode basse consommation CPU :
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\installer\build-installer.ps1
   ```
5. Pour désinstaller proprement : via *Paramètres Windows → Applications → NextStar Constellation Desktop* (ou `NextStarUninstall.exe --uninstall`). Vos données SQLite locales dans `%LOCALAPPDATA%\NextStar` sont préservées par sécurité.

### B. Lancement direct depuis le code source (Mode Eco-CPU)
```powershell
dotnet run --project src/NextStar.Desktop/NextStar.Desktop.csproj
```

---

## 2. Configuration de l'Intelligence Artificielle (`Vision AI™`)

L'analyse vidéo des jeunes talents fonctionne **immédiatement en 1 clic sans configuration** grâce au moteur local **NextStar Eco-Neural IA + OpenCV** (`< 100 ms`, zéro chauffe CPU).

Vous pouvez également connecter un moteur **Cloud Vision Multimodal** :
1. Ouvrez **Détection Vidéo IA** (ou **Paramètres & Thème**) puis cliquez sur **🤖 Moteur IA**.
2. Choisissez parmi :
   - `Auto` *(recommandé : utilise Gemini Vision ou OpenAI Vision si une clé est présente, sinon Eco-Neural IA en local)*
   - `Google Gemini Vision` (`gemini-2.5-flash` — renseignez votre clé `AIza...` ou la variable d'environnement `GEMINI_API_KEY`)
   - `OpenAI Vision` (`gpt-4o-mini` — renseignez votre clé `sk-...` ou la variable `OPENAI_API_KEY`)
   - `Ollama Local Vision` (`http://localhost:11434` / `llama3.2-vision`)
   - `EcoNeuralLocal` *(100% hors-ligne, ultra-rapide)*
3. Cliquez sur **Enregistrer la configuration IA**.

---

## 3. Protocole Complet de Tests Fonctionnels (Pas à Pas)

Suivez cette check-list pour tester l'intégralité des fonctionnalités Desktop :

### Test 1 — Changement interactif de Langue (`FR / EN`) et de Thème (`Sombre / Clair`)
1. Dans la barre supérieure, cliquez sur **`🇫🇷 FR → EN`** : toute l'interface (barre latérale, titres, cartes FIFA, piliers StarScore™, boutons, réseau social) bascule instantanément en anglais, accompagnée d'une notification toast en bas à droite. Recliquez pour revenir en français.
2. Cliquez sur **`☼ Clair`** puis **`☾ Sombre`** : vérifiez l'application immédiate du thème Clair Exécutif puis du thème Sombre Constellation.
3. Cliquez sur votre profil en bas à gauche de la barre latérale (`👑 ... ↻`) pour tester le basculement des rôles (*Administratrice → Chef Scout → Entraîneur Pro → Lecture seule*).

### Test 2 — Vrais Joueurs, Vraies Photos, Cartes FIFA & Avatars Personnalisables
1. Ouvrez **Joueurs & Carrières** : vérifiez l'affichage des **18 stars réelles** (*Lamine Yamal, Kylian Mbappé, Achraf Hakimi, Carlos Baleba, Jude Bellingham, Pau Cubarsí, Désiré Doué...*) avec leurs **vraies photos officielles**, notes FIFA 6 attributs, tendances Pulse (`↗`) et valeurs marchandes.
2. Basculez entre la vue **🃏 Cartes FIFA** et **▤ Tableau Pro**, filtrez par poste (*Ailier*, *Milieu défensif*) ou tapez `Cameroun` / `Baleba` dans la barre de recherche rapide en haut.
3. Cliquez sur une carte (ex. **Lamine Yamal** ou **Carlos Baleba**) pour ouvrir son **Dossier Constellation** :
   - Inspectez l'**Étoile Vectorielle 5 Piliers StarScore™**, la **Décomposition Waterfall** explicable, le **Plan d'Entraînement**, les **Projections à 6 & 12 mois**, la **Chronologie Vivante** et les **Joueurs Réels Similaires**.
   - Cliquez sur **`★ Évaluer`** pour saisir une nouvelle évaluation et voir le StarScore™ se recalculer immédiatement.
   - Cliquez sur **`✎ Photo & Profil`** : testez l'**éditeur interactif d'Avatar FIFA** (coiffure *afro / braids / fade*, barbe, motifs *stripes / hoop*, couleurs du maillot, numéro) ou choisissez une vraie photo `.jpg/.png` depuis votre PC.
   - Testez **`＋ Étape Carrière`** (vérifiez qu'une période qui chevauche une étape existante est bloquée par le validateur), **`🩹 Blessure`**, **`🏆 Trophée`**, puis **`📄 PDF Constellation`**.
   - Testez **`🗑 Archiver`** puis restaurez le joueur depuis l'onglet **`🗑 Corbeille`** de la liste des joueurs.

### Test 3 — Détection Vidéo de Jeunes Talents en 1 Clic & Prédiction Carrière (`Vision AI™`)
1. Ouvrez **Détection Vidéo IA** (`◉`).
2. Dans la barre **Démo en 1 Clic**, cliquez sur **`⚡ Pépite U16 US Torcy (#11)`** (ou **`🔥 Relayeur Coupe U20 Paris (#8)`**, ou chargez votre propre vidéo via **`📂 Charger une vidéo PC`**) :
   - La fiche du jeune joueur se préremplit automatiquement et la vidéo démarre avec le réticule **`FOCUS JOUEUR · SUIVI ACTIF`** sur le moniteur.
3. Laissez cochée l'option *Poster automatiquement la vidéo et le verdict IA sur le Réseau Social du club* puis cliquez sur **`🚀 LANCER LE SUIVI & LA DÉTECTION DE TALENT IA`**.
4. Vérifiez en moins d'une seconde (sans aucune chauffe CPU) l'apparition de la **Carte Verdict IA** :
   - **Pourcentage de Talent IA** (ex. `88.6%`) et badge **`💎 TALENT REMARQUABLE · GRAND AVENIR PRO`**.
   - **Trajectoire StarScore™ prédite** (*Actuel → +1 an → +3 ans → Pic Prime*), **Probabilité de belle carrière pro (`%`)**, **Valeur Prime estimée (`M€`)** et **Modèle pro le plus proche**.
   - Les **10 statistiques établies automatiquement** (*Vitesse, Endurance, Technique, Dribble, Passe, Tir, Vision, Tactique, Discipline, Régularité*).
5. Cliquez sur **`📄 PDF Vision AI™`** pour générer le rapport PDF officiel de détection.
6. Cliquez sur **`＋ Intégrer à l'Effectif & Créer sa Carrière`** : le jeune talent est immédiatement créé dans la base joueurs avec ses 10 statistiques IA et son dossier Constellation s'ouvre !

### Test 4 — Médiathèque Vidéo Football (`NextStar TV`)
1. Ouvrez **NextStar TV · Vidéos** (`▷`).
2. Filtrez par catégorie (*Jeunes talents*, *Actions de match*, *Démonstrations*, *Actualités Foot*).
3. Sélectionnez une vidéo et cliquez sur **`▶ Lire la vidéo`**, **`❤️`** pour aimer, ou **`🎯 ANALYSER CE TALENT PAR IA EN 1 CLIC`** pour basculer directement ce clip dans `Vision AI™`.
4. Cliquez sur **`＋ Importer une vidéo PC`** pour ajouter un fichier `.mp4` personnel à votre médiathèque.

### Test 5 — Réseau Social Football & Salons Vestiaire (`NextStar Pulse Social™`)
1. Ouvrez **Réseau Social & Club** (`◌`).
2. Vérifiez la présence des actualités football réelles, de votre publication automatique `Vision AI™` avec vidéo intégrée et badge `% Talent`, et cliquez sur **`↻ Sync Actu BBC Sport`** pour synchroniser les derniers articles en temps réel.
3. Cliquez sur **`❤️`**, **`🔥`**, **`★ Sauvegarder`** (puis vérifiez l'onglet **`★ Favoris`**), et ajoutez un commentaire avec `Entrée`.
4. Cliquez sur un hashtag tendance à droite (ex. `#CAFAwards2026` ou `#VisionAI`) pour filtrer le flux, et cliquez sur **`＋ Suivre / ✓ Suivi`** sur les académies partenaires (*EFBC Douala, La Masia U19, Campus PSG*).
5. Cliquez sur **`＋ Nouvelle publication`**, identifiez un joueur de l'effectif, joignez une image ou une vidéo et publiez : vérifiez le bouton cliquable `♟ Nom du Joueur →` sur la carte publiée.
6. Dans le panneau **Vestiaire & Salons d'Équipe** à droite, changez de salon (*Vestiaire Pro, Cellule Scouting, Staff Tactique, Suivi Carrière*) et envoyez un message instantané.

### Test 6 — Comparaison, Arena Tactique, Mini-Jeu FIFA & Paramètres
1. **Comparaison (`⇄`)** : comparez face-à-face deux cartes FIFA (ex. *Lamine Yamal* vs *Vinícius Júnior*) sur le radar superposé 5 piliers.
2. **Arena Tactique (`⚽`)** :
   - Testez l'**Optimiseur XI** (`4-3-3`, `4-2-3-1`, `3-5-2`), la **Simulation & Monte-Carlo (500 matchs)**, le **Mini-Jeu FIFA jouable** (`ZQSD / Flèches` pour bouger, `Espace` Passe, `X` Tir, `E` Tacle, `R` Changer — plafonné à 30 FPS Eco-CPU) et la **Coaching Academy**.
3. **Rapports (`▧`) & Paramètres (`⚙`)** :
   - Exportez le **Classeur Académie Excel (`.xlsx`)**.
   - Modifiez les **Pondérations StarScore™** d'un poste (vérifiez que l'enregistrement exige un total exact de `100%`), lancez une **Sauvegarde SQLite (`VACUUM`)** et consultez le **Journal d'Audit**.

---

## 4. Commandes de Tests Automatisés (Mode Eco-CPU `-m:1`)

Exécutez toute la suite de tests unitaires (Domaine, StarScore™, Validations, Suivi Vidéo OpenCV Eco-CPU, Vision AI™ et Moteur Arena) sans solliciter excessivement le processeur :

```powershell
dotnet build NextStar.slnx -c Release -m:1 /p:BuildInParallel=false
dotnet test NextStar.slnx -m:1
```
