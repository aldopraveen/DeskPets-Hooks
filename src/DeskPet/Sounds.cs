using System.IO;
using System.Media;
using PetCore;

namespace DeskPet;

/// <summary>Short chimes generated in code, so there are no sound files to ship.</summary>
public static class Sounds
{
    private static readonly SoundPlayer Finished = Chime((659, .09), (784, .09), (1047, .22));
    private static readonly SoundPlayer NeedsInput = Chime((880, .11), (0, .05), (880, .11), (0, .05), (1175, .2));
    private static readonly SoundPlayer Failed = Chime((440, .16), (330, .3));

    public static void Play(PetState state)
    {
        try { (state switch { PetState.NeedsInput => NeedsInput, PetState.Failed => Failed, _ => Finished }).Play(); }
        catch (InvalidOperationException) { /* no audio device */ }
    }

    private static SoundPlayer Chime(params (double Hz, double Seconds)[] notes)
    {
        const int rate = 22050;
        var samples = new List<short>();
        foreach (var (hz, seconds) in notes)
        {
            var n = (int)(rate * seconds);
            for (var i = 0; i < n; i++)
            {
                var t = i / (double)rate;
                var envelope = Math.Min(1, i / 80.0) * Math.Pow(1 - i / (double)n, 1.5);
                var wave = Math.Sin(2 * Math.PI * hz * t) + .25 * Math.Sin(4 * Math.PI * hz * t);
                samples.Add((short)(wave * envelope * 6000));
            }
        }
        var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + samples.Count * 2); w.Write("WAVEfmt "u8); w.Write(16);
        w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples.Count * 2);
        foreach (var s in samples) w.Write(s);
        stream.Position = 0;
        var player = new SoundPlayer(stream);
        player.Load();
        return player;
    }
}
