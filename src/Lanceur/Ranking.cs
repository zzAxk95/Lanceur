using System.Globalization;

namespace Lanceur;

/// <summary>Classe les résultats. Majuscules et accents sont ignorés.</summary>
public static class Ranking
{
    private const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    private static readonly CompareInfo Comparer = CultureInfo.InvariantCulture.CompareInfo;

    /// <summary>Du meilleur au moins bon : 0 nom exact, 1 début du nom, 2 début d'un mot, 3 milieu d'un mot, 4 mots dispersés. Null : aucun rapport.</summary>
    public static int? Score(string query, string name)
    {
        if (Comparer.Compare(name, query, Loose) == 0) return 0;
        if (Comparer.IsPrefix(name, query, Loose)) return 1;
        if (StartsAnyWord(query, name)) return 2;
        if (Contains(name, query)) return 3;
        if (SplitWords(query).All(word => Contains(name, word))) return 4;
        return null;
    }

    /// <summary>Garde les <paramref name="count"/> meilleurs. À score égal, le nom le plus court passe devant.</summary>
    public static List<SearchResult> Best(string query, IEnumerable<SearchResult> candidates, int count) =>
        candidates
            .Select(result => (result, score: Score(query, result.Title)))
            .Where(item => item.score is not null)
            .OrderBy(item => item.score)
            .ThenBy(item => item.result.Title.Length)
            .ThenBy(item => item.result.Title, StringComparer.CurrentCultureIgnoreCase)
            .Take(count)
            .Select(item => item.result)
            .ToList();

    /// <summary>Calculatrice, applications, fichiers, web. L'ordre interne de chaque groupe est conservé.</summary>
    public static List<SearchResult> InDisplayOrder(IEnumerable<SearchResult> results) =>
        results.OrderBy(result => result.Kind).ToList();

    public static string[] SplitWords(string query) =>
        query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static bool Contains(string name, string text) => Comparer.IndexOf(name, text, Loose) >= 0;

    private static bool StartsAnyWord(string query, string name) =>
        Enumerable.Range(1, Math.Max(0, name.Length - 1))
            .Where(i => !char.IsLetterOrDigit(name[i - 1]) && char.IsLetterOrDigit(name[i]))
            .Any(i => Comparer.IsPrefix(name.AsSpan(i), query, Loose));
}
