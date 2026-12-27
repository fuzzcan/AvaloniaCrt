using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AvaloniaCrt;

/// <summary>What keeps each beam to its own colour's phosphors.</summary>
public enum CrtMask
{
    /// <summary>Vertical wires, so each colour's phosphor is an unbroken stripe from top to bottom.</summary>
    [Description("Aperture grille")]
    ApertureGrille,

    /// <summary>A sheet of short slots, each column's set half a slot lower than the last, so the stripes are broken into bricks.</summary>
    [Description("Slot mask")]
    SlotMask,

    /// <summary>
    /// A sheet of round holes, so the phosphors are dots in threes, each row half a set along from
    /// the last. The dots need two screen pixels each, so it's drawn at a pitch of at least 6.
    /// </summary>
    [Description("Shadow mask")]
    ShadowMask,
}

/// <summary>
/// The CRT a picture is shown on, and the camera filming it. A record of plain values, so it can be
/// saved as JSON and compared.
/// </summary>
public sealed record CrtSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>Screen pixels from one scan line to the next. Below about 3 there is no room to show a beam's shape.</summary>
    public double LineHeight { get; set; } = 3;

    /// <summary>How wide a faint beam's spot is, in scan lines: small leaves black between the lines.</summary>
    public double SpotSize { get; set; } = 0.25;

    /// <summary>How much wider the spot is at full current: 0 the same, 1 twice as wide, so bright lines merge.</summary>
    public double Bloom { get; set; } = 0.8;

    /// <summary>How far along a line the signal takes to change, in screen pixels. Edges trail off to the right.</summary>
    public double Smear { get; set; } = 1.5;

    [JsonConverter(typeof(JsonStringEnumConverter<CrtMask>))]
    public CrtMask Mask { get; set; } = CrtMask.SlotMask;

    /// <summary>Screen pixels across one set of red, green and blue phosphors.</summary>
    public double MaskPitch { get; set; } = 3;

    /// <summary>How much of the mask shows: 0 none, 1 each colour only on its own phosphors.</summary>
    public double MaskStrength { get; set; } = 0.7;

    /// <summary>How far from the green beam the red and blue land everywhere, in screen pixels.</summary>
    public double Convergence { get; set; } = 0.5;

    /// <summary>How much further apart they land towards the edges, in screen pixels.</summary>
    public double EdgeConvergence { get; set; } = 0.5;

    /// <summary>
    /// How long the phosphors glow after the beam passes, in sweeps of the screen. The red glows half
    /// as long again, the blue a third less. A colour tube's fade within a sweep; from about a
    /// tenth of one they still show what earlier sweeps drew, so anything that moves leaves a trail,
    /// as on the slow phosphors of old green and amber monitors.
    /// </summary>
    public double Persistence { get; set; } = 0.03;

    /// <summary>
    /// A tube with one gun and one phosphor, as in a green or amber monitor: the picture's
    /// brightness alone drives the beam, there is no mask and nothing to converge, and the light is
    /// all of the colour of <see cref="Phosphor"/>.
    /// </summary>
    public bool Monochrome { get; set; } = false;

    /// <summary>The colour a monochrome tube's phosphor glows, as #RRGGBB.</summary>
    public string Phosphor { get; set; } = GreenPhosphor;

    /// <summary>
    /// How much of the screen's height the dark band covers that a camera catches where the beam
    /// is: 0 none. It's the share of each sweep of the screen the camera's shutter is shut for, and
    /// the phosphors' <see cref="Persistence"/> softens its edges.
    /// </summary>
    public double Band { get; set; } = 0.03;

    /// <summary>Light scattered inside the glass around bright areas.</summary>
    public double Halation { get; set; } = 0.3;

    /// <summary>How far that light spreads, in scan lines.</summary>
    public double HalationSpread { get; set; } = 2;

    /// <summary>
    /// Noise on the signal, different every frame, as a fraction of full white (its RMS size):
    /// 0.01 is a clean picture's grain, 0.1 a snowy one, and 1 is static. It shows least in
    /// dark areas.
    /// </summary>
    public double Noise { get; set; } = 0.01;

    /// <summary>How far a scan line can start early or late, in screen pixels.</summary>
    public double Jitter { get; set; } = 0.15;

    /// <summary>
    /// How far the picture weaves from side to side all the time, in screen pixels, as from a
    /// transformer or motor near the tube pushing the beams about at the mains' frequency.
    /// </summary>
    public double Weave { get; set; } = 0;

    /// <summary>How many bends the weave has down the screen. The mains gives one or two.</summary>
    public double WeaveBends { get; set; } = 2;

    /// <summary>How fast the bends travel down the picture, in screens a second, as the mains and the screen drift out of step. Negative travels up.</summary>
    public double WeaveDrift { get; set; } = 0.5;

    /// <summary>How far a jolt makes the picture weave at its start, in screen pixels, as when the tube is degaussed at switching on or the supply is disturbed.</summary>
    public double JoltSize { get; set; } = 30;

    /// <summary>How long a jolt's weave takes to die away, in seconds.</summary>
    public double JoltLength { get; set; } = 1.5;

    /// <summary>Seconds from one jolt to the next of its own accord; 0 leaves it to whoever asks for one.</summary>
    public double JoltEvery { get; set; } = 0;

    /// <summary>The settings as JSON, to save or pass on.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, CrtJson.Default.CrtSettings);

    /// <summary>
    /// The settings a piece of JSON holds, or null if it isn't settings at all. A setting it leaves
    /// out keeps its default, and anything else in it is passed over, so settings saved by an
    /// older or newer version still load.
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
}

// Reads and writes the settings without reflection, so the library can be trimmed and compiled
// ahead of time.
[JsonSourceGenerationOptions(WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(CrtSettings))]
internal sealed partial class CrtJson : JsonSerializerContext;
