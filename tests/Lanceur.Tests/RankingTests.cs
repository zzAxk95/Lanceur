namespace Lanceur.Tests;

[TestClass]
public class RankingTests
{
    [TestMethod]
    [DataRow("word", "Word", 0)]
    [DataRow("wor", "Word", 1)]
    [DataRow("code", "Visual Studio Code", 2)]
    [DataRow("studio c", "Visual Studio Code", 2)]
    [DataRow("rapport", "2026_rapport.pdf", 2)]
    [DataRow("pad", "Notepad", 3)]
    [DataRow("code visual", "Visual Studio Code", 4)]
    [DataRow("parametres", "Paramètres", 0)]
    [DataRow("PARAMÈ", "Paramètres", 1)]
    public void ScoresFromExactToScattered(string query, string name, int expected) =>
        Assert.AreEqual(expected, Ranking.Score(query, name));

    [TestMethod]
    [DataRow("excel", "Word")]
    [DataRow("visual excel", "Visual Studio Code")]
    public void ScoreIsNullWithoutMatch(string query, string name) =>
        Assert.IsNull(Ranking.Score(query, name));

    [TestMethod]
    public void BestSortsByScoreThenShortestName()
    {
        var apps = new[] { App("Notepad"), App("Pad Manager"), App("iPad"), App("My Pad"), App("Pad"), App("Excel") };

        var titles = Ranking.Best("pad", apps, count: 10).Select(app => app.Title).ToArray();

        CollectionAssert.AreEqual(new[] { "Pad", "Pad Manager", "My Pad", "iPad", "Notepad" }, titles);
    }

    [TestMethod]
    public void BestRespectsLimit() =>
        Assert.HasCount(2, Ranking.Best("a", [App("a"), App("ab"), App("abc")], count: 2));

    [TestMethod]
    public void DisplayOrderIsCalculationApplicationsFilesWeb()
    {
        SearchResult[] shuffled =
        [
            Result(ResultKind.Web, "web"),
            Result(ResultKind.File, "fichier 1"),
            Result(ResultKind.Application, "app 1"),
            Result(ResultKind.File, "fichier 2"),
            Result(ResultKind.Calculation, "84"),
            Result(ResultKind.Application, "app 2"),
        ];

        var titles = Ranking.InDisplayOrder(shuffled).Select(result => result.Title).ToArray();

        CollectionAssert.AreEqual(new[] { "84", "app 1", "app 2", "fichier 1", "fichier 2", "web" }, titles);
    }

    private static SearchResult App(string title) => Result(ResultKind.Application, title);

    private static SearchResult Result(ResultKind kind, string title) => new(kind, title, "", title);
}
