namespace Lanceur.Tests;

[TestClass]
public class LikePatternTests
{
    [TestMethod]
    [DataRow("été", "[eéèêë]t[eéèêë]")]
    [DataRow("ETE", "[eéèêë]t[eéèêë]")]
    [DataRow("l'x", "l''x")]
    [DataRow("50%_[", "50[%][_][[]")]
    public void AcceptsAccentsAndEscapesSqlSymbols(string word, string expected) =>
        Assert.AreEqual(expected, LikePattern.From(word));
}
