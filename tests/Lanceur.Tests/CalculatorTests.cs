using System.Globalization;

namespace Lanceur.Tests;

[TestClass]
public class CalculatorTests
{
    [TestMethod]
    [DataRow("12*(3+4)", 84)]
    [DataRow("2+3*4", 14)]
    [DataRow("10-2-3", 5)]
    [DataRow("100/10/2", 5)]
    [DataRow("2^3^2", 512)]
    [DataRow("-2^2", -4)]
    [DataRow("2^-1", 0.5)]
    [DataRow("2*-3", -6)]
    [DataRow("-(4+1)", -5)]
    [DataRow("20%*50", 10)]
    [DataRow("1,5*2", 3)]
    [DataRow("1.5*2", 3)]
    [DataRow(" 1 000 + 1 ", 1001)]
    [DataRow("6×7", 42)]
    [DataRow("9÷3", 3)]
    public void Evaluates(string input, double expected) =>
        Assert.AreEqual(expected, Calculator.Evaluate(input)!.Value, 1e-12);

    [TestMethod]
    [DataRow("")]
    [DataRow("2024")]
    [DataRow("-5")]
    [DataRow("(5)")]
    [DataRow("12+")]
    [DataRow("(1+2")]
    [DataRow("1+2)")]
    [DataRow("1..2+3")]
    [DataRow("7-Zip")]
    [DataRow("notepad++")]
    [DataRow("C:/")]
    public void IgnoresTextThatIsNotACalculation(string input) =>
        Assert.IsNull(Calculator.Evaluate(input));

    [TestMethod]
    [DataRow("1/0")]
    [DataRow("0/0")]
    [DataRow("9^999")]
    public void ReportsImpossibleCalculationAsNonFinite(string input) =>
        Assert.IsFalse(double.IsFinite(Calculator.Evaluate(input)!.Value));

    [TestMethod]
    public void FormatHidesRoundingErrorsAndUsesLocalDecimalSeparator()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        Assert.AreEqual("0,3", Calculator.Format(Calculator.Evaluate("0,1+0,2")!.Value));
    }
}
