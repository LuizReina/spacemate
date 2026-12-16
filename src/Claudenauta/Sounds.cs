using System.IO;
using System.Media;

namespace Claudenauta;

/// <summary>Plays a Windows system sound when a session enters an attention state.</summary>
static class Sounds
{
    static readonly string Media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
    static DateTime _last = DateTime.MinValue;

    public static void Play(MascotState state)
    {
        var file = state switch
        {
            MascotState.Done => "Windows Notify System Generic.wav",
            MascotState.NeedsYou => "Windows Message Nudge.wav",
            MascotState.Error => "Windows Critical Stop.wav",
            _ => null,
        };
        // several sessions changing at once should not stack sounds
        if (file == null || DateTime.UtcNow - _last < TimeSpan.FromSeconds(1.5)) return;
        _last = DateTime.UtcNow;
        try { new SoundPlayer(Path.Combine(Media, file)).Play(); } catch { }
    }
}
