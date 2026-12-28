# Lanceur

Barre de recherche pour Windows 11, ouverte avec **Alt+Espace**. C#, WPF, .NET 10, une seule dépendance, Whisper, pour la dictée (et MSTest pour les tests).

Elle cherche dans les applications et les fichiers, calcule, et propose une recherche web. Son verre flouté suit le thème clair ou sombre de Windows.

## Installer

1. Installer le [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).
2. Télécharger `Lanceur.zip` dans les Releases du dépôt (environ 900 Mo, modèle de dictée compris) et l'extraire en entier.
3. Lancer `Lanceur.exe` : une icône apparaît près de l'horloge. Windows peut avertir que l'éditeur est inconnu, car le programme n'est pas signé.
4. Cliquer sur l'icône pour ouvrir les réglages : démarrage avec Windows, raccourci, moteur de recherche web.

Ranger le dossier à sa place définitive avant d'activer le démarrage avec Windows : s'il est déplacé, il faut le réactiver.

## Raccourcis

| Touche | Effet |
|---|---|
| Alt+Espace (modifiable) | Ouvre ou ferme la barre |
| ↑ ↓ | Change de résultat |
| Entrée | Ouvre le résultat, ou copie le calcul |
| Ctrl+D, bouton micro | Dicte la recherche ; à nouveau pour terminer |
| Ctrl+Entrée | Affiche le fichier dans son dossier |
| Échap, clic ailleurs | Ferme la barre |

## Dictée

La voix est transcrite sur ce PC par Whisper (paquets `Whisper.net`). Le modèle `ggml-large-v3-turbo-q8_0.bin` (874 Mo, https://huggingface.co/ggerganov/whisper.cpp) et le dossier `runtimes` doivent rester à côté de `Lanceur.exe`. Il tourne sur la carte graphique (Vulkan) et n'occupe la mémoire que pendant la dictée. Sans carte graphique récente, la dictée est lente. Le micro écouté est celui par défaut de Windows (Paramètres > Système > Son > Entrée). La langue se choisit dans les réglages.

## Modifier le code

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), qui contient aussi le Runtime.

Tester :

```powershell
dotnet test
```

Créer `publish\Lanceur.exe` (quitter Lanceur avant) :

```powershell
dotnet publish src\Lanceur -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o publish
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
| `Dictation.cs`, `Microphone.cs`, `Phrase.cs`, `VoiceText.cs` | Dictée vocale, micro, détection de la voix, animation des lettres dictées |
| `Ouverture.wav`, `Ecoute.wav` | Sons joués à l'ouverture de la barre et au début de l'écoute, fabriqués avec Earshot |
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

[MIT](LICENSE) : utilisation, modification et partage libres. Programme d'origine : dxwyy. Whisper, son modèle et Whisper.net sont aussi sous licence MIT ([OpenAI](https://github.com/openai/whisper/blob/main/LICENSE), [whisper.cpp](https://github.com/ggml-org/whisper.cpp/blob/master/LICENSE), [Whisper.net](https://github.com/sandrohanea/whisper.net/blob/main/LICENSE)).
