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

namespace AvaloniaCrt;

/// <summary>
/// Applies the CRT effect to the content beneath it: scanlines, mask, colour fringing from the
/// beams, and glow around bright areas. A <see cref="CrtBoundary"/> places one over its content.
/// </summary>
internal sealed class CrtLayer : Control
{
    // A CRT picture is always animated, so the layer redraws at an interval whether or not the
    // content changed. The interval follows CrtSettings.FrameRate (see OnLookChanged).
    private readonly DispatcherTimer _tubeTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };

    // The content beneath the layer as rendered, before the effect is applied.
    private readonly CleanPicture _clean = new();

    public CrtLayer()
    {
        _clean.Incomplete += () => Dispatcher.UIThread.Post(InvalidateVisual);
        IsHitTestVisible = false;
        _tubeTimer.Tick += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>
    /// Places the layer above everything in a window, including its dropdowns and menus, over the
    /// interior of <paramref name="frame"/> (the area inside its border, if it has one). Returns an
    /// action that removes it again.
    /// </summary>
    internal Action Cover(TopLevel window, Control frame)
    {
        if (OverlayLayer.GetOverlayLayer(window) is not { } overlay)
        {
            return () => { };
        }

        // The overlay is a Canvas, which leaves children at their requested position and size, so
        // the layer is positioned and sized to match the frame. 'on' is the canvas that hosts the
        // layer: the overlay, until a popup layer exists above it.
        Canvas on = overlay;
        overlay.Children.Add(this);
        void Fit()
        {
            var inside = new Rect(frame.Bounds.Size);
            if (frame is Border border)
            {
                inside = inside.Deflate(border.BorderThickness);
            }

            var at = frame.TranslatePoint(inside.Position, on) ?? inside.Position;
            Canvas.SetLeft(this, at.X);
            Canvas.SetTop(this, at.Y);
            Width = Math.Max(0, inside.Width);
            Height = Math.Max(0, inside.Height);
        }

        // Avalonia 12 draws popups that are hosted in the window (see OverlayPopups in the platform
        // options) on a separate layer above the overlay, created when the first popup opens. The
        // effect layer then moves up to that layer, otherwise menus and dropdowns would be drawn
        // over the effect. That layer's type is not public, so it is identified by name. Avalonia
        // 11 has no such layer and puts popups on the overlay.
        var layers = overlay.GetVisualAncestors().OfType<VisualLayerManager>().FirstOrDefault();
        void Raise()
        {
            if (ReferenceEquals(on, overlay) && layers?.GetVisualChildren().FirstOrDefault(child => child.GetType().Name == "PopupOverlayLayer") is Canvas popups)
            {
                overlay.Children.Remove(this);
                popups.Children.Add(this);
                on = popups;
            }
        }

        // Any layout change may have moved or resized the frame, or created the popup layer.
        void LaidOut(object? sender, EventArgs e)
        {
            Raise();
            Fit();
        }

        window.LayoutUpdated += LaidOut;
        Raise();
        Fit();
        return () =>
        {
            window.LayoutUpdated -= LaidOut;
            on.Children.Remove(this);
            Width = Height = double.NaN;
        };
    }

    // Every attached layer, used to find the boundaries nested inside another. Only used on the UI
    // thread.
    private static readonly List<CrtLayer> Attached = [];

    private CrtSettings? _settings;

    // The time this layer alone was last jolted, on the clock.
    private double _ownJoltAt = double.NegativeInfinity;

    // This layer's own settings, for a boundary that differs from the global settings. Null, the
    // default, uses the global settings.
    public CrtSettings? Settings
    {
        get => _settings;
        set
        {
            _settings = value;
            OnLookChanged();
        }
    }

    // The visual whose content this layer covers. Any part of it that is covered by a nested
    // boundary's layer is left to that layer, so no content is processed twice. If unset, it is the
    // layer's visual parent.
    internal Visual? Scope { get; set; }

    private CrtSettings LookNow => _settings ?? Crt.Settings;

    // Triggers a jolt on this layer only.
    internal void JoltOwn()
    {
        _ownJoltAt = Crt.Seconds;
        InvalidateVisual();
    }

    // The areas of this layer that are covered by nested boundaries, in this layer's coordinates.
    private Rect[] InnerScreens()
    {
        var scope = Scope ?? this.GetVisualParent();
        List<Rect>? inner = null;
        foreach (var other in Attached)
        {
            if (!ReferenceEquals(other, this) && other.LookNow.Enabled && other.IsEffectivelyVisible
                && (other.Scope ?? other.GetVisualParent()) is { } within && scope is not null && scope.IsVisualAncestorOf(within)
                && other.ShownIn(this, scope) is { } shown)
            {
                (inner ??= []).Add(shown);
            }
        }

        return inner?.ToArray() ?? [];
    }

    // The part of this layer that is not clipped by any ancestor up to the scope (for example a
    // scroll viewer it is partly scrolled out of), in another layer's coordinates.
    private Rect? ShownIn(Visual other, Visual scope)
    {
        if (BoundsIn(this, other) is not { } shown)
        {
            return null;
        }

        for (var above = this.GetVisualParent(); above is not null && !ReferenceEquals(above, scope); above = above.GetVisualParent())
        {
            if (above.ClipToBounds && BoundsIn(above, other) is { } clip)
            {
                shown = shown.Intersect(clip);
            }
        }

        return shown.Width > 0 && shown.Height > 0 ? shown : null;
    }

    // A visual's bounds in another visual's coordinates. The whole rectangle is transformed, not
    // only its corner, so that a scale between the two (a LayoutTransformControl, say) is applied
    // to its size as well.
    private static Rect? BoundsIn(Visual visual, Visual other) =>
        visual.TransformToVisual(other) is { } toOther ? new Rect(visual.Bounds.Size).TransformToAABB(toOther) : null;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Attached.Add(this);
        Crt.SettingsChanged += OnLookChanged;
        Crt.Redraw += InvalidateVisual;
        OnLookChanged();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Crt.SettingsChanged -= OnLookChanged;
        Crt.Redraw -= InvalidateVisual;
        Attached.Remove(this);
        _tubeTimer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLookChanged()
    {
        var look = LookNow;
        var interval = TimeSpan.FromSeconds(1 / Math.Clamp(look.FrameRate, CrtSettings.MinFrameRate, CrtSettings.MaxFrameRate));
        if (_tubeTimer.Interval != interval)
        {
            _tubeTimer.Interval = interval;
        }

        _tubeTimer.IsEnabled = look.Enabled;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var look = LookNow;
        if (!look.Enabled || !CrtPainter.IsAvailable || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        context.Custom(new CrtDrawOperation(new Rect(Bounds.Size), look, (float)Crt.Seconds, (float)(Crt.Seconds - Math.Max(Crt.JoltedAt, _ownJoltAt)), Crt.OnLight ?? IsLight(ActualThemeVariant), _clean, InnerScreens()));
    }

    // A variant that inherits from the light variant counts as light.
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
    /// The window's content without the effect, accumulated across frames as each region is
    /// redrawn. It covers only the layer, so sampling past its edges returns its own edge pixels,
    /// not undrawn pixels. Only used on the render thread.
    /// </summary>
    private sealed class CleanPicture
    {
        private SKSurface? _surface;
        private SKRectI _whole;

        /// <summary>Raised when the stored image does not yet cover the whole area, so it must be redrawn in full once.</summary>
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

            // Snapshot the whole surface: a partial snapshot would copy the pixels first, while a
            // full one shares them, so the fresh region is copied only once.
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

        /// <summary>Intermediate surfaces used by the effect, reused between frames.</summary>
        public CrtScratch Scratch { get; } = new();
    }

    private sealed class CrtDrawOperation : ICustomDrawOperation
    {
        private readonly Rect _bounds;
        private readonly CrtSettings _look;
        private readonly float _time;
        private readonly float _sinceJolt;
        private readonly Rect[] _inner;
        private readonly bool _onLight;
        private readonly CleanPicture _clean;

        public CrtDrawOperation(Rect bounds, CrtSettings look, float time, float sinceJolt, bool onLight, CleanPicture clean, Rect[] inner)
        {
            _inner = inner;
            _sinceJolt = sinceJolt;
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
            // Only the dirty region is freshly drawn. Around it the surface still holds the
            // previous frame with the effect applied, and sampling glow or fringes from that would
            // apply the effect twice and leave a dark line along the redrawn edge. So fresh regions
            // are stored without the effect, and the effect is computed from the stored image.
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

            // The dirty region, expanded by the distance its glow and fringes reach.
            var reach = (int)Math.Ceiling(CrtPainter.GlowSpread(_look) * 3) + 2;
            var taken = fresh;
            taken.Inflate(reach, reach);
            taken.Intersect(whole);
            // Snapshot the whole surface: a partial snapshot copies pixels, while a full one shares
            // the stored image's pixels.
            using var image = kept.Snapshot();
            if (image is null)
            {
                return;
            }

            canvas.Save();
            canvas.ClipRect(SKRect.Create(0, 0, (float)_bounds.Width, (float)_bounds.Height));
            // Nested boundaries apply their own effect and were drawn before this one, so their
            // areas are clipped out.
            var inner = _inner.Select(own => canvas.TotalMatrix.MapRect(new SKRect((float)own.Left, (float)own.Top, (float)own.Right, (float)own.Bottom))).ToArray();
            canvas.ResetMatrix();
            foreach (var own in inner)
            {
                canvas.ClipRect(own, SKClipOperation.Difference);
            }


            CrtPainter.Paint(canvas, lease.GrContext, image, whole.Location, taken, screen, SKShaderTileMode.Clamp, _look, _time, _onLight, _clean.Scratch, _sinceJolt);

            canvas.Restore();
        }

        public void Dispose()
        {
        }

        public bool Equals(ICustomDrawOperation? other)
        {
            return other is CrtDrawOperation operation && operation._bounds == _bounds && operation._look == _look && operation._time.Equals(_time) && operation._onLight == _onLight;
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
