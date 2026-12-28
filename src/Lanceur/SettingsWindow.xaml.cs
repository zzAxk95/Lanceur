using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Lanceur;

/// <summary>Réglages, ouverts depuis l'icône près de l'horloge. Chaque changement s'applique aussitôt.</summary>
public partial class SettingsWindow : Window
{
    private const double KnobTravel = 20;

    private readonly HotKey _hotKey;

    public SettingsWindow(HotKey hotKey)
    {
        _hotKey = hotKey;
        InitializeComponent();
        WindowStyling.ApplyColors(this, WindowStyling.IsLightTheme);

        Shortcuts.ItemsSource = Shortcut.All;
        Shortcuts.SelectedItem = hotKey.Shortcut;
        Engines.ItemsSource = WebEngine.All;
        Engines.SelectedItem = Settings.WebEngine;
        Languages.ItemsSource = DictationLanguage.All;
        Languages.SelectedItem = Settings.DictationLanguage;
        ShowShortcutState();
        hotKey.Changed += ShowShortcutState;

        Loaded += (_, _) =>
        {
            Part("Knob").RenderTransform = new TranslateTransform(); // Une transformation issue du modèle XAML est figée.
            ShowStartupState(Motion.None);
            Motion.Animate(Body, OpacityProperty, 1, Motion.Open, from: 0);
            Motion.Animate(Rise, TranslateTransform.YProperty, 0, Motion.Open, from: 12);
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowStyling.ApplyTitleBarTheme(this, WindowStyling.IsLightTheme);
    }

    /// <summary>L'état a pu changer ailleurs : menu de l'icône ou Gestionnaire des tâches.</summary>
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (IsLoaded) ShowStartupState(Motion.Select);
    }

    protected override void OnClosed(EventArgs e)
    {
        _hotKey.Changed -= ShowShortcutState;
        base.OnClosed(e);
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (Startup.IsChecked == StartupRegistration.IsEnabled) return; // L'interrupteur ne fait que refléter l'état.
        StartupRegistration.Set(Startup.IsChecked == true);
        ShowStartupState(Motion.Select);
    }

    private void OnShortcutChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Shortcuts.SelectedItem is not Shortcut shortcut || shortcut == _hotKey.Shortcut) return;
        Settings.Shortcut = shortcut;
        _hotKey.Use(shortcut);
    }

    private void OnEngineChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && Engines.SelectedItem is WebEngine engine) Settings.WebEngine = engine;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && Languages.SelectedItem is DictationLanguage language) Settings.DictationLanguage = language;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }

    private void ShowStartupState(TimeSpan duration)
    {
        bool enabled = StartupRegistration.IsEnabled;
        Startup.IsChecked = enabled;
        Motion.Animate(Part("On"), OpacityProperty, enabled ? 1 : 0, duration);
        Motion.Animate(Part("Knob").RenderTransform, TranslateTransform.XProperty, enabled ? KnobTravel : 0, duration);
    }

    private void ShowShortcutState()
    {
        ShortcutHint.Text = _hotKey.IsActive
            ? "Ouvre et ferme la barre, partout dans Windows."
            : $"{_hotKey.Shortcut.Name} est pris par une autre application. Fermez-la ou choisissez un autre raccourci.";
        ShortcutHint.SetResourceReference(TextBlock.ForegroundProperty, _hotKey.IsActive ? "SecondaryText" : "Error");
    }

    private FrameworkElement Part(string name) => (FrameworkElement)Startup.Template.FindName(name, Startup);
}
