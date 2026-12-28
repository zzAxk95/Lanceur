using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace Lanceur;

/// <summary>
/// Plaque de verre liquide derrière le texte : flou de l'écran, teinte, bord épais qui prend la lumière, reflet qui passe et ombre.
/// Elle occupe sa propre fenêtre, sous celle du texte, car le compositeur recouvre toujours le contenu WPF d'une fenêtre.
/// Elle est dessinée et animée par le compositeur de Windows, donc fluide même si l'application travaille.
/// Toutes les mesures sont en unités WPF ; <see cref="SetScale"/> les convertit en pixels.
/// </summary>
public sealed class Glass
{
    private const float RimThickness = 2, GlowThickness = 5;

    /// <summary>D'un bord à l'autre du reflet qui traverse le verre, légèrement penché.</summary>
    private static readonly Vector2 SweepBand = new(190, 60);

    /// <summary>Traits superposés, du plus large au plus fin : la lumière se concentre vers le bord, comme sur un verre épais.</summary>
    private static readonly float[] BevelThickness = [30, 27, 24, 21, 18, 15, 12, 9, 6, 3];

    /// <summary>Couleurs qui tournent sur le bord pendant la dictée.</summary>
    private static readonly Color[] GlowColors =
        [Color.FromArgb(255, 10, 132, 255), Color.FromArgb(255, 175, 82, 222), Color.FromArgb(255, 255, 85, 130)];

    private static nint _dispatcherQueue;

    private readonly HwndSource _window;
    private readonly Compositor _compositor;
    private readonly DesktopWindowTarget _target;
    private readonly ContainerVisual _root;
    private readonly ContainerVisual _plate;
    private readonly CompositionRoundedRectangleGeometry _shape;
    private readonly CompositionColorBrush _tint;
    private readonly CompositionColorGradientStop _rimTop, _rimMiddle, _rimBottom;
    private CompositionSpriteShape? _rim;
    private readonly CompositionColorBrush _bevel;
    private readonly CompositionLinearGradientBrush _sweepOnGlass, _sweepOnRim;
    private readonly float _sweepFrom, _sweepTo;
    private readonly DropShadow _shadow;
    private readonly CompositionEasingFunction _curve, _spring;

    public Glass(Vector2 windowSize, Vector2 position, Vector2 size, float radius)
    {
        _window = CreateWindow();
        if (_dispatcherQueue == 0) _dispatcherQueue = CreateDispatcherQueue();
        _compositor = new Compositor();
        _curve = _compositor.CreateCubicBezierEasingFunction(ToVector(Motion.CurveStart), ToVector(Motion.CurveEnd));
        _spring = _compositor.CreateCubicBezierEasingFunction(ToVector(Motion.SpringStart), ToVector(Motion.SpringEnd));
        _tint = _compositor.CreateColorBrush();
        _bevel = _compositor.CreateColorBrush();
        (_rimTop, _rimMiddle, _rimBottom) = (CreateStop(0), CreateStop(0.5f), CreateStop(1));
        (_sweepOnGlass, _sweepOnRim) = (CreateSweep(0.13), CreateSweep(0.9));
        (_sweepFrom, _sweepTo) = (position.X - SweepBand.X, position.X + size.X + windowSize.Y * SweepBand.Y / SweepBand.X);
        _sweepOnGlass.Offset = _sweepOnRim.Offset = new Vector2(_sweepFrom, 0); // Hors du verre, donc invisible.

        // Une seule forme sert à l'ombre, au verre et au reflet : l'animer les anime tous.
        _shape = _compositor.CreateRoundedRectangleGeometry();
        _shape.CornerRadius = new Vector2(radius);
        _shape.Offset = position; // La marge autour de la forme laisse la place à l'ombre.
        _shape.Size = size;

        _shadow = _compositor.CreateDropShadow();
        _shadow.Mask = CreateShadowMask(windowSize);
        _shadow.BlurRadius = 44;
        _shadow.Offset = new Vector3(0, 14, 0);
        _shadow.Color = Color.FromArgb(255, 0, 0, 0);

        _plate = _compositor.CreateContainerVisual();
        _plate.Size = windowSize;
        _plate.CenterPoint = new Vector3(position.X + size.X / 2, position.Y, 0);
        _plate.Children.InsertAtTop(CreateShadow());
        _plate.Children.InsertAtTop(CreateGlass());

        _root = _compositor.CreateContainerVisual();
        _root.Children.InsertAtTop(_plate);

        _target = CreateTarget(_window.Handle);
        _target.Root = _root;
    }

    public nint WindowHandle => _window.Handle;

    public void Show(Native.Rect place) => Native.SetWindowPos(_window.Handle, 0, place.Left, place.Top,
        place.Right - place.Left, place.Bottom - place.Top, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);

    public void Hide() => Native.ShowWindow(_window.Handle, Native.SW_HIDE);

    public void SetScale(double scale) => _root.Scale = new Vector3((float)scale, (float)scale, 1);

    public void SetTheme(bool isLight)
    {
        _tint.Color = isLight ? Color.FromArgb(212, 246, 246, 250) : Color.FromArgb(140, 30, 30, 34);
        (_rimTop.Color, _rimMiddle.Color, _rimBottom.Color) = RimColors(isLight);
        _bevel.Color = White(isLight ? 0.075 : 0.02);
        _shadow.Opacity = isLight ? 0.30f : 0.50f;
    }

    private static (Color Top, Color Middle, Color Bottom) RimColors(bool isLight) =>
        (White(isLight ? 1 : 0.75), White(isLight ? 0.45 : 0.14), White(isLight ? 0.85 : 0.50));

    /// <summary>Un reflet traverse le verre, plus vif sur le bord.</summary>
    public void Sweep()
    {
        foreach (var brush in new[] { _sweepOnGlass, _sweepOnRim })
        {
            var animation = _compositor.CreateVector2KeyFrameAnimation();
            animation.InsertKeyFrame(0, new Vector2(_sweepFrom, 0));
            animation.InsertKeyFrame(1, new Vector2(_sweepTo, 0), _compositor.CreateCubicBezierEasingFunction(new(0.3f, 0), new(0.4f, 1)));
            animation.Duration = Motion.Of(Motion.Sweep);
            brush.StartAnimation(nameof(brush.Offset), animation);
        }
    }

    /// <summary>Le bord s'illumine pendant la dictée.</summary>
    public void StartGlow()
    {
        CompositionColorGradientStop[] stops = [_rimTop, _rimMiddle, _rimBottom];
        for (int i = 0; i < stops.Length; i++)
        {
            if (!System.Windows.SystemParameters.ClientAreaAnimation)
            {
                stops[i].Color = GlowColors[i];
                continue;
            }
            var turn = _compositor.CreateColorKeyFrameAnimation();
            for (int step = 0; step <= GlowColors.Length; step++)
            {
                turn.InsertKeyFrame((float)step / GlowColors.Length, GlowColors[(i + step) % GlowColors.Length]);
            }
            turn.Duration = Motion.Glow;
            turn.IterationBehavior = AnimationIterationBehavior.Forever;
            stops[i].StartAnimation("Color", turn);
        }
        AnimateRim(GlowThickness);
    }

    public void StopGlow(bool isLight)
    {
        var (top, middle, bottom) = RimColors(isLight);
        FadeRim(_rimTop, top);
        FadeRim(_rimMiddle, middle);
        FadeRim(_rimBottom, bottom);
        AnimateRim(RimThickness);
    }

    /// <summary>Remplace la ronde des couleurs, en partant de la couleur en cours.</summary>
    private void FadeRim(CompositionColorGradientStop stop, Color to)
    {
        var animation = _compositor.CreateColorKeyFrameAnimation();
        animation.InsertKeyFrame(1, to, _curve);
        animation.Duration = Motion.Of(Motion.Resize);
        stop.StartAnimation("Color", animation);
    }

    private void AnimateRim(float thickness)
    {
        var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1, thickness, _curve);
        animation.Duration = Motion.Of(Motion.Resize);
        _rim!.StartAnimation(nameof(_rim.StrokeThickness), animation);
    }

    public void AnimateSize(Vector2 size, TimeSpan duration)
    {
        var animation = _compositor.CreateVector2KeyFrameAnimation();
        animation.InsertKeyFrame(1, size, _curve);
        animation.Duration = Motion.Of(duration);
        _shape.StartAnimation(nameof(_shape.Size), animation);
    }

    public void AnimateOpacity(float to, TimeSpan duration)
    {
        var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1, to, _curve);
        animation.Duration = Motion.Of(duration);
        _plate.StartAnimation(nameof(_plate.Opacity), animation);
    }

    public void AnimateZoom(Vector2 to, TimeSpan duration, bool spring)
    {
        var animation = _compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(1, new Vector3(to, 1), spring ? _spring : _curve);
        animation.Duration = Motion.Of(duration);
        _plate.StartAnimation(nameof(_plate.Scale), animation);
    }

    /// <summary>Visuel sans contenu : il ne dessine que son ombre.</summary>
    private SpriteVisual CreateShadow()
    {
        var visual = _compositor.CreateSpriteVisual();
        visual.RelativeSizeAdjustment = Vector2.One;
        visual.Shadow = _shadow;
        return visual;
    }

    /// <summary>Donne à l'ombre la forme du verre, y compris pendant ses animations.</summary>
    private CompositionSurfaceBrush CreateShadowMask(Vector2 windowSize)
    {
        var fill = _compositor.CreateSpriteShape(_shape);
        fill.FillBrush = _compositor.CreateColorBrush(Color.FromArgb(255, 0, 0, 0));
        var silhouette = _compositor.CreateShapeVisual();
        silhouette.Size = windowSize;
        silhouette.Shapes.Add(fill);

        var surface = _compositor.CreateVisualSurface();
        surface.SourceVisual = silhouette;
        surface.SourceSize = windowSize;
        return _compositor.CreateSurfaceBrush(surface);
    }

    private ContainerVisual CreateGlass()
    {
        var glass = _compositor.CreateContainerVisual();
        glass.RelativeSizeAdjustment = Vector2.One;
        glass.Clip = _compositor.CreateGeometricClip(_shape);
        glass.Children.InsertAtTop(CreateLayer(_compositor.CreateHostBackdropBrush()));
        glass.Children.InsertAtTop(CreateLayer(_tint));
        glass.Children.InsertAtTop(CreateLight());
        return glass;
    }

    private SpriteVisual CreateLayer(CompositionBrush brush)
    {
        var layer = _compositor.CreateSpriteVisual();
        layer.RelativeSizeAdjustment = Vector2.One;
        layer.Brush = brush;
        return layer;
    }

    /// <summary>Lumière du verre. Les traits sont centrés sur le bord : la forme du verre coupe leur moitié extérieure.</summary>
    private ShapeVisual CreateLight()
    {
        var brush = _compositor.CreateLinearGradientBrush();
        brush.EndPoint = Vector2.One; // La lumière vient d'en haut à gauche et ressort en bas à droite.
        brush.ColorStops.Add(_rimTop);
        brush.ColorStops.Add(_rimMiddle);
        brush.ColorStops.Add(_rimBottom);

        var light = _compositor.CreateShapeVisual();
        light.RelativeSizeAdjustment = Vector2.One;
        foreach (float thickness in BevelThickness) light.Shapes.Add(CreateStroke(_bevel, thickness));
        var sweep = _compositor.CreateSpriteShape(_shape);
        sweep.FillBrush = _sweepOnGlass;
        light.Shapes.Add(sweep);
        light.Shapes.Add(_rim = CreateStroke(brush, RimThickness));
        light.Shapes.Add(CreateStroke(_sweepOnRim, RimThickness * 1.5f));
        return light;
    }

    private CompositionSpriteShape CreateStroke(CompositionBrush brush, float thickness)
    {
        var stroke = _compositor.CreateSpriteShape(_shape);
        stroke.StrokeBrush = brush;
        stroke.StrokeThickness = thickness;
        return stroke;
    }

    private CompositionLinearGradientBrush CreateSweep(double opacity)
    {
        var brush = _compositor.CreateLinearGradientBrush();
        brush.MappingMode = CompositionMappingMode.Absolute;
        brush.EndPoint = SweepBand;
        brush.ColorStops.Add(_compositor.CreateColorGradientStop(0, White(0)));
        brush.ColorStops.Add(_compositor.CreateColorGradientStop(0.5f, White(opacity)));
        brush.ColorStops.Add(_compositor.CreateColorGradientStop(1, White(0)));
        return brush;
    }

    private CompositionColorGradientStop CreateStop(float offset)
    {
        var stop = _compositor.CreateColorGradientStop();
        stop.Offset = offset;
        return stop;
    }

    private static HwndSource CreateWindow()
    {
        var window = new HwndSource(new HwndSourceParameters("Lanceur.Verre")
        {
            WindowStyle = Native.WS_POPUP,
            ExtendedWindowStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_NOREDIRECTIONBITMAP,
        });
        WindowStyling.AllowBlur(window.Handle);
        return window;
    }

    private DesktopWindowTarget CreateTarget(nint window)
    {
        _compositor.As<ICompositorDesktopInterop>().CreateDesktopWindowTarget(window, isTopmost: false, out nint target);
        return DesktopWindowTarget.FromAbi(target);
    }

    private static Color White(double opacity) => Color.FromArgb((byte)(opacity * 255), 255, 255, 255);

    private static Vector2 ToVector(System.Windows.Point point) => new((float)point.X, (float)point.Y);

    // --- Passerelles vers Windows ---

    /// <summary>Le compositeur exige une file de messages Windows sur le thread de l'interface.</summary>
    private static nint CreateDispatcherQueue()
    {
        const int currentThread = 2;
        var options = new DispatcherQueueOptions { Size = Marshal.SizeOf<DispatcherQueueOptions>(), ThreadType = currentThread };
        CreateDispatcherQueueController(options, out nint controller);
        return controller;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions { public int Size, ThreadType, ApartmentType; }

    [DllImport("CoreMessaging.dll", PreserveSig = false)]
    private static extern void CreateDispatcherQueueController(DispatcherQueueOptions options, out nint controller);

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(nint window, [MarshalAs(UnmanagedType.Bool)] bool isTopmost, out nint target);
    }
}
