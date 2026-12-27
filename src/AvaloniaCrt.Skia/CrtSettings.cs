using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AvaloniaCrt;

/// <summary>The mask type. The mask restricts each beam to the phosphors of its own colour.</summary>
public enum CrtMask
{
    /// <summary>Vertical wires. Each colour's phosphor is a continuous stripe from top to bottom.</summary>
    [Description("Aperture grille")]
    ApertureGrille,

    /// <summary>A sheet of short slots, offset by half a slot in alternate columns, so the stripes are broken into a staggered brick pattern.</summary>
    [Description("Slot mask")]
    SlotMask,

    /// <summary>
    /// A sheet of round holes. The phosphors are dot triads, with each row offset by half a triad
    /// from the previous one. Each dot needs two screen pixels, so the mask is rendered with a
    /// pitch of at least 6.
    /// </summary>
    [Description("Shadow mask")]
    ShadowMask,
}

/// <summary>
/// The settings of the simulated CRT and of the camera recording it. A record of plain values, so
/// it can be serialised to JSON and compared by value.
/// </summary>
public sealed record CrtSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Scanline spacing in screen pixels. At 1, the default, no scanlines are drawn; they fade in up to
    /// about 2.5. Below about 3 there is not enough resolution to show the beam profile.
    /// </summary>
    public double LineHeight { get; set; } = 1;

    /// <summary>Beam spot width at low current, in scanlines. Small values leave black gaps between scanlines.</summary>
    public double SpotSize { get; set; } = 0.25;

    /// <summary>How much the spot widens at full current: 0 is no change and 1 doubles its width, so bright scanlines merge.</summary>
    public double Bloom { get; set; } = 0.8;

    /// <summary>Distance the signal takes to respond to a change along a scanline, in screen pixels. Edges blur to the right.</summary>
    public double Smear { get; set; } = 1.5;

    [JsonConverter(typeof(JsonStringEnumConverter<CrtMask>))]
    public CrtMask Mask { get; set; } = CrtMask.SlotMask;

    /// <summary>Width of one set of red, green and blue phosphors, in screen pixels.</summary>
    public double MaskPitch { get; set; } = 3;

    /// <summary>Mask intensity: 0 is no mask, and at 1 each colour is visible only on its own phosphors.</summary>
    public double MaskStrength { get; set; } = 0.7;

    /// <summary>Constant offset of the red and blue beams from the green beam, in screen pixels.</summary>
    public double Convergence { get; set; } = 0.5;

    /// <summary>Additional offset of the red and blue beams towards the edges, in screen pixels.</summary>
    public double EdgeConvergence { get; set; } = 0.5;

    /// <summary>
    /// Phosphor decay time after the beam passes, in sweeps. This is green's decay time; red's is
    /// 1.5 times as long and blue's is 0.67 times. A colour tube's phosphors decay within one
    /// sweep. From about 0.1 sweeps they still emit light from earlier sweeps, so moving content
    /// leaves a trail, as on the slow phosphors of old green and amber monitors.
    /// </summary>
    public double Persistence { get; set; } = 0.03;

    /// <summary>
    /// A single-gun, single-phosphor tube, as in a green or amber monitor. The picture's luminance
    /// drives the beam, there is no mask or convergence, and all light has the colour of <see
    /// cref="Phosphor"/>.
    /// </summary>
    public bool Monochrome { get; set; } = false;

    /// <summary>The phosphor colour of a monochrome tube, as #RRGGBB.</summary>
    public string Phosphor { get; set; } = GreenPhosphor;

    /// <summary>
    /// Height of the dark band a camera captures at the beam's position, as a fraction of the
    /// screen height. 0 disables it. It is the fraction of each sweep for which the camera's
    /// shutter is closed. <see cref="Persistence"/> softens its edges.
    /// </summary>
    public double Band { get; set; } = 0.03;

    /// <summary>Light scattered inside the glass around bright areas.</summary>
    public double Halation { get; set; } = 0.3;

    /// <summary>Radius of that scattering, in scanlines.</summary>
    public double HalationSpread { get; set; } = 2;

    /// <summary>
    /// Signal noise, different every frame, as an RMS amplitude relative to full white: 0.01 is the
    /// grain of a clean picture, 0.1 is a snowy picture and 1 is static. It is least visible in
    /// dark areas.
    /// </summary>
    public double Noise { get; set; } = 0.01;

    /// <summary>Maximum horizontal offset of a scanline's start, in screen pixels.</summary>
    public double Jitter { get; set; } = 0.15;

    /// <summary>
    /// Amplitude of the constant horizontal weave, in screen pixels. It simulates a transformer or
    /// motor near the tube deflecting the beams at mains frequency.
    /// </summary>
    public double Weave { get; set; } = 0;

    /// <summary>Number of bends in the weave over the height of the screen. Mains interference gives one or two.</summary>
    public double WeaveBends { get; set; } = 2;

    /// <summary>Speed at which the bends travel down the screen, in screen heights per second, as the mains and the screen's refresh drift out of sync. Negative values travel up.</summary>
    public double WeaveDrift { get; set; } = 0.5;

    /// <summary>Initial weave amplitude of a jolt, in screen pixels. A jolt simulates the tube degaussing at power-on or a disturbance in its power supply.</summary>
    public double JoltSize { get; set; } = 30;

    /// <summary>Time a jolt's weave takes to decay, in seconds.</summary>
    public double JoltLength { get; set; } = 1.5;

    /// <summary>Interval between automatic jolts, in seconds. 0 means jolts happen only when triggered.</summary>
    public double JoltEvery { get; set; } = 0;

    /// <summary>
    /// How many times per second the effect is redrawn while the content is not changing. Higher
    /// values make the animated parts (weave, jolts, the rolling band, trails) move more smoothly and
    /// use more GPU time. A real tube refreshes at 60 Hz or more. The display's refresh rate limits
    /// the rate actually reached. Used by <c>CrtBoundary</c>; <see cref="CrtPainter"/> is painted when
    /// its caller chooses.
    /// </summary>
    public double FrameRate { get; set; } = 30;

    /// <summary>Serialises the settings to JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, CrtJson.Default.CrtSettings);

    /// <summary>
    /// Deserialises settings from JSON. Returns null if the text is not settings JSON. Settings
    /// missing from the JSON keep their defaults and unknown properties are ignored, so settings
    /// saved by older and newer versions still load.
    /// </summary>
    public static CrtSettings? FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, CrtJson.Default.CrtSettings);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public const string GreenPhosphor = "#33FF66";
    public const string AmberPhosphor = "#FFB000";
    public const string WhitePhosphor = "#F2F4FF";

    public const double MinLineHeight = 1;
    public const double MaxLineHeight = 10;
    public const double MinSpotSize = 0.1;
    public const double MaxSpotSize = 0.6;
    public const double MaxBloom = 2;
    public const double MaxSmear = 8;
    public const double MinMaskPitch = 3;
    public const double MaxMaskPitch = 12;
    public const double MaxConvergence = 4;
    public const double MinPersistence = 0.005;
    public const double MaxPersistence = 10;
    public const double MaxBand = 0.25;
    public const double MaxHalation = 2;
    public const double MinHalationSpread = 0.5;
    public const double MaxHalationSpread = 8;
    public const double MaxNoise = 1;
    public const double MaxJitter = 2;
    public const double MaxWeave = 100;
    public const double MinWeaveBends = 0.5;
    public const double MaxWeaveBends = 8;
    public const double MaxWeaveDrift = 3;
    public const double MaxJoltSize = 150;
    public const double MinJoltLength = 0.1;
    public const double MaxJoltLength = 10;
    public const double MaxJoltEvery = 60;
    public const double MinFrameRate = 10;
    public const double MaxFrameRate = 120;
}

// Source-generated JSON serialisation, which uses no reflection, so the library works when trimmed
// or compiled ahead of time.
[JsonSourceGenerationOptions(WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(CrtSettings))]
internal sealed partial class CrtJson : JsonSerializerContext;
