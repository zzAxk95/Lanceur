namespace Lanceur;

/// <summary>Résultats calculés sur place, sans attente : calculatrice et recherche web.</summary>
public static class InstantSource
{
    public static IEnumerable<SearchResult> Calculate(string query)
    {
        if (Calculator.Evaluate(query) is not double value) return [];

        return double.IsFinite(value)
            ? [new(ResultKind.Calculation, Calculator.Format(value), "Entrée pour copier", Calculator.Format(value))]
            : [new(ResultKind.Calculation, "Calcul impossible", "Division par zéro ou nombre trop grand", "")];
    }

    public static SearchResult SearchWeb(string query)
    {
        var engine = Settings.WebEngine;
        return new(ResultKind.Web, $"Chercher « {query} » sur {engine.Name}", "", engine.SearchUrl + Uri.EscapeDataString(query));
    }
}
