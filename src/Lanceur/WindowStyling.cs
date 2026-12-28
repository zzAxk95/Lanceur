using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Lanceur;

/// <summary>Transparence, couleurs et position de la fenêtre.</summary>
public static class WindowStyling
{
    private const string ThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Distance entre le haut de l'écran et la barre, en part de la hauteur de l'écran.</summary>
    private const double TopRatio = 0.2;

    public static bool IsLightTheme => Registry.GetValue(ThemeKey, "AppsUseLightTheme", 1) is 1;

    /// <summary>Rend transparent tout ce que WPF ne dessine pas.</summary>
    public static void MakeTransparent(Window window)
    {
        var source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)!;
        source.CompositionTarget.BackgroundColor = Colors.Transparent;

        var wholeWindow = new Native.Margins(-1, -1, -1, -1);
        Native.DwmExtendFrameIntoClientArea(source.Handle, ref wholeWindow);
        SetAttribute(source.Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, Native.DWMWCP_DONOTROUND);
    }

    /// <summary>Autorise une fenêtre à flouter ce qui se trouve derrière elle.</summary>
    public static void AllowBlur(nint window) => SetAttribute(window, Native.DWMWA_USE_HOSTBACKDROPBRUSH, 1);

    public static void ApplyTitleBarTheme(Window window, bool isLight) =>
        SetAttribute(new WindowInteropHelper(window).Handle, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, isLight ? 0 : 1);

    /// <summary>Couleurs proches de celles de macOS.</summary>
    public static void ApplyColors(Window window, bool isLight)
    {
        Color ink = isLight ? Colors.Black : Colors.White;
        window.Resources["Window"] = Brush(isLight ? Color.FromRgb(0xF6, 0xF6, 0xFA) : Color.FromRgb(0x1E, 0x1E, 0x22), 1);
        window.Resources["SwitchOff"] = Brush(ink, 0.3);
        window.Resources["Text"] = Brush(ink, isLight ? 0.85 : 0.92);
        window.Resources["SecondaryText"] = Brush(ink, 0.6);
        window.Resources["Hover"] = Brush(ink, 0.06);
        window.Resources["Separator"] = Brush(ink, 0.1);
        window.Resources["Selection"] = Brush(isLight ? Color.FromRgb(0x00, 0x64, 0xE1) : Color.FromRgb(0x00, 0x59, 0xD1), 1);
        window.Resources["Accent"] = Brush(isLight ? Color.FromRgb(0x00, 0x7A, 0xFF) : Color.FromRgb(0x0A, 0x84, 0xFF), 1);
        window.Resources["Error"] = Brush(isLight ? Color.FromRgb(0xB3, 0x26, 0x1E) : Color.FromRgb(0xFF, 0x99, 0x90), 1);
    }

    /// <summary>Place de la fenêtre, en pixels, pour centrer la barre dans le tiers haut de l'écran où se trouve la souris.</summary>
    /// <param name="barTop">Distance entre le haut de la fenêtre et la barre : la place laissée à l'ombre.</param>
    public static (Native.Rect Place, double Scale) FindPlaceOnMouseScreen(Window window, double barTop)
    {
        Native.GetCursorPos(out var mouse);
        nint monitor = Native.MonitorFromPoint(mouse, Native.MONITOR_DEFAULTTONEAREST);
        var info = new Native.MonitorInfo { Size = Marshal.SizeOf<Native.MonitorInfo>() };
        Native.GetMonitorInfo(monitor, ref info);
        Native.GetDpiForMonitor(monitor, 0, out uint dpi, out _);

        var area = info.WorkArea;
        double scale = dpi / 96.0;
        int x = area.Left + (int)((area.Right - area.Left - window.Width * scale) / 2);
        int y = area.Top + (int)((area.Bottom - area.Top) * TopRatio - barTop * scale);
        int width = (int)(window.Width * scale), height = (int)(window.Height * scale);
        return (new Native.Rect { Left = x, Top = y, Right = x + width, Bottom = y + height }, scale);
    }

    public static void MoveTo(Window window, Native.Rect place) =>
        Native.SetWindowPos(new WindowInteropHelper(window).Handle, 0, place.Left, place.Top, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);

    private static SolidColorBrush Brush(Color color, double opacity) => new(color) { Opacity = opacity };

    private static void SetAttribute(nint window, int attribute, int value) =>
        Native.DwmSetWindowAttribute(window, attribute, ref value, sizeof(int));
}
