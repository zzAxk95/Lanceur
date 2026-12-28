using System.Diagnostics;
using System.Windows;

namespace Lanceur;

/// <summary>Ce que font Entrée et Ctrl+Entrée.</summary>
public static class Launcher
{
    public static void Open(SearchResult result)
    {
        switch (result.Kind)
        {
            case ResultKind.Calculation: Clipboard.SetText(result.Target); break;
            case ResultKind.Application: OpenWithWindows(AppSource.FolderPath + result.Target); break;
            case ResultKind.File: OpenWithWindows(result.Target); break;
            case ResultKind.Web: OpenWithWindows(result.Target); break;
        }
    }

    /// <summary>Ouvre l'Explorateur avec le fichier sélectionné.</summary>
    public static void ShowInFolder(SearchResult file) =>
        Process.Start("explorer.exe", $"/select,\"{file.Target}\"");

    public static void OpenWithWindows(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
}
