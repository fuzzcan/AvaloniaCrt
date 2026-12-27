namespace AvaloniaCrt;

/// <summary>State shared by every <see cref="CrtBoundary"/>: the global settings, the clock and the jolt.</summary>
public static class Crt
{
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    private static CrtSettings _settings = new();

    private static bool? _onLight;

    /// <summary>The global settings, used by every boundary that has no settings of its own.</summary>
    public static CrtSettings Settings => _settings;

    /// <summary>Raised when <see cref="Use"/> changes the settings.</summary>
    public static event Action? SettingsChanged;

    /// <summary>
    /// Sets the global settings, used by every boundary that has no settings of its own. They apply
    /// from the next frame, so this can be called on every slider change. Pass a new object each
    /// time: changes made to the current object in place are not detected.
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
    /// Whether the content is dark on a light background (see the <c>onLight</c> parameter of <see
    /// cref="CrtPainter.Paint"/>). Null, the default, follows each boundary's theme variant. Set it
    /// for an app that does not use Avalonia's light and dark theme variants.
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
    /// Triggers a jolt on every boundary: the picture weaves from side to side and settles again
    /// (see <see cref="CrtSettings.JoltSize"/>). <see cref="CrtBoundary.Jolt"/> triggers one on a
    /// single boundary.
    /// </summary>
    public static void Jolt()
    {
        JoltedAt = Seconds;
        Redraw?.Invoke();
    }

    /// <summary>The clock that drives the effect's animation, in seconds.</summary>
    public static double Seconds => Clock.Elapsed.TotalSeconds;

    // The time of the last global jolt, on the clock. Negative infinity if there has been none.
    internal static double JoltedAt { get; private set; } = double.NegativeInfinity;

    // Requests a redraw of every layer.
    internal static event Action? Redraw;
}
