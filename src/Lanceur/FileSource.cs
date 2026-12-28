using System.IO;

namespace Lanceur;

/// <summary>Fichiers et dossiers trouvés par leur nom dans l'index de recherche Windows.</summary>
public static class FileSource
{
    private const string ConnectionString = "Provider=Search.CollatorDSO;Extended Properties='Application=Windows';";

    public static Task<List<SearchResult>> FindAsync(string query, int count) => StaTask.Run(() => Find(query, count));

    private static List<SearchResult> Find(string query, int count)
    {
        var files = ReadPaths(BuildSql(query)).Select(ToResult);
        return Ranking.Best(query, files, int.MaxValue)
            .Where(file => Path.Exists(file.Target)) // L'index peut contenir des fichiers tout juste supprimés : ils ne doivent pas prendre la place des autres.
            .Take(count)
            .Select(file => file with { Icon = ShellIcon.Load(file.Target) })
            .ToList();
    }

    /// <summary>
    /// ItemUrl donne le vrai chemin, alors que ItemPathDisplay est traduit (C:\Utilisateurs) et ne s'ouvre pas.
    /// Les raccourcis .lnk sont exclus : ils doubleraient la liste des applications.
    /// </summary>
    private static string BuildSql(string query)
    {
        var nameFilters = Ranking.SplitWords(query).Select(word => $"AND System.FileName LIKE '%{LikePattern.From(word)}%'");
        return $"""
            SELECT TOP 200 System.ItemUrl FROM SystemIndex
            WHERE SCOPE='file:' AND System.ItemType <> '.lnk' {string.Join(' ', nameFilters)}
            ORDER BY System.DateModified DESC
            """;
    }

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
