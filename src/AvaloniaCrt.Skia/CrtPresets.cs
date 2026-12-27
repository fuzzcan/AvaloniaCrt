namespace AvaloniaCrt;

/// <summary>Settings to start from, with a name to show for them.</summary>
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

    /// <summary>What the device was, and what of it the settings are after.</summary>
    public string Description { get; }

    /// <summary>A copy each time, so changing one doesn't change the preset.</summary>
    public CrtSettings Settings => _settings with { };

    public override string ToString() => Name;
}

/// <summary>
/// Settings after particular CRTs. The kind of mask, the phosphor and whether it's monochrome are
/// each device's own. The rest is set by its reputation (how sharp, how coarse, how steady), not
/// measured from one, and sizes are in screen pixels, large enough to see rather than to scale.
/// </summary>
public static class CrtPresets
{
    /// <summary>The settings a new <see cref="CrtSettings"/> has.</summary>
    public static CrtPreset Default { get; } = new(
        "Default",
        "A colour television with a slot mask, in fair order.",
        new CrtSettings());

    public static CrtPreset SonyPvm20M2U { get; } = new(
        "Sony PVM-20M2U",
        "A professional video monitor of the 1990s: a Trinitron's aperture grille, a tight beam and 600 lines of detail.",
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
        "A 27-inch living-room television of the early 2000s: a coarse slot mask, a beam that blooms and a soft signal.",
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
        "The home-computer monitor of the Amiga years: a slot mask at a 0.42 mm pitch, sharper than a television but no finer.",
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
        "A 14-inch PC monitor of 1990: dots in threes at a 0.28 mm pitch, and scan lines close together.",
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
        "The 24-inch widescreen Trinitron of 2000, among the finest tubes made: a very fine aperture grille and next to no faults.",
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
        "The IBM PC's green text display of 1981. Its P39 phosphor glows long enough to hide flicker, so everything that moves leaves a trail.",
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
        "A 12-inch amber monitor of 1983, as sat on many an Apple II and PC: P134 phosphor, with a short trail.",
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
        "The 9-inch black-and-white screen built into the compact Macs: a crisp beam on a quick, slightly blue white phosphor.",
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
    /// The preset of a name, or null if there's none. Only the letters and digits count, in either
    /// case, so "IBM 5151", "ibm5151" and "Ibm5151" all find the same one.
    /// </summary>
    public static CrtPreset? Find(string? name)
    {
        var wanted = Plain(name);
        return wanted.Length == 0 ? null : All.FirstOrDefault(preset => Plain(preset.Name) == wanted);
    }

    private static string Plain(string? name) => new((name ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>All of them, the default first.</summary>
    public static IReadOnlyList<CrtPreset> All { get; } =
    [
        Default, SonyPvm20M2U, JvcAv27D201, Commodore1084S, NecMultiSync3D, SonyGdmFw900, Ibm5151, AmdekVideo310A, MacintoshPlus,
    ];
}
