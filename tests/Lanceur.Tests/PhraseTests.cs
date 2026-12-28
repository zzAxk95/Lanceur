namespace Lanceur.Tests;

[TestClass]
public class PhraseTests
{
    private static float[] Sound(double seconds, float volume) => Enumerable.Repeat(volume, (int)(seconds * Microphone.SampleRate)).ToArray();

    [TestMethod]
    public void LeBruitDeFondNestPasUneVoix()
    {
        var phrase = new Phrase();
        phrase.Add(Sound(3, 0.004f));
        Assert.IsFalse(phrase.HasVoice);
        Assert.AreEqual(3, phrase.Silence.TotalSeconds, 0.01);
        Assert.AreEqual(0.5, phrase.Length.TotalSeconds, 0.01);
    }

    [TestMethod]
    public void LaVoixEstEntendueDesLeDebut()
    {
        var phrase = new Phrase();
        phrase.Add(Sound(0.3, 0.1f));
        Assert.IsTrue(phrase.HasVoice);
        phrase.Add(Sound(1, 0.001f));
        Assert.AreEqual(1, phrase.Silence.TotalSeconds, 0.01);
        Assert.AreEqual(1.3, phrase.Length.TotalSeconds, 0.01);
    }

    [TestMethod]
    public void UnClicNestPasUneVoix()
    {
        var phrase = new Phrase();
        phrase.Add(Sound(1, 0.001f));
        phrase.Add(Sound(0.1, 0.5f));
        phrase.Add(Sound(1, 0.001f));
        Assert.IsFalse(phrase.HasVoice);
    }

    [TestMethod]
    public void LeSilenceContinueApresUnePhrase()
    {
        var phrase = new Phrase();
        phrase.Add(Sound(1, 0.1f));
        phrase.Add(Sound(1, 0.001f));
        phrase.Restart();
        phrase.Add(Sound(1, 0.001f));
        Assert.IsFalse(phrase.HasVoice);
        Assert.AreEqual(2, phrase.Silence.TotalSeconds, 0.01);
    }
}
