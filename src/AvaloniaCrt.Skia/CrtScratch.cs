using SkiaSharp;

namespace AvaloniaCrt;

/// <summary>
/// Intermediate surfaces used by the effect, reused between paints instead of being recreated each
/// time, and the stored light from earlier sweeps that trails need. Use one instance per screen and
/// GPU context, from a single thread.
/// </summary>
public sealed class CrtScratch : IDisposable
{
    // Sizes are rounded up to a multiple of this, so a slightly larger area does not need a new
    // surface.
    private const int SizeStep = 128;

    private SKSurface? _glow;
    private GRContext? _graphics;
    private SKSizeI _glowSize;

    // Trail state: the light the beams deposited on the last painted sweep, the history of the
    // sweeps before it, and a second history surface that the next history is rendered into. The
    // two history surfaces are swapped after each update. All three cover the screen.
    private SKSurface? _excited;
    private SKSurface? _history;
    private SKSurface? _nextHistory;
    private GRContext? _trailsGraphics;
    private SKRectI _trailsOver;

    internal SKSurface? Excited => _excited;

    internal SKSurface? History => _history;

    internal SKSurface? NextHistory => _nextHistory;

    /// <summary>The time the history was last stored, on the painter's clock. Positive infinity if it never was.</summary>
    internal float TrailsKeptAt { get; private set; } = float.PositiveInfinity;

    /// <summary>Ensures the trail surfaces exist for a screen. Returns false if they cannot be created.</summary>
    internal bool KeepTrails(GRContext? graphics, SKRectI over)
    {
        if (_excited is null || !ReferenceEquals(_trailsGraphics, graphics) || _trailsOver != over)
        {
            DropTrails();
            if (over.Width <= 0 || over.Height <= 0)
            {
                return false;
            }

            _excited = CrtPainter.NewSurface(graphics, over.Width, over.Height);
            _history = CrtPainter.NewSurface(graphics, over.Width, over.Height);
            _nextHistory = CrtPainter.NewSurface(graphics, over.Width, over.Height);
            _trailsGraphics = graphics;
            _trailsOver = over;
            if (_excited is null || _history is null || _nextHistory is null)
            {
                DropTrails();
                return false;
            }
        }

        return true;
    }

    /// <summary>Makes the history that was just rendered the current one for the next sweep.</summary>
    internal void TrailsKept(float at)
    {
        (_history, _nextHistory) = (_nextHistory, _history);
        TrailsKeptAt = at;
    }

    private void DropTrails()
    {
        _excited?.Dispose();
        _history?.Dispose();
        _nextHistory?.Dispose();
        _excited = _history = _nextHistory = null;
        _trailsOver = default;
        TrailsKeptAt = float.PositiveInfinity;
    }

    /// <summary>Returns a surface at least this large for the glow. It may still hold its previous contents.</summary>
    internal SKSurface? GlowSurface(GRContext? graphics, int width, int height)
    {
        if (_glow is null || !ReferenceEquals(_graphics, graphics) || _glowSize.Width < width + 1 || _glowSize.Height < height + 1)
        {
            _glow?.Dispose();
            _glowSize = new SKSizeI(RoundUp(Math.Max(width + 1, _glowSize.Width)), RoundUp(Math.Max(height + 1, _glowSize.Height)));
            _glow = CrtPainter.NewSurface(graphics, _glowSize.Width, _glowSize.Height);
            _graphics = graphics;
        }

        return _glow;
    }

    public void Dispose()
    {
        _glow?.Dispose();
        _glow = null;
        DropTrails();
    }

    private static int RoundUp(int size) => (size + SizeStep - 1) / SizeStep * SizeStep;
}
