namespace DrumKit.Services;

/// <summary>Plays synthesized drum sounds.</summary>
public interface IDrumSoundService
{
    /// <summary>
    /// Play the drum identified by <paramref name="drumName"/>.
    /// Supported names: kick, snare, hihat_closed, hihat_open,
    /// tom1, tom2, floor_tom, crash, ride.
    /// </summary>
    void Play(string drumName);
}
