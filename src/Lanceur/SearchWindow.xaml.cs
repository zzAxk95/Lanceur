using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lanceur;

public partial class SearchWindow : Window
{
    private const int MaxApps = 4, MaxFiles = 5;
    private const double OffScreen = -32000;

    /// <summary>La barre naît comme une goutte, étroite et haute, puis s'étale en débordant un peu.</summary>
    private static readonly Vector2 DropZoom = new(0.86f, 1.12f);
    private static readonly Vector2 ClosedZoom = new(0.94f), LaunchZoom = new(1.03f);

    /// <summary>Attente avant d'interroger l'index, pour ne pas le solliciter à chaque lettre d'une frappe rapide.</summary>
    private static readonly TimeSpan FileSearchDelay = TimeSpan.FromMilliseconds(80);

    /// <summary>Relire les applications coûte près d'une seconde de processeur.</summary>
    private static readonly TimeSpan AppsLifetime = TimeSpan.FromMinutes(10);

    private readonly ObservableCollection<ResultRow> _rows = [];
    private List<SearchResult> _apps = [];
    private long _appsLoadedAt;

    /// <summary>Les applications ont été relues depuis l'ouverture de la barre.</summary>
    private bool _areAppsFresh;
    private List<SearchResult> _files = [];
    private CancellationTokenSource _fileSearch = new();
    private readonly Glass _glass;
    private bool _isOpen;
    private bool _userMovedSelection;

    /// <summary>« Copié » est affiché : la barre va se fermer, sauf si la frappe reprend.</summary>
    private bool _isCopied;

    /// <summary>Dictée en cours. L'annuler l'abandonne ; <see cref="_finishDictation"/> la termine en gardant les derniers mots.</summary>
    private CancellationTokenSource? _dictation;
    private TaskCompletionSource _finishDictation = new();

    /// <summary>Un souffle qui se pose sur deux notes, à l'ouverture de la barre ; deux notes montantes, au début de l'écoute.</summary>
    private readonly System.Media.SoundPlayer _openingSound = LoadSound("Ouverture.wav"), _listeningSound = LoadSound("Ecoute.wav");
    private bool _isWritingVoice;

    /// <summary>Page des Paramètres Windows qui règle l'erreur affichée.</summary>
    private string? _errorSettingsPage;

    public SearchWindow()
    {
        InitializeComponent();
        Results.ItemsSource = _rows;
        _glass = new Glass(
            windowSize: new Vector2((float)Width, (float)Height),
            position: new Vector2((float)(Width - Body.Width) / 2, (float)Body.Margin.Top),
            size: new Vector2((float)Body.Width, (float)Reveal.RadiusY * 2),
            radius: (float)Reveal.RadiusY);
        new WindowInteropHelper(this).Owner = _glass.WindowHandle; // Une fenêtre reste toujours au-dessus de sa propriétaire.
    }

    private static System.Media.SoundPlayer LoadSound(string name) => new(typeof(SearchWindow).Assembly.GetManifestResourceStream(name));

    private string Query => Input.Text.Trim();

    private SearchResult? Selected => (Results.SelectedItem as ResultRow)?.Result;

    // --- Ouverture et fermeture ---

    /// <summary>Charge les applications et affiche une fois la fenêtre hors de l'écran, pour que le premier Alt+Espace soit immédiat.</summary>
    public async void Preload()
    {
        ReloadApps();
        Left = OffScreen;
        ShowActivated = false;
        Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (!_isOpen) HideNow();
        ShowActivated = true;
    }

    public void Toggle()
    {
        if (_isOpen) CloseBar();
        else OpenBar();
    }

    public void OpenBar()
    {
        if (_isOpen) return;
        _isOpen = true;
        _openingSound.Play();
        Input.Clear();
        ShowError(null);
        ApplyTheme();
        ShowOnMouseScreen();
        Activate();
        Input.Focus();
        AnimateBar(opacity: 1, Vector2.One, Motion.Open, spring: true);
        _glass.Sweep();
        _areAppsFresh = false;
        Motion.Animate(LensZoom, ScaleTransform.ScaleXProperty, 1, Motion.Open * 1.5, from: 0.5, spring: true);
        Motion.Animate(LensZoom, ScaleTransform.ScaleYProperty, 1, Motion.Open * 1.5, from: 0.5, spring: true);
        if (Environment.TickCount64 - _appsLoadedAt > AppsLifetime.TotalMilliseconds) ReloadApps();
    }

    private void ShowOnMouseScreen()
    {
        var (place, scale) = WindowStyling.FindPlaceOnMouseScreen(this, barTop: Body.Margin.Top);
        _glass.SetScale(scale);
        _glass.Show(place);
        WindowStyling.MoveTo(this, place);
        Show();
    }

    /// <param name="zoom">La barre rétrécit quand on y renonce, et s'élance quand elle ouvre un résultat.</param>
    private void CloseBar(Vector2? zoom = null)
    {
        if (!_isOpen) return;
        _isOpen = false;
        AbandonDictation();
        AnimateBar(opacity: 0, zoom ?? ClosedZoom, Motion.Close, completed: () => { if (!_isOpen) HideNow(); });
    }

    /// <summary>Cache la fenêtre au lieu de la détruire : elle se rouvre instantanément, et vide.</summary>
    private void HideNow()
    {
        Input.Clear();
        AnimateBar(opacity: 0, DropZoom, Motion.None);
        Hide();
        _glass.Hide();
        _files = [];
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true); // Rend la mémoire à Windows entre deux recherches.
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowStyling.MakeTransparent(this);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        CloseBar();
    }

    /// <summary>Alt+F4 ferme la barre, pas l'application.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = true;
        Dispatcher.BeginInvoke(() => CloseBar()); // WPF interdit de cacher une fenêtre pendant sa fermeture.
    }

    private void ApplyTheme()
    {
        bool isLight = WindowStyling.IsLightTheme;
        WindowStyling.ApplyColors(this, isLight);
        _glass.SetTheme(isLight);
    }

    // --- Recherche ---

    private async void ReloadApps()
    {
        _areAppsFresh = true;
        _appsLoadedAt = Environment.TickCount64;
        _apps = await AppSource.LoadAsync();
        ShowResults();
    }

    private async void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        _fileSearch.Cancel();
        _fileSearch = new CancellationTokenSource();
        if (!_isWritingVoice) AbandonDictation(); // La frappe reprend la main sur la voix.
        _userMovedSelection = false;
        _isCopied = false;
        ShowError(null);
        ShowResults();
        if (!_areAppsFresh && Query != "" && !_rows.Any(row => row.Result.Kind == ResultKind.Application)) ReloadApps(); // Peut-être une application tout juste installée.
        if (Query != "") await SearchFiles(Query, _fileSearch.Token);
    }

    private async Task SearchFiles(string query, CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(FileSearchDelay, cancellation);
            var files = await FileSource.FindAsync(query, MaxFiles);
            cancellation.ThrowIfCancellationRequested();
            _files = files;
            ShowResults();
        }
        catch (Exception error)
        {
            // Annulée : une frappe plus récente a lancé sa propre recherche, qui affichera son résultat ou son erreur.
            if (cancellation.IsCancellationRequested) return;
            ShowError($"Recherche de fichiers impossible : {error.Message}");
        }
    }

    // --- Affichage ---

    private void ShowResults()
    {
        if (_isCopied) return;
        Placeholder.Visibility = Input.Text == "" ? Visibility.Visible : Visibility.Hidden;
        Panel.Visibility = Query == "" && ErrorText.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        ResultArea.Visibility = Query == "" ? Visibility.Collapsed : Visibility.Visible;
        ErrorText.Margin = new Thickness(22, 10, 22, Query == "" ? 14 : 0);

        var selected = Selected;
        var before = _rows.ToDictionary(row => row, VisibleTop);
        var results = Query == "" ? [] : BuildResults(Query);
        var added = ListSync.Update(_rows, ResultRow.From(results), (a, b) => a.Result.IsSameAs(b.Result),
            refresh: (row, wanted) => row.Show(wanted.Result, wanted.Header));
        Results.SelectedIndex = _userMovedSelection && selected is not null
            ? Math.Max(0, results.FindIndex(selected.IsSameAs))
            : 0;

        LoadMissingIcons(results);
        if (results.Count == 0) return;
        Results.UpdateLayout();
        for (int i = 0; i < added.Count; i++) AnimateNewRow(added[i], delay: Motion.Cascade * i);
        foreach (var row in _rows)
        {
            if (before.TryGetValue(row, out double top)) SlideRow(row, from: top);
        }
        MoveHighlight(before.Count == 0 ? Motion.None : Motion.Resize);
    }

    /// <summary>
    /// Les fichiers déjà trouvés qui correspondent encore au texte restent affichés
    /// en attendant la réponse de l'index : la liste ne clignote pas.
    /// </summary>
    private List<SearchResult> BuildResults(string query) => Ranking.InDisplayOrder(
    [
        .. InstantSource.Calculate(query),
        .. Ranking.Best(query, _apps, MaxApps).Select(AppSource.WithIcon),
        .. Ranking.Best(query, _files, MaxFiles),
        InstantSource.SearchWeb(query),
    ]);

    /// <summary>L'icône rejoint sa ligne dès qu'elle est lue, pendant que la ligne apparaît en fondu.</summary>
    private async void LoadMissingIcons(List<SearchResult> results)
    {
        var missing = results.Where(result => result.Kind == ResultKind.Application && !AppSource.IsIconLoaded(result)).ToList();
        if (missing.Count == 0) return;
        await AppSource.LoadIconsAsync(missing);
        ShowResults();
    }

    private void ShowError(string? message, string? settingsPage = null)
    {
        _errorSettingsPage = settingsPage;
        ErrorText.Cursor = settingsPage is null ? null : Cursors.Hand;
        ErrorText.Text = message;
        ErrorText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // --- Dictée ---

    private async void ToggleDictation()
    {
        if (_dictation is not null)
        {
            _finishDictation.TrySetResult();
            return;
        }

        var dictation = _dictation = new CancellationTokenSource();
        _finishDictation = new TaskCompletionSource();
        string before = Query;
        ShowError(null);
        ShowResults();
        ShowListening();
        _listeningSound.Play();
        try
        {
            await Dictation.ListenAsync(Settings.DictationLanguage, () => Placeholder.Text = "Parlez, j'écoute…",
                heard => WriteVoice($"{before} {heard}"), _finishDictation.Task, dictation.Token);
        }
        catch (Exception error)
        {
            if (dictation.IsCancellationRequested) return;
            ShowError(error is DictationException ? error.Message : $"Dictée impossible : {error.Message}", (error as DictationException)?.SettingsPage);
            ShowResults();
        }

        if (dictation.IsCancellationRequested) return;
        dictation.Cancel(); // Un texte arrivé en retard n'écrase pas la suite.
        _dictation = null;
        ShowIdleMic();
        await Task.Delay(Motion.Resize * 2); // Laisse les dernières lettres se poser.
        if (_dictation is null) HideVoice();
    }

    /// <summary>Le texte affiché reste ; ce qui n'est pas encore transcrit est perdu.</summary>
    private void AbandonDictation()
    {
        HideVoice();
        if (_dictation is null) return;
        _dictation.Cancel();
        _dictation = null;
        ShowIdleMic();
    }

    private void WriteVoice(string heard)
    {
        string text = Dictation.ToQuery(heard, Input.MaxLength);
        if (text == Input.Text) return;

        if (Voice.Text == "") Voice.Text = Input.Text; // Le texte déjà tapé ne s'anime pas.
        Input.Foreground = Brushes.Transparent;
        VoiceText.Show(Voice, text, ((SolidColorBrush)Resources["Accent"]).Color, (SolidColorBrush)Resources["Text"]);

        _isWritingVoice = true;
        Input.Text = text;
        _isWritingVoice = false;
        Input.CaretIndex = text.Length;
        Input.UpdateLayout();
        Input.ScrollToHorizontalOffset(Input.ExtentWidth); // Garde les derniers mots visibles.
        Input.UpdateLayout();
        VoiceScroll.X = -Input.HorizontalOffset;
        PopMic(from: 1.18);
    }

    private void HideVoice()
    {
        VoiceText.Clear(Voice);
        Input.SetResourceReference(ForegroundProperty, "Text");
    }

    private void ShowListening()
    {
        Placeholder.Text = "Un instant…";
        Mic.Foreground = Brushes.White;
        Voice.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        Motion.Animate(MicDisc, OpacityProperty, 1, Motion.Select);
        PopMic(from: 0.5);
        StartWave(Wave1, Wave1Zoom, TimeSpan.Zero);
        StartWave(Wave2, Wave2Zoom, Motion.Wave / 2);
        _glass.StartGlow();
    }

    private void ShowIdleMic()
    {
        Placeholder.Text = "Rechercher";
        Mic.SetResourceReference(ForegroundProperty, "SecondaryText");
        Motion.Animate(MicDisc, OpacityProperty, 0, Motion.Select);
        FadeWave(Wave1, Wave1Zoom);
        FadeWave(Wave2, Wave2Zoom);
        _glass.StopGlow(WindowStyling.IsLightTheme);
    }

    private void PopMic(double from)
    {
        Motion.Animate(MicDiscZoom, ScaleTransform.ScaleXProperty, 1, Motion.Open, from, spring: true);
        Motion.Animate(MicDiscZoom, ScaleTransform.ScaleYProperty, 1, Motion.Open, from, spring: true);
    }

    private static void StartWave(UIElement wave, ScaleTransform zoom, TimeSpan delay)
    {
        Motion.Loop(wave, OpacityProperty, 0.45, 0, Motion.Wave, delay);
        Motion.Loop(zoom, ScaleTransform.ScaleXProperty, 1, 1.55, Motion.Wave, delay);
        Motion.Loop(zoom, ScaleTransform.ScaleYProperty, 1, 1.55, Motion.Wave, delay);
    }

    /// <summary>L'onde finit de s'élargir en s'effaçant, avec le disque du micro.</summary>
    private static void FadeWave(UIElement wave, ScaleTransform zoom)
    {
        Motion.Animate(wave, OpacityProperty, 0, Motion.Select);
        Motion.Animate(zoom, ScaleTransform.ScaleXProperty, 1.55, Motion.Select);
        Motion.Animate(zoom, ScaleTransform.ScaleYProperty, 1.55, Motion.Select);
    }

    private void OnMicClick(object sender, RoutedEventArgs e) => ToggleDictation();

    private void OnErrorClick(object sender, MouseButtonEventArgs e) => OpenErrorSettings();

    private void OpenErrorSettings()
    {
        if (_errorSettingsPage is not string page) return;
        CloseBar();
        Launcher.OpenWithWindows(page);
    }

    // --- Animations ---

    private void AnimateBar(float opacity, Vector2 zoom, TimeSpan duration, bool spring = false, Action? completed = null)
    {
        _glass.AnimateOpacity(opacity, duration);
        _glass.AnimateZoom(zoom, duration, spring);
        Motion.Animate(Zoom, ScaleTransform.ScaleXProperty, zoom.X, duration, spring: spring);
        Motion.Animate(Zoom, ScaleTransform.ScaleYProperty, zoom.Y, duration, spring: spring);
        Motion.Animate(Body, OpacityProperty, opacity, duration, completed: completed);
    }

    /// <summary>Le verre et la découpe du texte rejoignent ensemble la nouvelle hauteur du contenu.</summary>
    private void OnBodySizeChanged(object sender, SizeChangedEventArgs e)
    {
        var duration = _isOpen ? Motion.Resize : Motion.None;
        _glass.AnimateSize(new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height), duration);
        Motion.Animate(Reveal, new Rect(e.NewSize), duration);
    }

    private void AnimateNewRow(ResultRow row, TimeSpan delay)
    {
        var cell = FindPart(row, "Cell");
        Motion.Animate(cell, OpacityProperty, 1, Motion.Resize, from: 0, delay);
        cell.RenderTransform = new TranslateTransform(); // Une transformation issue du modèle XAML est figée.
        Motion.Animate(cell.RenderTransform, TranslateTransform.YProperty, 0, Motion.Resize, from: 8, delay);
    }

    private void MoveHighlight(TimeSpan duration)
    {
        if (Results.SelectedItem is not ResultRow row) return;
        Motion.Animate(HighlightPosition, TranslateTransform.YProperty, FinalTop(row), duration);
    }

    /// <summary>La ligne part de l'endroit où on la voyait, à l'allure du verre : la dernière ligne reste collée à son bord.</summary>
    private void SlideRow(ResultRow row, double from)
    {
        double offset = from - FinalTop(row);
        if (offset == 0) return;
        var item = FindItem(row);
        if (item.RenderTransform is not TranslateTransform) item.RenderTransform = new TranslateTransform();
        Motion.Animate(item.RenderTransform, TranslateTransform.YProperty, 0, Motion.Resize, from: offset);
    }

    /// <summary>Hauteur où la ligne se posera, sans compter son glissement en cours.</summary>
    private double FinalTop(ResultRow row)
    {
        var item = FindItem(row);
        var place = FindPart(row, "Row").TranslatePoint(default, item) + VisualTreeHelper.GetOffset(item);
        return ((UIElement)VisualTreeHelper.GetParent(item)).TranslatePoint(place, ResultArea).Y;
    }

    private double VisibleTop(ResultRow row) => FinalTop(row) + ((FindItem(row).RenderTransform as TranslateTransform)?.Y ?? 0);

    private ListBoxItem FindItem(ResultRow row) => (ListBoxItem)Results.ItemContainerGenerator.ContainerFromItem(row);

    private FrameworkElement FindPart(ResultRow row, string name)
    {
        var item = FindItem(row);
        return (FrameworkElement)item.Template.FindName(name, item);
    }

    private void OnResultsScrolled(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange != 0) MoveHighlight(Motion.None);
    }

    // --- Clavier et souris ---

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Down: MoveSelection(1); break;
            case Key.Up: MoveSelection(-1); break;
            case Key.Enter when Keyboard.Modifiers == ModifierKeys.Control: ShowSelectionInFolder(); break;
            case Key.Enter when _errorSettingsPage is not null: OpenErrorSettings(); break;
            case Key.Enter: OpenSelection(); break;
            case Key.D when Keyboard.Modifiers == ModifierKeys.Control && !e.IsRepeat: ToggleDictation(); break;
            case Key.Escape: CloseBar(); break;
            default: e.Handled = false; break;
        }
    }

    private void OnResultClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Results, (DependencyObject)e.OriginalSource) is not ListBoxItem) return;
        MoveHighlight(Motion.None);
        OpenSelection();
    }

    /// <summary>La fenêtre dépasse de la barre pour contenir l'ombre : un clic dans cette zone est un clic ailleurs.</summary>
    private void OnClickOutsideBar(object sender, MouseButtonEventArgs e)
    {
        if (!Body.IsMouseOver) CloseBar();
    }

    private void MoveSelection(int step)
    {
        if (_rows.Count == 0) return;
        _userMovedSelection = true;
        Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + step, 0, _rows.Count - 1);
        Results.ScrollIntoView(Results.SelectedItem);
        Results.UpdateLayout();
        MoveHighlight(Motion.Select);
    }

    private void OpenSelection()
    {
        if (!_isOpen || _isCopied || Selected is not { Target: not "" } result) return;
        if (result.Kind == ResultKind.Calculation)
        {
            CopyCalculation((ResultRow)Results.SelectedItem);
            return;
        }
        CloseBar(LaunchZoom);
        Launcher.Open(result);
    }

    private async void CopyCalculation(ResultRow row)
    {
        AbandonDictation();
        Launcher.Open(row.Result);
        _isCopied = true;
        row.Show(row.Result with { Subtitle = "Copié" }, row.Header);
        var cell = (ContentPresenter)FindPart(row, "Cell");
        Motion.Animate((TextBlock)cell.ContentTemplate.FindName("Subtitle", cell), OpacityProperty, 1, Motion.Select, from: 0);
        await Task.Delay(Motion.Confirm);
        if (_isCopied) CloseBar(LaunchZoom);
    }

    private void ShowSelectionInFolder()
    {
        if (!_isOpen || Selected is not { Kind: ResultKind.File } file) return;
        CloseBar(LaunchZoom);
        Launcher.ShowInFolder(file);
    }
}
