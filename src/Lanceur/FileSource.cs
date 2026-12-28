using System.IO;

namespace Lanceur;

/// <summary>Fichiers et dossiers trouvés par leur nom dans l'index de recherche Windows.</summary>
public static class FileSource
{
    private const string ConnectionString = "Provider=Search.CollatorDSO;Extended Properties='Application=Windows';";

    public static Task<List<SearchResult>> FindAsync(string query, int count) => StaTask.Run(() => Find(query, count));

    private static List<SearchResult> Find(string query, int count)
    {
        var words = Ranking.SplitWords(query);
        var found = words.All(word => word.All(char.IsLetterOrDigit)) ? Keep(query, count, words.Select(StartsWord)) : [];
        if (found.Count < count) found = Keep(query, count, words.Select(ContainsText));
        return found.Select(file => file with { Icon = ShellIcon.Load(file.Target) }).ToList();
    }

    private static List<SearchResult> Keep(string query, int count, IEnumerable<string> nameFilters) =>
        Ranking.Best(query, ReadPaths(BuildSql(nameFilters)).Select(ToResult), int.MaxValue)
            .Where(file => Path.Exists(file.Target)) // L'index peut contenir des fichiers tout juste supprimés : ils ne doivent pas prendre la place des autres.
            .Take(count)
            .ToList();

    /// <summary>Début de mot : l'index y répond en un dixième de seconde.</summary>
    private static string StartsWord(string word) => $"CONTAINS(System.FileName, '\"{word}*\"')";

    /// <summary>N'importe où dans le nom : jusqu'à plusieurs secondes si beaucoup de fichiers correspondent, donc seulement quand le début de mot ne suffit pas.</summary>
    private static string ContainsText(string word) => $"System.FileName LIKE '%{LikePattern.From(word)}%'";

    /// <summary>
    /// ItemUrl donne le vrai chemin, alors que ItemPathDisplay est traduit (C:\Utilisateurs) et ne s'ouvre pas.
    /// Les raccourcis .lnk sont exclus : ils doubleraient la liste des applications.
    /// </summary>
    private static string BuildSql(IEnumerable<string> nameFilters) => $"""
        SELECT TOP 200 System.ItemUrl FROM SystemIndex
        WHERE SCOPE='file:' AND System.ItemType <> '.lnk' AND {string.Join(" AND ", nameFilters)}
        ORDER BY System.DateModified DESC
        """;

    private static List<string> ReadPaths(string sql)
    {
        object connection = Com.Create("ADODB.Connection");
        Com.Call(connection, "Open", ConnectionString);
        try
        {
            object rows = Com.Call(connection, "Execute", sql);
            if ((bool)Com.Get(rows, "EOF")) return [];
            return ((object[,])Com.Call(rows, "GetRows")).Cast<string>().Select(ToPath).ToList();
        }
        finally
        {
            Com.Call(connection, "Close");
        }
    }

    /// <summary>« file:C:/Users/x » devient « C:\Users\x ».</summary>
    private static string ToPath(string itemUrl) => itemUrl["file:".Length..].Replace('/', '\\');

    private static SearchResult ToResult(string path) =>
        new(ResultKind.File, Path.GetFileName(path), Path.GetDirectoryName(path) ?? "", path);
}
