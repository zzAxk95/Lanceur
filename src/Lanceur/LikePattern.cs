using System.Globalization;
using System.Text;

namespace Lanceur;

/// <summary>
/// Convertit un mot en motif SQL LIKE pour l'index Windows.
/// L'index distingue « e » et « é » : chaque lettre accepte donc ses variantes accentuées.
/// </summary>
public static class LikePattern
{
    public static string From(string word) => string.Concat(RemoveAccents(word).Select(ToSymbol));

    private static IEnumerable<char> RemoveAccents(string word) =>
        word.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);

    private static string ToSymbol(char c) => char.ToLowerInvariant(c) switch
    {
        'a' => "[aàâäáãå]",
        'c' => "[cç]",
        'e' => "[eéèêë]",
        'i' => "[iîïíì]",
        'n' => "[nñ]",
        'o' => "[oôöóòõ]",
        'u' => "[uùûüú]",
        'y' => "[yÿý]",
        '[' => "[[]",
        '%' => "[%]",
        '_' => "[_]",
        '\'' => "''",
        char other => other.ToString(),
    };
}
