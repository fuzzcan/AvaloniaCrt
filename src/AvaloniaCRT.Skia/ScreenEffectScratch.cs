using SkiaSharp;

namespace AvaloniaCRT;

/// <summary>
/// Surfaces the screen effect draws on along the way, kept from one painting to the next rather than
/// made anew each time. For painting on one GPU context, from one thread.
/// </summary>
public sealed class ScreenEffectScratch : IDisposable
{
    // Sizes are rounded up to this, so an area a little larger than the last doesn't need a new surface.
    private const int SizeStep = 128;

    private SKSurface? _glow;
    private GRContext? _graphics;
    private SKSizeI _glowSize;

    /// <summary>A surface at least this large for the glow, holding whatever was last drawn on it.</summary>
    internal SKSurface? GlowSurface(GRContext? graphics, int width, int height)
    {
        if (_glow is null || !ReferenceEquals(_graphics, graphics) || _glowSize.Width < width + 1 || _glowSize.Height < height + 1)
        {
            _glow?.Dispose();
            _glowSize = new SKSizeI(RoundUp(Math.Max(width + 1, _glowSize.Width)), RoundUp(Math.Max(height + 1, _glowSize.Height)));
            _glow = ScreenEffectPainter.NewSurface(graphics, _glowSize.Width, _glowSize.Height);
            _graphics = graphics;
        }

        return _glow;
    }

    public void Dispose()
    {
        _glow?.Dispose();
        _glow = null;
    }

    private static int RoundUp(int size) => (size + SizeStep - 1) / SizeStep * SizeStep;
}
