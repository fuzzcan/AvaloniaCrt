using System.ComponentModel;
using System.Text.Json.Serialization;

namespace AvaloniaCRT;

public enum ScreenEffectKind
{
    [Description("LCD")]
    Lcd,
    [Description("CRT")]
    Crt,
}

/// <summary>
/// How a picture is made to look like a photograph of an LCD or CRT screen. A record of plain values,
/// so it can be saved as JSON and compared.
/// </summary>
public sealed record ScreenEffectSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>An LCD's subpixel grid, or a CRT's scanlines and stripes, which keep moving.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ScreenEffectKind>))]
    public ScreenEffectKind Kind { get; set; } = ScreenEffectKind.Crt;

    /// <summary>Screen pixels per LCD pixel; 1 is native. Subpixels are never finer than three screen pixels per set.</summary>
    public double PixelSize { get; set; } = 2;

    /// <summary>How distinct each LCD pixel's three subpixels are: 0 a flat block, 1 separate subpixels with black between.</summary>
    public double GridStrength { get; set; } = 0.5;

    /// <summary>How much each LCD pixel is one flat colour: 0 the sharp image, 1 fully blocky.</summary>
    public double Blockiness { get; set; } = 1;

    /// <summary>Red and blue offset from green across the whole window, in screen pixels.</summary>
    public double Fringe { get; set; } = 1.05;

    /// <summary>Extra red/blue offset towards the window's edges, in screen pixels.</summary>
    public double EdgeFringe { get; set; } = 0;

    public double GlowStrength { get; set; } = 0.3;

    /// <summary>In LCD pixels.</summary>
    public double GlowSpread { get; set; } = 3.2;

    /// <summary>Random brightness variation between LCD subpixels: 0 uniform.</summary>
    public double Unevenness { get; set; } = 0.075;

    /// <summary>Camera grain over everything: 0 none.</summary>
    public double Grain { get; set; } = 0.0037;

    /// <summary>Horizontal jitter of CRT scanlines: 1 matches a CRT in good condition, 0 none.</summary>
    public double Sway { get; set; } = 2.5;

    /// <summary>Number of CRT scanlines that sway together as a band, each band blending into the next: 1 sways every line independently.</summary>
    public double SwayHeight { get; set; } = 1;

    /// <summary>Share of the CRT picture swaying at any moment: 1 all of it; less sways only that share of bands, chosen afresh each time.</summary>
    public double SwayCoverage { get; set; } = 0.2;

    /// <summary>Moment-to-moment brightness change of the whole CRT picture, on the same scale as <see cref="Sway"/>.</summary>
    public double Flicker { get; set; } = 0;

    /// <summary>Darkness of the band rolling down the CRT picture, on the same scale as <see cref="Sway"/>.</summary>
    public double Roll { get; set; } = 0.32;

    public const double MaxUnsteadiness = 5;
    public const double MinSwayHeight = 1;
    public const double MaxSwayHeight = 100;
    public const double MaxUnevenness = 0.5;
    public const double MaxGrain = 0.25;
    public const double MinPixelSize = 1;
    public const double MaxPixelSize = 10;
    public const double MaxFringe = 4;
    public const double MaxGlowStrength = 2;
    public const double MinGlowSpread = 0.5;
    public const double MaxGlowSpread = 8;
}
