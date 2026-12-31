namespace LadyBug.Gameplay.Enemies;

/// <summary>
/// Enemy freeze started by the central vegetable bonus.
/// </summary>
/// <remarks>
/// Arcade RAM 0x61E1: set to 5 on pickup, then decremented each time the life-seconds
/// clock changes. The real duration therefore depends on the moment of the pickup, from
/// just over four to five seconds. Enemies resume on the tick that reaches zero.
/// </remarks>
public sealed class EnemyFreeze
{
    private const int DurationSeconds = 5;

    /// <summary>
    /// Gets the number of life-second changes left before enemies resume.
    /// </summary>
    public int SecondsRemaining { get; private set; }

    /// <summary>
    /// Gets whether enemies are currently frozen.
    /// </summary>
    public bool IsActive => SecondsRemaining > 0;

    /// <summary>
    /// Starts or restarts the freeze.
    /// </summary>
    public void Start()
    {
        SecondsRemaining = DurationSeconds;
    }

    /// <summary>
    /// Cancels the freeze.
    /// </summary>
    public void Reset()
    {
        SecondsRemaining = 0;
    }

    /// <summary>
    /// Advances the freeze by one gameplay tick.
    /// </summary>
    /// <param name="lifeSecondChanged">Whether the life-seconds clock changed on this tick.</param>
    public void AdvanceOneTick(bool lifeSecondChanged)
    {
        if (IsActive && lifeSecondChanged)
            SecondsRemaining--;
    }
}
