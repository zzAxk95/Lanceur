using System.IO;
using Whisper.net;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;

namespace Lanceur;

/// <param name="Tag">Code à deux lettres attendu par Whisper.</param>
public sealed record DictationLanguage(string Name, string Tag)
{
    public static readonly IReadOnlyList<DictationLanguage> All = [new("Français", "fr"), new("English", "en")];
}

/// <summary>La dictée n'a pas pu se faire. <paramref name="settingsPage"/> : la page de Windows qui permet d'y remédier.</summary>
public sealed class DictationException(string message, string? settingsPage = null) : Exception(message)
{
    public string? SettingsPage { get; } = settingsPage;
}

/// <summary>Transcrit la voix avec Whisper, sur ce PC. Le modèle n'occupe la mémoire que pendant la dictée.</summary>
public static class Dictation
{
    // shortcut: ce modèle est trop lent sans carte graphique compatible Vulkan ; mettre ggml-small.bin sur un tel PC.
    private const string ModelFile = "ggml-large-v3-turbo-q8_0.bin";

    /// <summary>La moitié des cœurs courants : une dictée ne doit pas figer un jeu en cours.</summary>
    private const int Threads = 4;

    private static readonly TimeSpan SilenceBeforeEnd = TimeSpan.FromSeconds(4), PauseBetweenPhrases = TimeSpan.FromSeconds(0.8),
        LongestPhrase = TimeSpan.FromSeconds(20), NewSound = TimeSpan.FromSeconds(0.3), FirstWords = TimeSpan.FromSeconds(1), MicrophoneStall = TimeSpan.FromSeconds(3), LongestLoading = TimeSpan.FromSeconds(3);

    /// <summary>Écoute jusqu'à un silence, <paramref name="finish"/> (garde les derniers mots) ou <paramref name="abandon"/> (les oublie).</summary>
    /// <param name="ready">Le micro écoute vraiment.</param>
    /// <param name="heard">Tout le texte entendu jusqu'ici, sur le thread appelant. Les derniers mots peuvent encore changer.</param>
    public static async Task ListenAsync(DictationLanguage language, Action ready, Action<string> heard, Task finish, CancellationToken abandon)
    {
        using var microphone = new Microphone(); // Ouvert avant le chargement : on peut parler dès le clic.
        long start = Environment.TickCount64;
        using var whisper = await Task.Run(() => LoadAsync(language, abandon), abandon);
        if (Environment.TickCount64 - start > LongestLoading.TotalMilliseconds) microphone.Read(); // Trop long : l'attente ne doit pas passer pour un silence.
        ready();
        if (!await TranscribeAsync(whisper, microphone.Read, language, heard, finish, abandon)) throw await NothingHeardAsync();
    }

    /// <summary>Environ une seconde. La toute première fois, la carte graphique prépare ses calculs : près de 20 s.</summary>
    public static async Task<WhisperFactory> LoadAsync(DictationLanguage language, CancellationToken abandon)
    {
        string model = Path.Combine(AppContext.BaseDirectory, ModelFile);
        if (!File.Exists(model)) throw new DictationException($"Il manque le fichier {ModelFile} à côté de Lanceur.exe.");

        var whisper = WhisperFactory.FromPath(model);
        try
        {
            await RecognizeAsync(whisper, new float[Microphone.SampleRate * 2], language, abandon);
            return whisper;
        }
        catch
        {
            whisper.Dispose();
            throw;
        }
    }

    /// <param name="read">Rend le son arrivé depuis le dernier appel.</param>
    /// <returns>Faux si aucun mot n'a été entendu.</returns>
    public static async Task<bool> TranscribeAsync(WhisperFactory whisper, Func<float[]> read, DictationLanguage language, Action<string> heard, Task finish, CancellationToken abandon)
    {
        var phrase = new Phrase();
        string finished = "";
        var transcribed = TimeSpan.Zero;
        long lastSound = Environment.TickCount64;

        while (true)
        {
            abandon.ThrowIfCancellationRequested();
            bool isFinishing = finish.IsCompleted;
            if (isFinishing) await Task.Delay(Microphone.BufferLength * 1.5, abandon); // Laisse arriver la fin du dernier mot.

            float[] sound = read();
            phrase.Add(sound);
            if (sound.Length > 0) lastSound = Environment.TickCount64;
            else if (Environment.TickCount64 - lastSound > MicrophoneStall.TotalMilliseconds) throw Microphone.Unavailable();

            bool isOver = isFinishing || phrase.Silence >= SilenceBeforeEnd;
            bool isPhraseOver = isOver || phrase.Silence >= PauseBetweenPhrases || phrase.Length >= LongestPhrase;
            if (phrase.HasVoice && (isPhraseOver || (phrase.Length >= FirstWords && phrase.Length - transcribed >= NewSound)))
            {
                transcribed = phrase.Length;
                float[] samples = phrase.ToSamples();
                string text = Clean(await Task.Run(() => RecognizeAsync(whisper, samples, language, abandon), abandon));
                abandon.ThrowIfCancellationRequested();
                string all = $"{finished} {text}".Trim();
                if (all != "") heard(all);
                if (isPhraseOver)
                {
                    finished = all;
                    phrase.Restart();
                    transcribed = TimeSpan.Zero;
                }
            }
            if (isOver) return finished != "";
            await Task.WhenAny(finish, Task.Delay(50, abandon));
        }
    }

    private static async Task<string> RecognizeAsync(WhisperFactory whisper, float[] samples, DictationLanguage language, CancellationToken abandon)
    {
        // Whisper analyse 30 s par défaut, même pour un mot : on réduit à la longueur du son, 50 pas par seconde plus une marge.
        // Sous 768 pas, ce modèle se met à inventer ou à répéter des mots.
        int context = Math.Clamp(samples.Length / (Microphone.SampleRate / 50) + 128, 768, 1500);
        int tokens = 16 + samples.Length / Microphone.SampleRate * 15; // Bien plus que la parole la plus rapide : coupe court aux répétitions sans fin.
        await using var processor = whisper.CreateBuilder().WithLanguage(language.Tag).WithThreads(Threads)
            .WithNoContext().WithSingleSegment().WithAudioContextSize(context)
            .WithTemperatureInc(0).WithMaxTokensPerSegment(tokens).Build();
        string text = "";
        await foreach (var segment in processor.ProcessAsync(samples, abandon)) text += segment.Text;
        return text;
    }

    /// <summary>Whisper décrit les bruits entre crochets, et invente des génériques de sous-titres quand il n'entend pas de mots.</summary>
    public static string Clean(string text)
    {
        text = text.Trim();
        bool isNoise = text.StartsWith('[') || text.StartsWith('(') || text.StartsWith('*') || text.StartsWith("Sous-titr", StringComparison.OrdinalIgnoreCase);
        return isNoise || !text.Any(char.IsLetterOrDigit) ? "" : text;
    }

    /// <summary>La dictée ponctue ses phrases, mais un point final gênerait la recherche.</summary>
    public static string ToQuery(string heard, int maxLength)
    {
        string text = heard.Trim().TrimEnd('.', '…');
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    /// <summary>Le micro par défaut peut être muet ou virtuel : son nom aide à le voir.</summary>
    private static async Task<DictationException> NothingHeardAsync()
    {
        string id = MediaDevice.GetDefaultAudioCaptureId(AudioDeviceRole.Default);
        string name = id == "" ? "par défaut" : $"« {(await DeviceInformation.CreateFromIdAsync(id)).Name} »";
        return new DictationException($"Rien entendu sur le micro {name}. Si ce n'est pas le bon, cliquez ici ou appuyez sur Entrée, puis choisissez-en un autre dans « Entrée ».", "ms-settings:sound");
    }
}
