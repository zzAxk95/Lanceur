using System.Runtime.InteropServices;

namespace Lanceur;

/// <summary>Son du micro par défaut de Windows, converti par Windows au format de Whisper.</summary>
public sealed class Microphone : IDisposable
{
    public const int SampleRate = 16000;
    public static readonly TimeSpan BufferLength = TimeSpan.FromSeconds(0.1);

    private const int BufferBytes = SampleRate / 10 * sizeof(short);

    /// <summary>Dix secondes de réserve : le son est gardé pendant que Whisper travaille.</summary>
    private const int BufferCount = 100;

    private const uint DefaultDevice = uint.MaxValue, Done = 1;
    private static readonly int HeaderSize = Marshal.SizeOf<Header>();

    private readonly nint _device;
    private readonly nint _headers = Marshal.AllocHGlobal(HeaderSize * BufferCount), _sound = Marshal.AllocHGlobal(BufferBytes * BufferCount);
    private int _next;

    public Microphone()
    {
        var format = new Format { Tag = 1, Channels = 1, SamplesPerSecond = SampleRate, BytesPerSecond = SampleRate * 2, BlockAlign = 2, BitsPerSample = 16 };
        if (waveInOpen(out _device, DefaultDevice, ref format, 0, 0, 0) != 0)
        {
            Free();
            throw Unavailable();
        }
        for (int i = 0; i < BufferCount; i++)
        {
            Marshal.StructureToPtr(new Header { Data = _sound + i * BufferBytes, Length = BufferBytes }, HeaderAt(i), false);
            waveInPrepareHeader(_device, HeaderAt(i), HeaderSize);
            waveInAddBuffer(_device, HeaderAt(i), HeaderSize);
        }
        if (waveInStart(_device) == 0) return;
        Dispose();
        throw Unavailable();
    }

    public static DictationException Unavailable() =>
        new("Le micro ne répond pas. Cliquez ici ou appuyez sur Entrée pour vérifier les réglages du son.", "ms-settings:sound");

    /// <summary>Rend le son arrivé depuis le dernier appel.</summary>
    public float[] Read()
    {
        var sound = new List<float>();
        while (true)
        {
            var header = Marshal.PtrToStructure<Header>(HeaderAt(_next));
            if ((header.Flags & Done) == 0) return [.. sound];

            var samples = new short[header.Recorded / sizeof(short)];
            Marshal.Copy(header.Data, samples, 0, samples.Length);
            sound.AddRange(samples.Select(sample => sample / 32768f));
            waveInAddBuffer(_device, HeaderAt(_next), HeaderSize); // Remet aussi l'indicateur Done à zéro.
            _next = (_next + 1) % BufferCount;
        }
    }

    public void Dispose()
    {
        waveInReset(_device);
        for (int i = 0; i < BufferCount; i++) waveInUnprepareHeader(_device, HeaderAt(i), HeaderSize);
        waveInClose(_device);
        Free();
    }

    private void Free()
    {
        Marshal.FreeHGlobal(_headers);
        Marshal.FreeHGlobal(_sound);
    }

    private nint HeaderAt(int index) => _headers + index * HeaderSize;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Format
    {
        public ushort Tag, Channels;
        public uint SamplesPerSecond, BytesPerSecond;
        public ushort BlockAlign, BitsPerSample, ExtraSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public nint Data;
        public uint Length, Recorded;
        public nint User;
        public uint Flags, Loops;
        public nint Next, Reserved;
    }

    [DllImport("winmm.dll")] private static extern int waveInOpen(out nint device, uint id, ref Format format, nint callback, nint instance, uint flags);
    [DllImport("winmm.dll")] private static extern int waveInPrepareHeader(nint device, nint header, int size);
    [DllImport("winmm.dll")] private static extern int waveInUnprepareHeader(nint device, nint header, int size);
    [DllImport("winmm.dll")] private static extern int waveInAddBuffer(nint device, nint header, int size);
    [DllImport("winmm.dll")] private static extern int waveInStart(nint device);
    [DllImport("winmm.dll")] private static extern int waveInReset(nint device);
    [DllImport("winmm.dll")] private static extern int waveInClose(nint device);
}
