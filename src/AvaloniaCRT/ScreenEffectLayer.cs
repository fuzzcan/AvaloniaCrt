using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;

namespace AvaloniaCRT;

/// <summary>
/// Makes what's beneath it look like a photograph of a screen: its pixel grid, colour fringing from
/// the lens, and bloom off anything bright. A window puts one on its overlay layer with
/// <see cref="CoverWindow"/>, above the tooltips and menus drawn there.
/// </summary>
public class ScreenEffectLayer : Control
{
    private static ScreenEffectSettings _look = new();

    /// <summary>Raised when every window's effect changes (see <see cref="Use"/>).</summary>
    public static event Action? LookChanged;

    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    // A CRT's picture is never still, so it's redrawn at this interval whether or not anything changed.
    private readonly DispatcherTimer _tubeTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };

    // The content beneath the layer as rendered, before the effect is applied.
    private readonly CleanPicture _clean = new();

    public ScreenEffectLayer()
    {
        _clean.Incomplete += () => Dispatcher.UIThread.Post(InvalidateVisual);
        IsHitTestVisible = false;
        _tubeTimer.Tick += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>
    /// Covers what's inside <paramref name="frame"/> (the window's border), popups included, but not
    /// the border itself or the transparent resize margin outside it.
    /// </summary>
    public static void CoverWindow(TopLevel window, Border frame)
    {
        if (OverlayLayer.GetOverlayLayer(window) is not { } overlay)
        {
            // The overlay is part of the window's template, which a window's constructor is too
            // early for, so try once more when it has been applied.
            void Retry(object? sender, TemplateAppliedEventArgs e)
            {
                window.TemplateApplied -= Retry;
                CoverWindow(window, frame);
            }

            window.TemplateApplied += Retry;
            return;
        }

        // Above anything opened there later. The overlay is a Canvas, which leaves children at their
        // requested position and size, so this one is fitted to the inside of the border.
        var layer = new ScreenEffectLayer { ZIndex = int.MaxValue };
        overlay.Children.Add(layer);
        void Fit()
        {
            var inside = new Rect(frame.Bounds.Size).Deflate(frame.BorderThickness);
            var at = frame.TranslatePoint(inside.Position, overlay) ?? inside.Position;
            Canvas.SetLeft(layer, at.X);
            Canvas.SetTop(layer, at.Y);
            layer.Width = Math.Max(0, inside.Width);
            layer.Height = Math.Max(0, inside.Height);
        }

        overlay.PropertyChanged += (_, change) =>
        {
            if (change.Property == BoundsProperty)
            {
                Fit();
            }
        };
        // Maximising removes the border and the resize margin.
        frame.PropertyChanged += (_, change) =>
        {
            if (change.Property == BoundsProperty || change.Property == Border.BorderThicknessProperty || change.Property == MarginProperty)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(Fit, Avalonia.Threading.DispatcherPriority.Loaded);
            }
        };
        Fit();
    }

    /// <summary>The effect every window is drawn with.</summary>
    public static ScreenEffectSettings Look => _look;

    private static bool? _onLight;

    // Asks every layer to draw again.
    private static event Action? Redraw;

    /// <summary>
    /// Whether the windows are dark on a light background (see <see cref="ScreenEffectPainter.Paint"/>'s
    /// <c>onLight</c>). Null, as it starts, follows each window's theme variant; set it for an app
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

    /// <summary>The clock a CRT's animated effects run on, in seconds.</summary>
    public static double Seconds => Clock.Elapsed.TotalSeconds;

    /// <summary>Sets the effect every window is drawn with from now on.</summary>
    public static void Use(ScreenEffectSettings look)
    {
        if (_look != look)
        {
            _look = look;
            LookChanged?.Invoke();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LookChanged += OnLookChanged;
        Redraw += InvalidateVisual;
        OnLookChanged();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LookChanged -= OnLookChanged;
        Redraw -= InvalidateVisual;
        _tubeTimer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLookChanged()
    {
        _tubeTimer.IsEnabled = _look is { Enabled: true, Kind: ScreenEffectKind.Crt };
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var look = _look;
        if (!look.Enabled || !ScreenEffectPainter.IsAvailable || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        context.Custom(new ScreenEffectDrawOperation(new Rect(Bounds.Size), look, look.Kind == ScreenEffectKind.Crt ? (float)Clock.Elapsed.TotalSeconds : 0, _onLight ?? IsLight(ActualThemeVariant), _clean));
    }

    // A variant made from the light one counts as light.
    private static bool IsLight(ThemeVariant? variant)
    {
        for (; variant is not null; variant = variant.InheritVariant)
        {
            if (variant == ThemeVariant.Light)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The window's image without the effect, accumulated across frames as each region is redrawn.
    /// It covers just the layer, so what's sampled past its edges is its own edge, not undrawn pixels.
    /// Only used on the render thread.
    /// </summary>
    private sealed class CleanPicture
    {
        private SKSurface? _surface;
        private SKRectI _whole;

        /// <summary>Raised when the kept image doesn't yet cover the whole window, so it must be redrawn in full once.</summary>
        public event Action? Incomplete;

        public SKSurface? Keep(SKSurface drawn, GRContext? graphics, SKRectI fresh, SKRectI whole)
        {
            if (_surface is null || _whole != whole)
            {
                _surface?.Dispose();
                var info = new SKImageInfo(whole.Width, whole.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                _surface = (graphics is null ? null : SKSurface.Create(graphics, false, info)) ?? SKSurface.Create(info);
                _whole = whole;
                if (_surface is not null && fresh != whole)
                {
                    Incomplete?.Invoke();
                }
            }

            if (_surface is null)
            {
                return null;
            }

            // All of it: a part would be copied out first, where the whole shares the drawn pixels,
            // so the fresh part is only copied once.
            using var all = drawn.Snapshot();
            if (all is null)
            {
                return null;
            }

            var into = SKRect.Create(fresh.Left - whole.Left, fresh.Top - whole.Top, fresh.Width, fresh.Height);
            using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
            _surface.Canvas.DrawImage(all, fresh, into, paint);
            return _surface;
        }

        /// <summary>Surfaces the effect draws on along the way, kept between frames.</summary>
        public ScreenEffectScratch Scratch { get; } = new();
    }

    private sealed class ScreenEffectDrawOperation : ICustomDrawOperation
    {
        private readonly Rect _bounds;
        private readonly ScreenEffectSettings _look;
        private readonly float _time;
        private readonly bool _onLight;
        private readonly CleanPicture _clean;

        public ScreenEffectDrawOperation(Rect bounds, ScreenEffectSettings look, float time, bool onLight, CleanPicture clean)
        {
            _clean = clean;
            _time = time;
            _onLight = onLight;
            _bounds = bounds;
            _look = look;
        }

        public Rect Bounds => _bounds;

        public bool HitTest(Point p) => false;

        public void Render(ImmediateDrawingContext context)
        {
            if (((IOptionalFeatureProvider)context).TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is not ISkiaSharpApiLeaseFeature feature)
            {
                return;
            }

            using var lease = feature.Lease();
            if (lease.SkSurface is not { } surface)
            {
                return;
            }

            var canvas = lease.SkCanvas;
            var screen = canvas.TotalMatrix.MapRect(SKRect.Create(0, 0, (float)_bounds.Width, (float)_bounds.Height));
            // Only the dirty region is freshly drawn; around it the surface still holds the last
            // frame with the effect applied, and sampling glow or fringes from that would apply the
            // effect twice, leaving a dark line along the redrawn edge. So fresh regions are kept
            // without the effect, and the effect is computed from the kept image.
            var whole = SKRectI.Floor(screen);
            var fresh = canvas.DeviceClipBounds;
            fresh.Intersect(whole);
            if (fresh.IsEmpty)
            {
                return;
            }

            var kept = _clean.Keep(surface, lease.GrContext, fresh, whole);
            if (kept is null)
            {
                return;
            }

            // The dirty region, plus as far as its glow and fringes reach.
            var reach = (int)Math.Ceiling(ScreenEffectPainter.GlowSpread(_look) * 3) + 2;
            var taken = fresh;
            taken.Inflate(reach, reach);
            taken.Intersect(whole);
            // All of it: a part would be copied out, where the whole shares the kept image's pixels.
            using var image = kept.Snapshot();
            if (image is null)
            {
                return;
            }

            canvas.Save();
            canvas.ClipRect(SKRect.Create(0, 0, (float)_bounds.Width, (float)_bounds.Height));
            canvas.ResetMatrix();

            ScreenEffectPainter.Paint(canvas, lease.GrContext, image, whole.Location, taken, screen, SKShaderTileMode.Clamp, _look, _time, _onLight, _clean.Scratch);

            canvas.Restore();
        }

        public void Dispose()
        {
        }

        public bool Equals(ICustomDrawOperation? other)
        {
            return other is ScreenEffectDrawOperation operation && operation._bounds == _bounds && operation._look == _look && operation._time.Equals(_time) && operation._onLight == _onLight;
        }

        public override bool Equals(object? obj)
        {
            return obj is ICustomDrawOperation operation && Equals(operation);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(_bounds, _look, _time, _onLight);
        }
    }
}
