using System.Collections.ObjectModel;

namespace Lanceur.Tests;

[TestClass]
public class ListSyncTests
{
    [TestMethod]
    [DataRow("", "abc", "abc")]
    [DataRow("abc", "", "")]
    [DataRow("abc", "ac", "")]
    [DataRow("ac", "abc", "b")]
    [DataRow("abc", "cba", "")]
    [DataRow("abc", "xcy", "xy")]
    public void ShowsWantedItemsAndReportsOnlyNewOnes(string before, string wanted, string expectedAdded)
    {
        var shown = new ObservableCollection<char>(before);

        var added = ListSync.Update(shown, wanted.ToList(), (a, b) => a == b, refresh: (_, _) => { });

        Assert.AreEqual(wanted, string.Concat(shown));
        Assert.AreEqual(expectedAdded, string.Concat(added));
    }

    [TestMethod]
    public void KeepsSameRowAndRefreshesItsContent()
    {
        var row = new ResultRow(new(ResultKind.Web, "avant", "", ""), "Web");
        var shown = new ObservableCollection<ResultRow> { row };
        int changes = 0;
        row.PropertyChanged += (_, _) => changes++;

        for (int i = 0; i < 2; i++) // La seconde fois, rien ne change : rien à redessiner.
        {
            var added = ListSync.Update(shown, [new(new(ResultKind.Web, "après", "", ""), null)],
                (a, b) => a.Result.IsSameAs(b.Result), refresh: (a, b) => a.Show(b.Result, b.Header));
            Assert.IsEmpty(added);
        }

        Assert.AreSame(row, shown.Single());
        Assert.AreEqual("après", row.Result.Title);
        Assert.IsNull(row.Header);
        Assert.AreEqual(1, changes);
    }
}
