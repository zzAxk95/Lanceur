using System.ComponentModel;
using System.Windows.Media;

namespace Lanceur;

/// <summary>L'ordre des valeurs est l'ordre d'affichage.</summary>
public enum ResultKind { Calculation, Application, File, Web }

/// <param name="Target">Ce sur quoi agit Entrée : texte à copier, identifiant d'application, chemin ou adresse web.</param>
/// <param name="Icon">Icône Windows ; sans elle, l'affichage montre <see cref="Glyph"/>.</param>
public sealed record SearchResult(ResultKind Kind, string Title, string Subtitle, string Target, ImageSource? Icon = null)
{
    /// <summary>Symbole de la police « Segoe Fluent Icons ».</summary>
    public string Glyph => Kind switch
    {
        ResultKind.Calculation => "\uE8EF",
        ResultKind.Application => "\uECAA",
        ResultKind.File => "\uE8A5",
        ResultKind.Web => "\uE774",
        _ => throw new InvalidOperationException($"Type de résultat inconnu : {Kind}"),
    };

    public string Section => Kind switch
    {
        ResultKind.Calculation => "Calculatrice",
        ResultKind.Application => "Applications",
        ResultKind.File => "Fichiers et dossiers",
        ResultKind.Web => "Web",
        _ => throw new InvalidOperationException($"Type de résultat inconnu : {Kind}"),
    };

    /// <summary>Le calcul et la recherche web n'ont qu'une ligne chacun, dont le texte suit la frappe.</summary>
    public bool IsSameAs(SearchResult other) =>
        Kind == other.Kind && (Kind is ResultKind.Calculation or ResultKind.Web || Target == other.Target);
}

/// <summary>
/// Ligne affichée. Seule la première ligne d'une section porte un titre.
/// Son contenu change sur place : la remplacer couperait son animation en cours.
/// </summary>
public sealed class ResultRow(SearchResult result, string? header) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public SearchResult Result { get; private set; } = result;
    public string? Header { get; private set; } = header;

    /// <summary>Nom lu par les lecteurs d'écran.</summary>
    public override string ToString() => Result.Title;

    public void Show(SearchResult result, string? header)
    {
        if (result == Result && header == Header) return;
        (Result, Header) = (result, header);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // Sans nom : tout a pu changer.
    }

    public static List<ResultRow> From(IReadOnlyList<SearchResult> results) =>
        results.Select((result, i) => new ResultRow(result, i > 0 && results[i - 1].Kind == result.Kind ? null : result.Section)).ToList();
}
