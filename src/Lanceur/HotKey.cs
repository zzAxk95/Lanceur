using System.Windows.Interop;
using System.Windows.Threading;

namespace Lanceur;

/// <summary>
/// Raccourci actif dans tout Windows. Libéré automatiquement à la fin du programme.
/// S'il est pris par une autre application, il est redemandé jusqu'à ce qu'elle le libère.
/// </summary>
public sealed class HotKey
{
    private const int Id = 1, AttemptsBeforeWarning = 4;

    private readonly HwndSource _window;
    private readonly DispatcherTimer _retry = new() { Interval = TimeSpan.FromSeconds(3) };
    private int _attempts;

    public HotKey(HwndSource window, Action pressed)
    {
        _window = window;
        _retry.Tick += (_, _) => TryRegister();
        window.AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
        {
            if (message == Native.WM_HOTKEY)
            {
                handled = true;
                pressed();
            }
            return 0;
        });
    }

    public bool IsActive { get; private set; }

    public Shortcut Shortcut { get; private set; } = Shortcut.All[0];

    /// <summary>Après chaque tentative, réussie ou non.</summary>
    public event Action? Changed;

    /// <summary>Le raccourci reste pris depuis une dizaine de secondes.</summary>
    public event Action? Blocked;

    public void Use(Shortcut shortcut)
    {
        if (IsActive) Native.UnregisterHotKey(_window.Handle, Id);
        Shortcut = shortcut;
        _attempts = 0;
        TryRegister();
    }

    private void TryRegister()
    {
        IsActive = Native.RegisterHotKey(_window.Handle, Id, Shortcut.Modifiers | Native.MOD_NOREPEAT, Native.VK_SPACE);
        _retry.IsEnabled = !IsActive;
        if (!IsActive && ++_attempts == AttemptsBeforeWarning) Blocked?.Invoke();
        Changed?.Invoke();
    }
}
