using System.Collections;
using System.Collections.Concurrent;
using System.Windows.Media;

namespace Lanceur;

/// <summary>Applications installées, classiques et Microsoft Store, lues dans le dossier virtuel « Applications » de Windows.</summary>
public static class AppSource
{
    public const string FolderPath = @"shell:AppsFolder\";

    private static readonly ConcurrentDictionary<string, ImageSource?> Icons = new();

    public static Task<List<SearchResult>> LoadAsync() => StaTask.Run(Load);

    /// <summary>L'application avec son icône, si elle est déjà chargée.</summary>
    public static SearchResult WithIcon(SearchResult app) => app with { Icon = Icons.GetValueOrDefault(app.Target) };

    public static bool IsIconLoaded(SearchResult app) => Icons.ContainsKey(app.Target);

    /// <summary>Charge les icônes des seules applications affichées : les charger toutes prendrait environ 25 Mo.</summary>
    public static Task LoadIconsAsync(IReadOnlyList<SearchResult> apps) => StaTask.Run(() =>
    {
        foreach (var app in apps) Icons.GetOrAdd(app.Target, id => ShellIcon.Load(FolderPath + id));
        return true;
    });

    private static List<SearchResult> Load()
    {
        object folder = Com.Call(Com.Create("Shell.Application"), "NameSpace", "shell:AppsFolder");
        var apps = new List<SearchResult>();
        foreach (object item in (IEnumerable)Com.Call(folder, "Items"))
        {
            apps.Add(new SearchResult(ResultKind.Application, (string)Com.Get(item, "Name"), "", (string)Com.Get(item, "Path")));
        }
        return apps;
    }
}
