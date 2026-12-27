using Avalonia;
using Avalonia.Controls;
using Avalonia.Metadata;

// Puts this library's controls among Avalonia's own in XAML, so they need no xmlns of their own:
// <CrtBoundary>, not <crt:CrtBoundary>.
[assembly: XmlnsDefinition("https://github.com/avaloniaui", "AvaloniaCrt")]

namespace AvaloniaCrt;

/// <summary>
/// Shows what's inside it as if on a CRT of its own: wrap it round any part of a window. A screen
/// inside another is shown on its own tube only, the outer one leaving it alone.
/// <para>
/// Its settings start as those given to <see cref="Crt.Use"/>, or as
/// <see cref="Settings"/> or the <see cref="Preset"/> named, and any setting given here by name
/// (<see cref="Monochrome"/>, <see cref="Persistence"/> and the rest) replaces that one alone.
/// </para>
/// </summary>
public class CrtBoundary : Decorator
{
    public static readonly StyledProperty<CrtSettings?> SettingsProperty =
        AvaloniaProperty.Register<CrtBoundary, CrtSettings?>(nameof(Settings));

    public static readonly StyledProperty<string?> PresetProperty = AvaloniaProperty.Register<CrtBoundary, string?>(nameof(Preset));

    public static readonly StyledProperty<string?> PhosphorProperty = AvaloniaProperty.Register<CrtBoundary, string?>(nameof(Phosphor));

    public static readonly StyledProperty<bool> CoversPopupsProperty = AvaloniaProperty.Register<CrtBoundary, bool>(nameof(CoversPopups));

    // Drawn over the child, which it's the same size as: as one of this control's own visuals, or
    // above everything in the window when it's to cover popups.
    private readonly CrtLayer _layer = new() { ZIndex = int.MaxValue };

    // Takes the layer back off the top of the window, when it's there.
    private Action? _uncover;

    private bool _attached;

    public CrtBoundary()
    {
        _layer.Scope = this;
        VisualChildren.Add(_layer);
    }

    /// <summary>
    /// Whether the effect also covers the dropdowns, menus and tooltips that open over this part of
    /// the window, which are otherwise drawn above it. For a boundary round the whole of a window's
    /// content. The app must draw its popups inside the window for it to reach them: see
    /// <c>OverlayPopups</c> in the platform's options.
    /// </summary>
    public bool CoversPopups
    {
        get => GetValue(CoversPopupsProperty);
        set => SetValue(CoversPopupsProperty, value);
    }

    /// <summary>
    /// Settings for this screen to start from, in place of those every screen shares. Give it new
    /// settings to change them: changing the ones it has in place isn't noticed.
    /// </summary>
    public CrtSettings? Settings
    {
        get => GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    /// <summary>
    /// The name of one of <see cref="CrtPresets"/> for this screen to start from, such as
    /// "IBM 5151" (see <see cref="CrtPresets.Find"/>). It comes before <see cref="Settings"/>.
    /// </summary>
    public string? Preset
    {
        get => GetValue(PresetProperty);
        set => SetValue(PresetProperty, value);
    }

    /// <summary>This screen's <see cref="CrtSettings.Phosphor"/>, if it's to differ.</summary>
    public string? Phosphor
    {
        get => GetValue(PhosphorProperty);
        set => SetValue(PhosphorProperty, value);
    }

    public static readonly StyledProperty<bool?> IsOnProperty = AvaloniaProperty.Register<CrtBoundary, bool?>(nameof(IsOn));

    /// <summary>This screen's <see cref="CrtSettings.Enabled"/>, if it's to differ.</summary>
    public bool? IsOn
    {
        get => GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    public static readonly StyledProperty<CrtMask?> MaskProperty = AvaloniaProperty.Register<CrtBoundary, CrtMask?>(nameof(Mask));

    /// <summary>This screen's <see cref="CrtSettings.Mask"/>, if it's to differ.</summary>
    public CrtMask? Mask
    {
        get => GetValue(MaskProperty);
        set => SetValue(MaskProperty, value);
    }

    public static readonly StyledProperty<bool?> MonochromeProperty = AvaloniaProperty.Register<CrtBoundary, bool?>(nameof(Monochrome));

    /// <summary>This screen's <see cref="CrtSettings.Monochrome"/>, if it's to differ.</summary>
    public bool? Monochrome
    {
        get => GetValue(MonochromeProperty);
        set => SetValue(MonochromeProperty, value);
    }

    public static readonly StyledProperty<double?> LineHeightProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(LineHeight));

    /// <summary>This screen's <see cref="CrtSettings.LineHeight"/>, if it's to differ.</summary>
    public double? LineHeight
    {
        get => GetValue(LineHeightProperty);
        set => SetValue(LineHeightProperty, value);
    }

    public static readonly StyledProperty<double?> SpotSizeProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(SpotSize));

    /// <summary>This screen's <see cref="CrtSettings.SpotSize"/>, if it's to differ.</summary>
    public double? SpotSize
    {
        get => GetValue(SpotSizeProperty);
        set => SetValue(SpotSizeProperty, value);
    }

    public static readonly StyledProperty<double?> BloomProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Bloom));

    /// <summary>This screen's <see cref="CrtSettings.Bloom"/>, if it's to differ.</summary>
    public double? Bloom
    {
        get => GetValue(BloomProperty);
        set => SetValue(BloomProperty, value);
    }

    public static readonly StyledProperty<double?> SmearProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Smear));

    /// <summary>This screen's <see cref="CrtSettings.Smear"/>, if it's to differ.</summary>
    public double? Smear
    {
        get => GetValue(SmearProperty);
        set => SetValue(SmearProperty, value);
    }

    public static readonly StyledProperty<double?> MaskPitchProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(MaskPitch));

    /// <summary>This screen's <see cref="CrtSettings.MaskPitch"/>, if it's to differ.</summary>
    public double? MaskPitch
    {
        get => GetValue(MaskPitchProperty);
        set => SetValue(MaskPitchProperty, value);
    }

    public static readonly StyledProperty<double?> MaskStrengthProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(MaskStrength));

    /// <summary>This screen's <see cref="CrtSettings.MaskStrength"/>, if it's to differ.</summary>
    public double? MaskStrength
    {
        get => GetValue(MaskStrengthProperty);
        set => SetValue(MaskStrengthProperty, value);
    }

    public static readonly StyledProperty<double?> ConvergenceProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Convergence));

    /// <summary>This screen's <see cref="CrtSettings.Convergence"/>, if it's to differ.</summary>
    public double? Convergence
    {
        get => GetValue(ConvergenceProperty);
        set => SetValue(ConvergenceProperty, value);
    }

    public static readonly StyledProperty<double?> EdgeConvergenceProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(EdgeConvergence));

    /// <summary>This screen's <see cref="CrtSettings.EdgeConvergence"/>, if it's to differ.</summary>
    public double? EdgeConvergence
    {
        get => GetValue(EdgeConvergenceProperty);
        set => SetValue(EdgeConvergenceProperty, value);
    }

    public static readonly StyledProperty<double?> PersistenceProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Persistence));

    /// <summary>This screen's <see cref="CrtSettings.Persistence"/>, if it's to differ.</summary>
    public double? Persistence
    {
        get => GetValue(PersistenceProperty);
        set => SetValue(PersistenceProperty, value);
    }

    public static readonly StyledProperty<double?> BandProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Band));

    /// <summary>This screen's <see cref="CrtSettings.Band"/>, if it's to differ.</summary>
    public double? Band
    {
        get => GetValue(BandProperty);
        set => SetValue(BandProperty, value);
    }

    public static readonly StyledProperty<double?> HalationProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Halation));

    /// <summary>This screen's <see cref="CrtSettings.Halation"/>, if it's to differ.</summary>
    public double? Halation
    {
        get => GetValue(HalationProperty);
        set => SetValue(HalationProperty, value);
    }

    public static readonly StyledProperty<double?> HalationSpreadProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(HalationSpread));

    /// <summary>This screen's <see cref="CrtSettings.HalationSpread"/>, if it's to differ.</summary>
    public double? HalationSpread
    {
        get => GetValue(HalationSpreadProperty);
        set => SetValue(HalationSpreadProperty, value);
    }

    public static readonly StyledProperty<double?> NoiseProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Noise));

    /// <summary>This screen's <see cref="CrtSettings.Noise"/>, if it's to differ.</summary>
    public double? Noise
    {
        get => GetValue(NoiseProperty);
        set => SetValue(NoiseProperty, value);
    }

    public static readonly StyledProperty<double?> JitterProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Jitter));

    /// <summary>This screen's <see cref="CrtSettings.Jitter"/>, if it's to differ.</summary>
    public double? Jitter
    {
        get => GetValue(JitterProperty);
        set => SetValue(JitterProperty, value);
    }

    public static readonly StyledProperty<double?> WeaveProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Weave));

    /// <summary>This screen's <see cref="CrtSettings.Weave"/>, if it's to differ.</summary>
    public double? Weave
    {
        get => GetValue(WeaveProperty);
        set => SetValue(WeaveProperty, value);
    }

    public static readonly StyledProperty<double?> WeaveBendsProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(WeaveBends));

    /// <summary>This screen's <see cref="CrtSettings.WeaveBends"/>, if it's to differ.</summary>
    public double? WeaveBends
    {
        get => GetValue(WeaveBendsProperty);
        set => SetValue(WeaveBendsProperty, value);
    }

    public static readonly StyledProperty<double?> WeaveDriftProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(WeaveDrift));

    /// <summary>This screen's <see cref="CrtSettings.WeaveDrift"/>, if it's to differ.</summary>
    public double? WeaveDrift
    {
        get => GetValue(WeaveDriftProperty);
        set => SetValue(WeaveDriftProperty, value);
    }

    public static readonly StyledProperty<double?> JoltSizeProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(JoltSize));

    /// <summary>This screen's <see cref="CrtSettings.JoltSize"/>, if it's to differ.</summary>
    public double? JoltSize
    {
        get => GetValue(JoltSizeProperty);
        set => SetValue(JoltSizeProperty, value);
    }

    public static readonly StyledProperty<double?> JoltLengthProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(JoltLength));

    /// <summary>This screen's <see cref="CrtSettings.JoltLength"/>, if it's to differ.</summary>
    public double? JoltLength
    {
        get => GetValue(JoltLengthProperty);
        set => SetValue(JoltLengthProperty, value);
    }

    public static readonly StyledProperty<double?> JoltEveryProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(JoltEvery));

    /// <summary>This screen's <see cref="CrtSettings.JoltEvery"/>, if it's to differ.</summary>
    public double? JoltEvery
    {
        get => GetValue(JoltEveryProperty);
        set => SetValue(JoltEveryProperty, value);
    }

    /// <summary>Jolts this screen's picture alone (see <see cref="Crt.Jolt"/>).</summary>
    public void Jolt() => _layer.JoltOwn();

    // The settings this screen has of its own, or null if it's just as every other.
    private CrtSettings? Own()
    {
        var from = CrtPresets.Find(Preset)?.Settings ?? Settings;
        var look = (from ?? Crt.Settings) with { };
        if (Phosphor is { } phosphor)
        {
            look.Phosphor = phosphor;
        }

        if (IsOn is { } isOn)
        {
            look.Enabled = isOn;
        }

        if (Mask is { } mask)
        {
            look.Mask = mask;
        }

        if (Monochrome is { } monochrome)
        {
            look.Monochrome = monochrome;
        }

        if (LineHeight is { } lineHeight)
        {
            look.LineHeight = lineHeight;
        }

        if (SpotSize is { } spotSize)
        {
            look.SpotSize = spotSize;
        }

        if (Bloom is { } bloom)
        {
            look.Bloom = bloom;
        }

        if (Smear is { } smear)
        {
            look.Smear = smear;
        }

        if (MaskPitch is { } maskPitch)
        {
            look.MaskPitch = maskPitch;
        }

        if (MaskStrength is { } maskStrength)
        {
            look.MaskStrength = maskStrength;
        }

        if (Convergence is { } convergence)
        {
            look.Convergence = convergence;
        }

        if (EdgeConvergence is { } edgeConvergence)
        {
            look.EdgeConvergence = edgeConvergence;
        }

        if (Persistence is { } persistence)
        {
            look.Persistence = persistence;
        }

        if (Band is { } band)
        {
            look.Band = band;
        }

        if (Halation is { } halation)
        {
            look.Halation = halation;
        }

        if (HalationSpread is { } halationSpread)
        {
            look.HalationSpread = halationSpread;
        }

        if (Noise is { } noise)
        {
            look.Noise = noise;
        }

        if (Jitter is { } jitter)
        {
            look.Jitter = jitter;
        }

        if (Weave is { } weave)
        {
            look.Weave = weave;
        }

        if (WeaveBends is { } weaveBends)
        {
            look.WeaveBends = weaveBends;
        }

        if (WeaveDrift is { } weaveDrift)
        {
            look.WeaveDrift = weaveDrift;
        }

        if (JoltSize is { } joltSize)
        {
            look.JoltSize = joltSize;
        }

        if (JoltLength is { } joltLength)
        {
            look.JoltLength = joltLength;
        }

        if (JoltEvery is { } joltEvery)
        {
            look.JoltEvery = joltEvery;
        }

        return from is null && look == Crt.Settings ? null : look;
    }

    private void UseOwn() => _layer.Settings = Own();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CoversPopupsProperty)
        {
            Place();
        }
        else if (change.Property.OwnerType == typeof(CrtBoundary))
        {
            UseOwn();
        }
    }

    // A screen that changes only some settings follows the rest as they change.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        Crt.SettingsChanged += UseOwn;
        UseOwn();
        Place();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Crt.SettingsChanged -= UseOwn;
        Place();
        base.OnDetachedFromVisualTree(e);
    }

    // Puts the layer where it belongs: above everything in the window, or over the child.
    private void Place()
    {
        _uncover?.Invoke();
        _uncover = null;
        if (_attached && CoversPopups && TopLevel.GetTopLevel(this) is { } window)
        {
            VisualChildren.Remove(_layer);
            _uncover = _layer.Cover(window, this);
        }
        else if (!VisualChildren.Contains(_layer))
        {
            VisualChildren.Add(_layer);
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        if (VisualChildren.Contains(_layer))
        {
            _layer.Measure(size);
        }

        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        if (VisualChildren.Contains(_layer))
        {
            _layer.Arrange(new Rect(size));
        }

        return size;
    }
}
