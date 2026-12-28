using System.Windows.Controls;
using System.Windows.Media;

namespace Lanceur;

/// <summary>Texte dicté : chaque nouvelle lettre monte à sa place en passant de la couleur d'accent à celle du texte.</summary>
public static class VoiceText
{
    private const double Rise = 14;
    private static readonly TimeSpan LetterCascade = TimeSpan.FromMilliseconds(14);

    /// <summary>Au-delà, les lettres suivantes arrivent ensemble : le texte ne prend pas de retard sur la voix.</summary>
    private const int MaxCascade = 24;

    public static void Show(TextBlock block, string text, Color accent, SolidColorBrush ink)
    {
        int kept = CommonStart(block.Text, text);
        block.TextEffects ??= [];
        for (int i = block.TextEffects.Count - 1; i >= 0; i--)
        {
            if (block.TextEffects[i].PositionStart >= kept) block.TextEffects.RemoveAt(i);
        }

        block.Text = text;
        for (int i = kept; i < text.Length; i++)
        {
            var brush = new SolidColorBrush(accent) { Opacity = 0 };
            var move = new TranslateTransform(0, Rise);
            block.TextEffects.Add(new TextEffect(move, brush, null, i, 1));

            var delay = LetterCascade * Math.Min(i - kept, MaxCascade);
            Motion.Animate(move, TranslateTransform.YProperty, 0, Motion.Resize, from: Rise, delay);
            Motion.Animate(brush, Brush.OpacityProperty, ink.Opacity, Motion.Resize, from: 0, delay);
            Motion.Animate(brush, ink.Color, Motion.Resize * 2);
        }
    }

    public static void Clear(TextBlock block)
    {
        block.Text = "";
        block.TextEffects = null;
    }

    public static int CommonStart(string a, string b)
    {
        int length = 0;
        while (length < a.Length && length < b.Length && a[length] == b[length]) length++;
        return length;
    }
}
