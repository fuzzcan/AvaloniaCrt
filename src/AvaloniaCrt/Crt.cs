namespace AvaloniaCrt;

/// <summary>What every <see cref="CrtBoundary"/> shares: the settings, the clock and the jolt.</summary>
public static class Crt
{
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    private static CrtSettings _settings = new();

    private static bool? _onLight;

    /// <summary>The settings of every screen that hasn't its own.</summary>
    public static CrtSettings Settings => _settings;

    /// <summary>Raised when <see cref="Use"/> changes the settings.</summary>
    public static event Action? SettingsChanged;

    /// <summary>
    /// Sets the settings of every screen that hasn't its own, from the next frame, so it can be
    /// called on every change of a slider. Give it new settings each time: changing the ones in
    /// use in place isn't noticed.
    /// </summary>
    public static void Use(CrtSettings settings)
    {
        if (_settings != settings)
        {
            _settings = settings;
            SettingsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Whether the screens are dark on a light background (see <see cref="CrtPainter.Paint"/>'s
    /// <c>onLight</c>). Null, as it starts, follows each one's theme variant; set it for an app
    /// whose light and dark aren't Avalonia's.
    /// </summary>
    public static bool? OnLight
    {
        get => _onLight;
        set
        {
            if (_onLight != value)
            {
                _onLight = value;
                Redraw?.Invoke();
            }
        }
    }

    /// <summary>
    /// Jolts every screen's picture, which weaves from side to side and settles again (see
    /// <see cref="CrtSettings.JoltSize"/>). <see cref="CrtBoundary.Jolt"/> jolts one.
    /// </summary>
    public static void Jolt()
    {
        JoltedAt = Seconds;
        Redraw?.Invoke();
    }

    /// <summary>The clock everything that moves runs on, in seconds.</summary>
    public static double Seconds => Clock.Elapsed.TotalSeconds;

    // When every picture was last jolted, on the clock; never, to start with.
    internal static double JoltedAt { get; private set; } = double.NegativeInfinity;

    // Asks every layer to draw again.
    internal static event Action? Redraw;
}
