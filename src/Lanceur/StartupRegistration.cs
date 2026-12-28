using Microsoft.Win32;

namespace Lanceur;

/// <summary>« Lancer au démarrage » : une valeur dans la clé Run de l'utilisateur.</summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Lanceur";

    /// <summary>Où Windows note les applications désactivées dans le Gestionnaire des tâches.</summary>
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>Faux aussi quand l'exe a été déplacé : l'ancienne valeur ne le lancerait plus.</summary>
    public static bool IsEnabled => Read(RunKey) as string == Command && !IsDisabledByWindows(Read(ApprovedKey));

    public static void Set(bool enabled)
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (!enabled)
        {
            run.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        run.SetValue(ValueName, Command);
        using var approved = Registry.CurrentUser.CreateSubKey(ApprovedKey);
        approved.DeleteValue(ValueName, throwOnMissingValue: false); // Sinon Windows continuerait d'ignorer la valeur.
    }

    /// <summary>Le premier octet est impair quand l'application est désactivée.</summary>
    public static bool IsDisabledByWindows(object? approval) => approval is byte[] { Length: > 0 } state && state[0] % 2 == 1;

    private static object? Read(string key) => Registry.GetValue($@"HKEY_CURRENT_USER\{key}", ValueName, null);
}
