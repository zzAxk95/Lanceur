using System.Globalization;

namespace Lanceur;

/// <summary>
/// Évalue une expression : + - * / ^ %, parenthèses, virgule ou point décimal.
/// Grammaire, de la priorité la plus faible à la plus forte :
///   somme     = produit (('+' | '-') produit)*
///   produit   = signe (('*' | '/') signe)*
///   signe     = ('+' | '-') signe | puissance
///   puissance = pourcent ('^' signe)?
///   pourcent  = atome '%'*
///   atome     = nombre | '(' somme ')'
/// </summary>
public sealed class Calculator
{
    private readonly string _text;
    private int _position;
    private bool _hasOperator;

    private Calculator(string text) => _text = text;

    /// <summary>
    /// Renvoie null si le texte n'est pas un calcul complet (« 7-Zip », « 2024 », « 12+ »).
    /// Une division par zéro renvoie une valeur non finie.
    /// </summary>
    public static double? Evaluate(string input)
    {
        var calculator = new Calculator(Normalize(input));
        try
        {
            double value = calculator.ReadSum();
            bool isCalculation = calculator._hasOperator && calculator.IsAtEnd;
            return isCalculation ? value : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>15 chiffres significatifs : masque les erreurs d'arrondi (0,1+0,2 donne 0,3).</summary>
    public static string Format(double value) => value.ToString("G15", CultureInfo.CurrentCulture);

    private static string Normalize(string input) =>
        string.Concat(input.Where(c => !char.IsWhiteSpace(c)))
            .Replace(',', '.')
            .Replace('×', '*')
            .Replace('÷', '/');

    private bool IsAtEnd => _position == _text.Length;

    private double ReadSum()
    {
        double value = ReadProduct();
        while (true)
        {
            if (TryReadOperator('+')) value += ReadProduct();
            else if (TryReadOperator('-')) value -= ReadProduct();
            else return value;
        }
    }

    private double ReadProduct()
    {
        double value = ReadSigned();
        while (true)
        {
            if (TryReadOperator('*')) value *= ReadSigned();
            else if (TryReadOperator('/')) value /= ReadSigned();
            else return value;
        }
    }

    private double ReadSigned()
    {
        if (TryRead('-')) return -ReadSigned();
        if (TryRead('+')) return ReadSigned();
        return ReadPower();
    }

    private double ReadPower()
    {
        double value = ReadPercent();
        return TryReadOperator('^') ? Math.Pow(value, ReadSigned()) : value;
    }

    private double ReadPercent()
    {
        double value = ReadAtom();
        while (TryReadOperator('%')) value /= 100;
        return value;
    }

    private double ReadAtom()
    {
        if (!TryRead('(')) return ReadNumber();

        double value = ReadSum();
        if (!TryRead(')')) throw new FormatException("Parenthèse non fermée.");
        return value;
    }

    private double ReadNumber()
    {
        int start = _position;
        while (!IsAtEnd && (char.IsAsciiDigit(_text[_position]) || _text[_position] == '.')) _position++;
        return double.Parse(_text.AsSpan(start, _position - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }

    private bool TryReadOperator(char symbol)
    {
        bool found = TryRead(symbol);
        _hasOperator |= found;
        return found;
    }

    private bool TryRead(char symbol)
    {
        if (IsAtEnd || _text[_position] != symbol) return false;
        _position++;
        return true;
    }
}
