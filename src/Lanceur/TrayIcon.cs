using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Lanceur;

/// <summary>Icône près de l'horloge, un clic ouvre les réglages, un clic droit le menu.</summary>
public sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8001;
    private const int StartupCommand = 1, QuitCommand = 2, SettingsCommand = 3;

    private static readonly int TaskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");

    private readonly HwndSource _window;
    private readonly Action _showSettings, _quit;
    private readonly DispatcherTimer _retry = new() { Interval = TimeSpan.FromSeconds(2) };
    private Native.NotifyIconData _data;

    public TrayIcon(HwndSource window, Action showSettings, Action quit)
    {
        _window = window;
        _showSettings = showSettings;
        _quit = quit;
        _retry.Tick += (_, _) => Add();
        _data = Describe(window.Handle);
        Add();
        window.AddHook(OnMessage);
    }

    public void Dispose() => Native.Shell_NotifyIcon(Native.NIM_DELETE, ref _data);

    public void SetTip(string tip)
    {
        _data.Tip = tip;
        Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref _data);
    }

    /// <summary>Notification Windows ; un clic dessus ouvre les réglages.</summary>
    public void Warn(string title, string text)
    {
        var warning = _data;
        warning.Flags |= Native.NIF_INFO;
        warning.InfoFlags = Native.NIIF_WARNING;
        (warning.InfoTitle, warning.Info) = (title, text);
        Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref warning);
    }

    private static Native.NotifyIconData Describe(nint window)
    {
        Native.ExtractIconEx(Environment.ProcessPath!, 0, out _, out nint smallIcon, 1);
        return new Native.NotifyIconData
        {
            Size = Marshal.SizeOf<Native.NotifyIconData>(),
            Window = window,
            Id = 1,
            Flags = Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP,
            CallbackMessage = CallbackMessage,
            Icon = smallIcon,
            Tip = "Lanceur",
        };
    }

    /// <summary>
    /// À l'ouverture de session, la barre des tâches n'est pas toujours prête : on réessaie.
    /// Windows peut aussi ajouter l'icône tout en répondant non ; la modifier avec succès prouve alors qu'elle est là.
    /// </summary>
    private void Add() => _retry.IsEnabled =
        !Native.Shell_NotifyIcon(Native.NIM_ADD, ref _data) && !Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref _data);

    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == TaskbarCreated) Add(); // L'Explorateur a redémarré : les icônes ont disparu.
        if (message != CallbackMessage) return 0;
        if ((int)lParam is Native.WM_LBUTTONUP or Native.NIN_BALLOONUSERCLICK) _showSettings();
        if ((int)lParam is Native.WM_RBUTTONUP) Execute(AskCommand());
        return 0;
    }

    private int AskCommand()
    {
        nint menu = Native.CreatePopupMenu();
        Native.AppendMenu(menu, Native.MF_STRING, SettingsCommand, "Réglages");
        uint check = StartupRegistration.IsEnabled ? Native.MF_CHECKED : 0;
        Native.AppendMenu(menu, Native.MF_STRING | check, StartupCommand, "Lancer au démarrage");
        Native.AppendMenu(menu, Native.MF_STRING, QuitCommand, "Quitter");

        Native.GetCursorPos(out var mouse);
        Native.SetForegroundWindow(_window.Handle); // Sans cela, un clic ailleurs ne ferme pas le menu.
        int command = Native.TrackPopupMenuEx(menu, Native.TPM_RIGHTBUTTON | Native.TPM_RETURNCMD, mouse.X, mouse.Y, _window.Handle, 0);
        Native.DestroyMenu(menu);
        return command;
    }

    private void Execute(int command)
    {
        if (command == StartupCommand) StartupRegistration.Set(!StartupRegistration.IsEnabled);
        if (command == SettingsCommand) _showSettings();
        if (command == QuitCommand) _quit();
    }
}
