using Microsoft.Win32;

namespace Lanceur;

public sealed record Shortcut(string Name, uint Modifiers)
{
    /// <summary>Toujours avec Espace. Le premier est celui par défaut.</summary>
    public static readonly IReadOnlyList<Shortcut> All =
    [
        new("Alt+Espace", Native.MOD_ALT),
        new("Ctrl+Espace", Native.MOD_CONTROL),
        new("Ctrl+Maj+Espace", Native.MOD_CONTROL | Native.MOD_SHIFT),
    ];
}

public sealed record WebEngine(string Name, string SearchUrl)
{
    /// <summary>Le premier est celui par défaut.</summary>
    public static readonly IReadOnlyList<WebEngine> All =
    [
        new("Google", "https://www.google.com/search?q="),
        new("DuckDuckGo", "https://duckduckgo.com/?q="),
        new("Bing", "https://www.bing.com/search?q="),
        new("Qwant", "https://www.qwant.com/?q="),
    ];
}

/// <summary>Choix de l'utilisateur, gardés dans le Registre. Une valeur absente ou inconnue donne le choix par défaut.</summary>
public static class Settings
{
    private const string Key = @"HKEY_CURRENT_USER\Software\Lanceur";

    public static Shortcut Shortcut
    {
        get => Shortcut.All.FirstOrDefault(item => item.Name == Read("Raccourci")) ?? Shortcut.All[0];
        set => Registry.SetValue(Key, "Raccourci", value.Name);
    }

    public static WebEngine WebEngine
    {
        get => WebEngine.All.FirstOrDefault(item => item.Name == Read("MoteurWeb")) ?? WebEngine.All[0];
        set => Registry.SetValue(Key, "MoteurWeb", value.Name);
    }

    /// <summary>Le français d'abord, comme l'interface. </summary>
    public static DictationLanguage DictationLanguage
    {
        get
        {
            var all = Lanceur.DictationLanguage.All;
            return all.FirstOrDefault(item => item.Tag == Read("LangueDictee")) ?? all[0];
        }
        set => Registry.SetValue(Key, "LangueDictee", value.Tag);
    }

    private static string? Read(string name) => Registry.GetValue(Key, name, null) as string;
}
