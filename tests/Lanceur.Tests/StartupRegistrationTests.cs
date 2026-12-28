namespace Lanceur.Tests;

[TestClass]
public class StartupRegistrationTests
{
    [TestMethod]
    [DataRow((byte)2, false)]
    [DataRow((byte)6, false)]
    [DataRow((byte)3, true)]
    [DataRow((byte)7, true)]
    public void LitLaDecisionDuGestionnaireDesTaches(byte first, bool isDisabled) =>
        Assert.AreEqual(isDisabled, StartupRegistration.IsDisabledByWindows(new byte[] { first, 0, 0 }));

    [TestMethod]
    public void SansDecisionLeDemarrageEstPermis() => Assert.IsFalse(StartupRegistration.IsDisabledByWindows(null));
}
