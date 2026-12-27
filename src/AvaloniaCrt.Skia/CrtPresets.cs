namespace AvaloniaCrt;

/// <summary>A named set of settings.</summary>
public sealed class CrtPreset
{
    private readonly CrtSettings _settings;

    internal CrtPreset(string name, string description, CrtSettings settings)
    {
        Name = name;
        Description = description;
        _settings = settings;
    }

    public string Name { get; }

    /// <summary>A description of the device and of the characteristics the settings reproduce.</summary>
    public string Description { get; }

    /// <summary>Returns a new copy each time, so modifying it does not change the preset.</summary>
    public CrtSettings Settings => _settings with { };

    public override string ToString() => Name;
}

/// <summary>
/// Settings modelled on specific CRTs. Each preset's mask type, phosphor colour and monochrome flag
/// match the real device. The other values are tuned to the device's reputation (sharpness,
/// coarseness, stability) and are not measurements. Sizes are in screen pixels and are chosen to be
/// visible, not to scale.
/// </summary>
public static class CrtPresets
{
    /// <summary>The default values of a new <see cref="CrtSettings"/>.</summary>
    public static CrtPreset Default { get; } = new(
        "Default",
        "The default settings: a colour tube with a slot mask and no visible scanlines.",
        new CrtSettings());

    public static CrtPreset SonyPvm20M2U { get; } = new(
        "Sony PVM-20M2U",
        "A professional video monitor from the 1990s: Trinitron aperture grille, a tight beam and 600 lines of resolution.",
        new CrtSettings
        {
            Mask = CrtMask.ApertureGrille,
            MaskPitch = 3,
            MaskStrength = 0.6,
            SpotSize = 0.22,
            Bloom = 0.5,
            Smear = 0.6,
            Convergence = 0.2,
            EdgeConvergence = 0.3,
            Halation = 0.2,
            Noise = 0.0035,
            Jitter = 0.05,
        });

    public static CrtPreset JvcAv27D201 { get; } = new(
        "JVC AV-27D201",
        "A 27-inch living-room television from the early 2000s: a coarse slot mask, strong bloom and a soft signal.",
        new CrtSettings
        {
            Mask = CrtMask.SlotMask,
            MaskPitch = 4,
            MaskStrength = 0.75,
            LineHeight = 3.5,
            SpotSize = 0.3,
            Bloom = 1.1,
            Smear = 2.5,
            Convergence = 0.7,
            EdgeConvergence = 1,
            Halation = 0.45,
            HalationSpread = 2.5,
            Noise = 0.02,
            Jitter = 0.25,
        });

    public static CrtPreset Commodore1084S { get; } = new(
        "Commodore 1084S",
        "A home-computer monitor from the Amiga era: a slot mask with a 0.42 mm pitch, sharper than a television but no finer.",
        new CrtSettings
        {
            Mask = CrtMask.SlotMask,
            MaskPitch = 3.5,
            MaskStrength = 0.7,
            SpotSize = 0.27,
            Bloom = 0.8,
            Smear = 1.2,
            Convergence = 0.5,
            EdgeConvergence = 0.6,
            Noise = 0.007,
            Jitter = 0.12,
        });

    public static CrtPreset NecMultiSync3D { get; } = new(
        "NEC MultiSync 3D",
        "A 14-inch PC monitor from 1990: a shadow mask with a 0.28 mm dot pitch and closely spaced scanlines.",
        new CrtSettings
        {
            Mask = CrtMask.ShadowMask,
            MaskPitch = 6,
            MaskStrength = 0.5,
            LineHeight = 2,
            SpotSize = 0.3,
            Bloom = 0.5,
            Smear = 0.5,
            Convergence = 0.25,
            EdgeConvergence = 0.4,
            Halation = 0.2,
            Noise = 0.0035,
            Jitter = 0.05,
        });

    public static CrtPreset SonyGdmFw900 { get; } = new(
        "Sony GDM-FW900",
        "A 24-inch widescreen Trinitron from 2000, regarded as one of the best CRTs made: a very fine aperture grille and very few artefacts.",
        new CrtSettings
        {
            Mask = CrtMask.ApertureGrille,
            MaskPitch = 3,
            MaskStrength = 0.45,
            LineHeight = 2,
            SpotSize = 0.3,
            Bloom = 0.4,
            Smear = 0.3,
            Convergence = 0.15,
            EdgeConvergence = 0.25,
            Halation = 0.15,
            HalationSpread = 1.5,
            Noise = 0.002,
            Jitter = 0.03,
        });

    public static CrtPreset Ibm5151 { get; } = new(
        "IBM 5151",
        "The IBM PC's green text display from 1981. Its P39 phosphor has a long decay that hides flicker, so moving content leaves trails.",
        new CrtSettings
        {
            Monochrome = true,
            Phosphor = CrtSettings.GreenPhosphor,
            SpotSize = 0.3,
            Bloom = 0.7,
            Smear = 1,
            Persistence = 8,
            Halation = 0.35,
            Noise = 0.005,
            Jitter = 0.08,
        });

    public static CrtPreset AmdekVideo310A { get; } = new(
        "Amdek Video-310A",
        "A 12-inch amber monitor from 1983, common on Apple II and PC systems: P134 phosphor with a short trail.",
        new CrtSettings
        {
            Monochrome = true,
            Phosphor = CrtSettings.AmberPhosphor,
            SpotSize = 0.3,
            Bloom = 0.8,
            Smear = 1.5,
            Persistence = 1.5,
            Halation = 0.35,
            Noise = 0.01,
            Jitter = 0.12,
        });

    public static CrtPreset MacintoshPlus { get; } = new(
        "Macintosh Plus",
        "The 9-inch black-and-white screen built into the compact Macs: a sharp beam and a fast, slightly blue-white phosphor.",
        new CrtSettings
        {
            Monochrome = true,
            Phosphor = CrtSettings.WhitePhosphor,
            LineHeight = 2.5,
            SpotSize = 0.28,
            Bloom = 0.5,
            Smear = 0.4,
            Halation = 0.2,
            Noise = 0.0035,
            Jitter = 0.04,
        });

    /// <summary>
    /// Finds a preset by name, or returns null if there is none. Only letters and digits are
    /// compared, ignoring case, so "IBM 5151", "ibm5151" and "Ibm5151" all match the same preset.
    /// </summary>
    public static CrtPreset? Find(string? name)
    {
        var wanted = Plain(name);
        return wanted.Length == 0 ? null : All.FirstOrDefault(preset => Plain(preset.Name) == wanted);
    }

    private static string Plain(string? name) => new((name ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>All presets, with the default first.</summary>
    public static IReadOnlyList<CrtPreset> All { get; } =
    [
        Default, SonyPvm20M2U, JvcAv27D201, Commodore1084S, NecMultiSync3D, SonyGdmFw900, Ibm5151, AmdekVideo310A, MacintoshPlus,
    ];
}
