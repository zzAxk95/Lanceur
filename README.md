# Lanceur

Barre de recherche pour Windows 11, ouverte avec **Alt+Espace**. C#, WPF, .NET 10, aucune dépendance (sauf MSTest pour les tests).

Elle cherche dans les applications et les fichiers, calcule, et propose une recherche web. Son verre flouté suit le thème clair ou sombre de Windows.

## Installer

1. Télécharger `Lanceur.exe` dans les Releases du dépôt (68 Mo, rien d'autre à installer).
2. Le lancer : une icône apparaît près de l'horloge. Windows peut avertir que l'éditeur est inconnu, car le programme n'est pas signé.
3. Cliquer sur l'icône pour ouvrir les réglages : démarrage avec Windows, raccourci, moteur de recherche web.

Ranger `Lanceur.exe` à sa place définitive avant d'activer le démarrage avec Windows : s'il est déplacé, il faut le réactiver.

## Raccourcis

| Touche | Effet |
|---|---|
| Alt+Espace (modifiable) | Ouvre ou ferme la barre |
| ↑ ↓ | Change de résultat |
| Entrée | Ouvre le résultat, ou copie le calcul |
| Ctrl+Entrée | Affiche le fichier dans son dossier |
| Échap, clic ailleurs | Ferme la barre |

## Modifier le code

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0).

Tester :

```powershell
dotnet test
```

Créer `publish\Lanceur.exe` (quitter Lanceur avant) :

```powershell
dotnet publish src\Lanceur -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o publish
```

Cet exe pèse 27 Mo mais a besoin du .NET 10 Desktop Runtime. Celui des Releases le contient :

```powershell
dotnet publish src\Lanceur -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish-release
```

## Où changer quoi

| Fichier | Rôle |
|---|---|
| `Calculator.cs` | Calculs |
| `Ranking.cs` | Classement et ordre des résultats |
| `AppSource.cs`, `FileSource.cs`, `InstantSource.cs` | Sources de résultats |
| `Settings.cs`, `SettingsWindow.xaml` et `.cs` | Réglages, raccourcis et moteurs web proposés |
| `SearchWindow.xaml` et `.cs` | Barre, clavier, liste |
| `Glass.cs` | Verre liquide : flou, teinte, bord épais, reflet qui passe, ombre |
| `Motion.cs` | Durées et courbe des animations |
| `Ouverture.wav` | Son joué à l'ouverture de la barre, fabriqué avec Earshot |
| `ListSync.cs` | Mise à jour de la liste sans la recréer |
| `WindowStyling.cs` | Couleurs du texte, thème, position |
| `HotKey.cs`, `TrayIcon.cs`, `StartupRegistration.cs` | Raccourci, icône, démarrage |

## Mémoire

Environ 45 Mo au repos et 57 Mo après usage (mémoire privée, mesurée sur un PC avec 88 applications). Trois choix y contribuent :

- seules les icônes affichées sont chargées (`AppSource.cs`) ;
- le texte est dessiné sans la carte graphique (`App.xaml.cs`), le verre étant animé par Windows ;
- la mémoire est rendue à chaque fermeture de la barre (`SearchWindow.xaml.cs`).

## Limites voulues

- Les fichiers sont cherchés par leur nom, dans les seuls dossiers indexés par Windows.
- Les raccourcis `.lnk` sont exclus des fichiers : ils doubleraient les applications.
- Une icône que Windows ne fournit pas est remplacée par un symbole générique.

## Licence

[MIT](LICENSE) : utilisation, modification et partage libres. Programme d'origine : dxwyy.
