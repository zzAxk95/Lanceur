using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Whisper.net;

namespace Lanceur;

/// <summary>
/// Whisper dans son propre processus, une seconde instance de Lanceur.exe sans fenêtre, le temps d'une dictée.
/// Le pilote graphique ne se décharge jamais d'un processus : dans la barre, il garderait près de 300 Mo après la première dictée.
/// Échange par l'entrée et la sortie du processus : un nombre d'échantillons puis le son, contre un succès (booléen) puis un texte.
/// </summary>
public sealed class WhisperProcess : IDisposable
{
    public const string Argument = "--dictee";

    /// <summary>La moitié des cœurs courants : une dictée ne doit pas figer un jeu en cours.</summary>
    private const int Threads = 4;

    private readonly Process _process;

    private WhisperProcess(Process process) => _process = process;

    /// <summary>Environ une seconde. La toute première fois, la carte graphique prépare ses calculs : près de 20 s.</summary>
    public static async Task<WhisperProcess> StartAsync(string language, string model, CancellationToken abandon)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!, [Argument, language, model])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        var whisper = new WhisperProcess(Process.Start(start)!);
        try
        {
            await whisper.RecognizeAsync(new float[Microphone.SampleRate * 2], abandon);
            return whisper;
        }
        catch
        {
            whisper.Dispose();
            throw;
        }
    }

    public Task<string> RecognizeAsync(float[] samples, CancellationToken abandon) => Task.Run(() =>
    {
        try
        {
            var input = _process.StandardInput.BaseStream;
            input.Write(BitConverter.GetBytes(samples.Length));
            input.Write(MemoryMarshal.AsBytes(samples.AsSpan()));
            input.Flush();
            var output = new BinaryReader(_process.StandardOutput.BaseStream);
            bool isText = output.ReadBoolean();
            string answer = output.ReadString();
            return isText ? answer : throw new InvalidOperationException(answer);
        }
        catch (IOException)
        {
            throw new InvalidOperationException("le moteur vocal s'est arrêté.");
        }
    }, abandon).WaitAsync(abandon);

    /// <summary>Fermer son entrée suffit : il finit son calcul en cours et s'arrête, sans perdre ce que le pilote graphique a préparé.</summary>
    public void Dispose()
    {
        _process.StandardInput.BaseStream.Dispose();
        _process.Dispose();
    }

    // --- Côté dictée ---

    public static void Serve(string language, string model)
    {
        var input = new BinaryReader(Console.OpenStandardInput());
        var output = new BinaryWriter(Console.OpenStandardOutput());
        try
        {
            using var whisper = WhisperFactory.FromPath(model);
            while (true)
            {
                var samples = new float[input.ReadInt32()];
                input.BaseStream.ReadExactly(MemoryMarshal.AsBytes(samples.AsSpan()));
                string text = Recognize(whisper, samples, language).GetAwaiter().GetResult();
                output.Write(true);
                output.Write(text);
                output.Flush();
            }
        }
        catch (IOException)
        {
            // La barre a fermé l'échange : la dictée est finie.
        }
        catch (Exception error)
        {
            output.Write(false);
            output.Write(error.Message);
            output.Flush();
            input.BaseStream.CopyTo(Stream.Null); // La barre écrit peut-être encore : partir maintenant lui cacherait ce message.
        }
    }

    private static async Task<string> Recognize(WhisperFactory whisper, float[] samples, string language)
    {
        // Whisper analyse 30 s par défaut, même pour un mot : on réduit à la longueur du son, 50 pas par seconde plus une marge.
        // Sous 768 pas, ce modèle se met à inventer ou à répéter des mots.
        int context = Math.Clamp(samples.Length / (Microphone.SampleRate / 50) + 128, 768, 1500);
        int tokens = 16 + samples.Length / Microphone.SampleRate * 15; // Bien plus que la parole la plus rapide : coupe court aux répétitions sans fin.
        await using var processor = whisper.CreateBuilder().WithLanguage(language).WithThreads(Threads)
            .WithNoContext().WithSingleSegment().WithAudioContextSize(context)
            .WithTemperatureInc(0).WithMaxTokensPerSegment(tokens).Build();
        string text = "";
        await foreach (var segment in processor.ProcessAsync(samples)) text += segment.Text;
        return text;
    }
}
