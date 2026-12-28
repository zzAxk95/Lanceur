using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Lanceur;

public partial class App : Application
{
    /// <summary>Existe tant que Lanceur est ouvert. Un second lancement le signale pour afficher la barre du premier.</summary>
    private EventWaitHandle? _showRequest;
    private HotKey? _hotKey;
    private SettingsWindow? _settings;
    private TrayIcon? _trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; // Le texte est léger à dessiner : inutile d'occuper le pilote graphique (environ 25 Mo).
        DispatcherUnhandledException += (_, args) =>
        {
            ShowError(args.Exception);
            args.Handled = true;
        };

        try
        {
            if (IsFirstInstance()) Start();
            else Shutdown();
        }
        catch (Exception error)
        {
            ShowError(error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        base.OnExit(e);
    }

    private bool IsFirstInstance()
    {
        _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, "Lanceur.AfficherBarre", out bool isFirst);
        if (isFirst) return true;

        Native.AllowSetForegroundWindow(Native.ASFW_ANY); // Sinon Windows refuserait le clavier à la barre de l'autre instance.
        _showRequest.Set();
        return false;
    }

    private void Start()
    {
        // Fenêtre invisible qui reçoit les messages du raccourci et de l'icône.
        var messages = new HwndSource(0, 0, 0, 0, 0, "Lanceur.Messages", 0);
        var searchWindow = new SearchWindow();
        _hotKey = new HotKey(messages, searchWindow.Toggle);
        _trayIcon = new TrayIcon(messages, ShowSettings, Shutdown);
        _hotKey.Changed += () => _trayIcon.SetTip($"Lanceur ({_hotKey.Shortcut.Name})");
        _hotKey.Blocked += () => _trayIcon.Warn($"{_hotKey.Shortcut.Name} est déjà pris",
            "Une autre application l'utilise (souvent PowerToys Run, Copilot, ChatGPT ou Claude). Cliquez ici pour choisir un autre raccourci.");
        _hotKey.Use(Settings.Shortcut);
        searchWindow.Preload();
        ThreadPool.RegisterWaitForSingleObject(_showRequest!, (_, _) => Dispatcher.BeginInvoke(searchWindow.OpenBar), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private void ShowSettings()
    {
        if (_settings is null)
        {
            _settings = new SettingsWindow(_hotKey!);
            _settings.Closed += (_, _) => _settings = null;
            _settings.Show();
        }
        _settings.Activate();
    }

    private static void ShowError(Exception error) =>
        MessageBox.Show(Describe(error), "Lanceur", MessageBoxButton.OK, MessageBoxImage.Error);

    /// <summary>Nos propres messages se suffisent. Pour une erreur imprévue, l'endroit où elle s'est produite aide à la corriger.</summary>
    private static string Describe(Exception error)
    {
        if (error is InvalidOperationException && error.TargetSite?.Module.Assembly == typeof(App).Assembly) return error.Message;

        var place = error.StackTrace?.Split('\n').FirstOrDefault(line => line.Contains("Lanceur."));
        return $"Erreur imprévue : {error.Message}\n\n{place?.Trim()}";
    }
}
