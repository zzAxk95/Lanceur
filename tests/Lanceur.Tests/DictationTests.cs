namespace Lanceur.Tests;

[TestClass]
public class DictationTests
{
    [TestMethod]
    [DataRow("Calculatrice.", "Calculatrice")]
    [DataRow(" Quel temps fait-il ? ", "Quel temps fait-il ?")]
    [DataRow("1.5 plus 2.", "1.5 plus 2")]
    [DataRow("...", "")]
    public void RetireLePointFinal(string heard, string expected) => Assert.AreEqual(expected, Dictation.ToQuery(heard, 200));

    [TestMethod]
    [DataRow(" [Musique]", "")]
    [DataRow("...", "")]
    [DataRow("Sous-titrage ST' 501", "")]
    [DataRow(" Calculatrice", "Calculatrice")]
    public void OublieLesBruits(string heard, string expected) => Assert.AreEqual(expected, Dictation.Clean(heard));

    [TestMethod]
    public void RespecteLaLongueurMaximale() => Assert.AreEqual("abc", Dictation.ToQuery("abcdef", 3));

    [TestMethod]
    [DataRow("", "bon", 0)]
    [DataRow("bon", "bonjour", 3)]
    [DataRow("bon jour", "bonjour", 3)]
    [DataRow("bonjour", "bon", 3)]
    public void SeulesLesLettresNouvellesSontAnimees(string before, string after, int kept) =>
        Assert.AreEqual(kept, VoiceText.CommonStart(before, after));
}
