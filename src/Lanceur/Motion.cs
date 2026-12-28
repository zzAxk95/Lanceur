using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Lanceur;

/// <summary>
/// Durées et courbe communes à toutes les animations.
/// Le texte (WPF) et le verre (compositeur Windows) partagent la même courbe pour bouger ensemble.
/// Chaque animation part de la valeur en cours : une animation interrompue ne saute jamais.
/// </summary>
public static class Motion
{
    /// <summary>Départ vif, arrivée très douce.</summary>
    public static readonly Point CurveStart = new(0.2, 0.9), CurveEnd = new(0.25, 1);

    /// <summary>Dépasse un peu l'arrivée avant de s'y poser : réservé à l'ouverture.</summary>
    public static readonly Point SpringStart = new(0.3, 1.4), SpringEnd = new(0.5, 1);

    /// <summary>Durée la plus courte acceptée par le compositeur : le changement paraît immédiat.</summary>
    public static readonly TimeSpan None = TimeSpan.FromMilliseconds(1);
    public static readonly TimeSpan Open = TimeSpan.FromMilliseconds(260);
    public static readonly TimeSpan Close = TimeSpan.FromMilliseconds(130);
    public static readonly TimeSpan Resize = TimeSpan.FromMilliseconds(280);
    public static readonly TimeSpan Select = TimeSpan.FromMilliseconds(180);

    /// <summary>Un reflet traverse le verre à l'ouverture, sans retarder la barre.</summary>
    public static readonly TimeSpan Sweep = TimeSpan.FromMilliseconds(1100);

    /// <summary>Temps de lire « Copié » avant que la barre se ferme.</summary>
    public static readonly TimeSpan Confirm = TimeSpan.FromMilliseconds(350);

    /// <summary>Une onde autour du micro, ou un tour de couleurs sur le bord du verre.</summary>
    public static readonly TimeSpan Wave = TimeSpan.FromMilliseconds(1600), Glow = TimeSpan.FromSeconds(4);

    /// <summary>Décalage entre deux lignes qui apparaissent ensemble.</summary>
    public static readonly TimeSpan Cascade = TimeSpan.FromMilliseconds(22);

    /// <summary>Respecte le réglage Windows « Effets d'animation ».</summary>
    public static TimeSpan Of(TimeSpan duration) => SystemParameters.ClientAreaAnimation ? duration : None;

    public static void Animate(IAnimatable target, DependencyProperty property, double to, TimeSpan duration, double? from = null, TimeSpan delay = default, bool spring = false, Action? completed = null)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        if (!SystemParameters.ClientAreaAnimation) delay = TimeSpan.Zero;
        if (from is double start)
        {
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, KeyTime.FromTimeSpan(delay)));
        }
        var curve = spring ? new KeySpline(SpringStart, SpringEnd) : new KeySpline(CurveStart, CurveEnd);
        animation.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(delay + Of(duration)), curve));
        if (completed is not null) animation.Completed += (_, _) => completed();
        target.BeginAnimation(property, animation);
    }

    public static void Animate(SolidColorBrush target, Color to, TimeSpan duration) =>
        target.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(to, Of(duration)));

    /// <summary>Recommence jusqu'à la prochaine animation de la même propriété. Sans effet si Windows a désactivé les animations.</summary>
    public static void Loop(IAnimatable target, DependencyProperty property, double from, double to, TimeSpan duration, TimeSpan delay = default)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        target.BeginAnimation(property, new DoubleAnimation(from, to, duration)
        {
            BeginTime = delay,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        });
    }

    public static void Animate(RectangleGeometry target, Rect to, TimeSpan duration)
    {
        var animation = new RectAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new SplineRectKeyFrame(to, KeyTime.FromTimeSpan(Of(duration)), new KeySpline(CurveStart, CurveEnd)));
        target.BeginAnimation(RectangleGeometry.RectProperty, animation);
    }
}
