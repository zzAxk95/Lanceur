namespace Lanceur;

/// <summary>Son de la phrase en cours. Repère la voix à son volume, par rapport au bruit de fond.</summary>
public sealed class Phrase
{
    private const int BlockSize = Microphone.SampleRate / 10;
    private const int BlocksBeforeVoice = 5, BlocksToBeVoice = 2;

    /// <summary>Whisper refuse moins d'une seconde de son.</summary>
    private const int ShortestSamples = Microphone.SampleRate * 11 / 10;

    private readonly List<float> _samples = [], _incomplete = [];
    private double _background = 1;
    private int _silentBlocks, _voicedBlocks;

    public bool HasVoice { get; private set; }
    public TimeSpan Length => TimeSpan.FromSeconds((double)_samples.Count / Microphone.SampleRate);

    /// <summary>Temps écoulé depuis la dernière voix, ou depuis le début s'il n'y en a pas eu.</summary>
    public TimeSpan Silence => TimeSpan.FromSeconds((double)_silentBlocks * BlockSize / Microphone.SampleRate);

    public void Add(float[] sound)
    {
        _incomplete.AddRange(sound);
        int used = 0;
        for (; used + BlockSize <= _incomplete.Count; used += BlockSize) AddBlock(_incomplete.GetRange(used, BlockSize));
        _incomplete.RemoveRange(0, used);
    }

    private void AddBlock(List<float> block)
    {
        double volume = Math.Sqrt(block.Average(sample => (double)sample * sample));
        _background = Math.Min(_background, volume);
        bool isVoice = volume > Math.Clamp(_background * 3, 0.005, 0.03);
        _voicedBlocks = isVoice ? _voicedBlocks + 1 : 0;
        _silentBlocks = isVoice ? 0 : _silentBlocks + 1;
        HasVoice |= _voicedBlocks >= BlocksToBeVoice; // Un clic isolé n'est pas une voix.

        _samples.AddRange(block);
        int excess = _samples.Count - BlocksBeforeVoice * BlockSize;
        if (!HasVoice && excess > 0) _samples.RemoveRange(0, excess);
    }

    public float[] ToSamples()
    {
        var samples = new float[Math.Max(ShortestSamples, _samples.Count)];
        _samples.CopyTo(samples);
        return samples;
    }

    /// <summary>Passe à la phrase suivante. Le silence en cours continue de compter.</summary>
    public void Restart()
    {
        _samples.Clear();
        _voicedBlocks = 0;
        HasVoice = false;
    }
}
