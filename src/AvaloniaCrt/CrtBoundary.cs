using Avalonia;
using Avalonia.Controls;
using Avalonia.Metadata;

// Registers this library's controls in Avalonia's default XML namespace, so XAML can use
// <CrtBoundary> without an xmlns declaration or a prefix.
[assembly: XmlnsDefinition("https://github.com/avaloniaui", "AvaloniaCrt")]

namespace AvaloniaCrt;

/// <summary>
/// Applies the CRT effect to everything inside it. Wrap it around any part of a window. A boundary
/// nested inside another is rendered by its own effect only; the outer boundary skips that area.
/// <para>
/// Its settings start from those passed to <see cref="Crt.Use"/>, or from <see cref="Settings"/> or
/// the named <see cref="Preset"/>. Any setting set as a property here (<see cref="Monochrome"/>,
/// <see cref="Persistence"/> and so on) overrides that setting only.
/// </para>
/// </summary>
public class CrtBoundary : Decorator
{
    public static readonly StyledProperty<CrtSettings?> SettingsProperty =
        AvaloniaProperty.Register<CrtBoundary, CrtSettings?>(nameof(Settings));

    public static readonly StyledProperty<string?> PresetProperty = AvaloniaProperty.Register<CrtBoundary, string?>(nameof(Preset));

    public static readonly StyledProperty<string?> PhosphorProperty = AvaloniaProperty.Register<CrtBoundary, string?>(nameof(Phosphor));

    public static readonly StyledProperty<bool> CoversPopupsProperty = AvaloniaProperty.Register<CrtBoundary, bool>(nameof(CoversPopups));

    // The effect layer, drawn over the child at the same size: either as one of this control's own
    // visuals, or above everything in the window when it covers popups.
    private readonly CrtLayer _layer = new() { ZIndex = int.MaxValue };

    // Removes the layer from the top of the window, if it is there.
    private Action? _uncover;

    private bool _attached;

    public CrtBoundary()
    {
        _layer.Scope = this;
        VisualChildren.Add(_layer);
    }

    /// <summary>
    /// Whether the effect also covers the dropdowns, menus and tooltips that open over this part of
    /// the window, which are otherwise drawn above it. Intended for a boundary around a window's
    /// whole content. The app must render its popups inside the window for this to work: see
    /// <c>OverlayPopups</c> in the platform options.
    /// </summary>
    public bool CoversPopups
    {
        get => GetValue(CoversPopupsProperty);
        set => SetValue(CoversPopupsProperty, value);
    }

    /// <summary>
    /// Base settings for this boundary, used instead of the global settings. Assign a new object to
    /// change them: changes made to the current object in place are not detected.
    /// </summary>
    public CrtSettings? Settings
    {
        get => GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    /// <summary>
    /// The name of one of the <see cref="CrtPresets"/> to use as this boundary's base settings,
    /// such as "IBM 5151" (see <see cref="CrtPresets.Find"/>). It takes precedence over <see
    /// cref="Settings"/>.
    /// </summary>
    public string? Preset
    {
        get => GetValue(PresetProperty);
        set => SetValue(PresetProperty, value);
    }

    /// <summary>Overrides <see cref="CrtSettings.Phosphor"/> for this boundary.</summary>
    public string? Phosphor
    {
        get => GetValue(PhosphorProperty);
        set => SetValue(PhosphorProperty, value);
    }

    public static readonly StyledProperty<bool?> IsOnProperty = AvaloniaProperty.Register<CrtBoundary, bool?>(nameof(IsOn));

    /// <summary>Overrides <see cref="CrtSettings.Enabled"/> for this boundary.</summary>
    public bool? IsOn
    {
        get => GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    public static readonly StyledProperty<CrtMask?> MaskProperty = AvaloniaProperty.Register<CrtBoundary, CrtMask?>(nameof(Mask));

    /// <summary>Overrides <see cref="CrtSettings.Mask"/> for this boundary.</summary>
    public CrtMask? Mask
    {
        get => GetValue(MaskProperty);
        set => SetValue(MaskProperty, value);
    }

    public static readonly StyledProperty<bool?> MonochromeProperty = AvaloniaProperty.Register<CrtBoundary, bool?>(nameof(Monochrome));

    /// <summary>Overrides <see cref="CrtSettings.Monochrome"/> for this boundary.</summary>
    public bool? Monochrome
    {
        get => GetValue(MonochromeProperty);
        set => SetValue(MonochromeProperty, value);
    }

    public static readonly StyledProperty<double?> LineHeightProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(LineHeight));

    /// <summary>Overrides <see cref="CrtSettings.LineHeight"/> for this boundary.</summary>
    public double? LineHeight
    {
        get => GetValue(LineHeightProperty);
        set => SetValue(LineHeightProperty, value);
    }

    public static readonly StyledProperty<double?> SpotSizeProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(SpotSize));

    /// <summary>Overrides <see cref="CrtSettings.SpotSize"/> for this boundary.</summary>
    public double? SpotSize
    {
        get => GetValue(SpotSizeProperty);
        set => SetValue(SpotSizeProperty, value);
    }

    public static readonly StyledProperty<double?> BloomProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Bloom));

    /// <summary>Overrides <see cref="CrtSettings.Bloom"/> for this boundary.</summary>
    public double? Bloom
    {
        get => GetValue(BloomProperty);
        set => SetValue(BloomProperty, value);
    }

    public static readonly StyledProperty<double?> SmearProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Smear));

    /// <summary>Overrides <see cref="CrtSettings.Smear"/> for this boundary.</summary>
    public double? Smear
    {
        get => GetValue(SmearProperty);
        set => SetValue(SmearProperty, value);
    }

    public static readonly StyledProperty<double?> MaskPitchProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(MaskPitch));

    /// <summary>Overrides <see cref="CrtSettings.MaskPitch"/> for this boundary.</summary>
    public double? MaskPitch
    {
        get => GetValue(MaskPitchProperty);
        set => SetValue(MaskPitchProperty, value);
    }

    public static readonly StyledProperty<double?> MaskStrengthProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(MaskStrength));

    /// <summary>Overrides <see cref="CrtSettings.MaskStrength"/> for this boundary.</summary>
    public double? MaskStrength
    {
        get => GetValue(MaskStrengthProperty);
        set => SetValue(MaskStrengthProperty, value);
    }

    public static readonly StyledProperty<double?> ConvergenceProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Convergence));

    /// <summary>Overrides <see cref="CrtSettings.Convergence"/> for this boundary.</summary>
    public double? Convergence
    {
        get => GetValue(ConvergenceProperty);
        set => SetValue(ConvergenceProperty, value);
    }

    public static readonly StyledProperty<double?> EdgeConvergenceProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(EdgeConvergence));

    /// <summary>Overrides <see cref="CrtSettings.EdgeConvergence"/> for this boundary.</summary>
    public double? EdgeConvergence
    {
        get => GetValue(EdgeConvergenceProperty);
        set => SetValue(EdgeConvergenceProperty, value);
    }

    public static readonly StyledProperty<double?> PersistenceProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Persistence));

    /// <summary>Overrides <see cref="CrtSettings.Persistence"/> for this boundary.</summary>
    public double? Persistence
    {
        get => GetValue(PersistenceProperty);
        set => SetValue(PersistenceProperty, value);
    }

    public static readonly StyledProperty<double?> BandProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Band));

    /// <summary>Overrides <see cref="CrtSettings.Band"/> for this boundary.</summary>
    public double? Band
    {
        get => GetValue(BandProperty);
        set => SetValue(BandProperty, value);
    }

    public static readonly StyledProperty<double?> HalationProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Halation));

    /// <summary>Overrides <see cref="CrtSettings.Halation"/> for this boundary.</summary>
    public double? Halation
    {
        get => GetValue(HalationProperty);
        set => SetValue(HalationProperty, value);
    }

    public static readonly StyledProperty<double?> HalationSpreadProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(HalationSpread));

    /// <summary>Overrides <see cref="CrtSettings.HalationSpread"/> for this boundary.</summary>
    public double? HalationSpread
    {
        get => GetValue(HalationSpreadProperty);
        set => SetValue(HalationSpreadProperty, value);
    }

    public static readonly StyledProperty<double?> NoiseProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Noise));

    /// <summary>Overrides <see cref="CrtSettings.Noise"/> for this boundary.</summary>
    public double? Noise
    {
        get => GetValue(NoiseProperty);
        set => SetValue(NoiseProperty, value);
    }

    public static readonly StyledProperty<double?> JitterProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Jitter));

    /// <summary>Overrides <see cref="CrtSettings.Jitter"/> for this boundary.</summary>
    public double? Jitter
    {
        get => GetValue(JitterProperty);
        set => SetValue(JitterProperty, value);
    }

    public static readonly StyledProperty<double?> WeaveProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(Weave));

    /// <summary>Overrides <see cref="CrtSettings.Weave"/> for this boundary.</summary>
    public double? Weave
    {
        get => GetValue(WeaveProperty);
        set => SetValue(WeaveProperty, value);
    }

    public static readonly StyledProperty<double?> WeaveBendsProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(WeaveBends));

    /// <summary>Overrides <see cref="CrtSettings.WeaveBends"/> for this boundary.</summary>
    public double? WeaveBends
    {
        get => GetValue(WeaveBendsProperty);
        set => SetValue(WeaveBendsProperty, value);
    }

    public static readonly StyledProperty<double?> WeaveDriftProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(WeaveDrift));

    /// <summary>Overrides <see cref="CrtSettings.WeaveDrift"/> for this boundary.</summary>
    public double? WeaveDrift
    {
        get => GetValue(WeaveDriftProperty);
        set => SetValue(WeaveDriftProperty, value);
    }

    public static readonly StyledProperty<double?> JoltSizeProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(JoltSize));

    /// <summary>Overrides <see cref="CrtSettings.JoltSize"/> for this boundary.</summary>
    public double? JoltSize
    {
        get => GetValue(JoltSizeProperty);
        set => SetValue(JoltSizeProperty, value);
    }

    public static readonly StyledProperty<double?> JoltLengthProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(JoltLength));

    /// <summary>Overrides <see cref="CrtSettings.JoltLength"/> for this boundary.</summary>
    public double? JoltLength
    {
        get => GetValue(JoltLengthProperty);
        set => SetValue(JoltLengthProperty, value);
    }

    public static readonly StyledProperty<double?> JoltEveryProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(JoltEvery));

    /// <summary>Overrides <see cref="CrtSettings.JoltEvery"/> for this boundary.</summary>
    public double? JoltEvery
    {
        get => GetValue(JoltEveryProperty);
        set => SetValue(JoltEveryProperty, value);
    }

    public static readonly StyledProperty<double?> FrameRateProperty = AvaloniaProperty.Register<CrtBoundary, double?>(nameof(FrameRate));

    /// <summary>Overrides <see cref="CrtSettings.FrameRate"/> for this boundary.</summary>
    public double? FrameRate
    {
        get => GetValue(FrameRateProperty);
        set => SetValue(FrameRateProperty, value);
    }

    /// <summary>Triggers a jolt on this boundary only (see <see cref="Crt.Jolt"/>).</summary>
    public void Jolt() => _layer.JoltOwn();

    // This boundary's own settings, or null if it uses the global settings unchanged.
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

        if (FrameRate is { } frameRate)
        {
            look.FrameRate = frameRate;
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

    // A boundary that overrides only some settings follows changes to the others.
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

    // Places the layer where it belongs: above everything in the window, or over the child.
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
