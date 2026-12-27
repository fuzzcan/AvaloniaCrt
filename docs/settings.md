# Settings

`CrtSettings` is a record of plain values, so it can be saved as JSON, compared and copied
with `with`. A settings screen binds to its properties and passes the result to `Use`.

| Property | Default | What it does |
|---|---|---|
| `Enabled` | `true` | Turns the effect off without losing the rest |
| `LineHeight` | 3 | Screen pixels from one scan line to the next; below about 3 a beam's shape can't show |
| `SpotSize` | 0.25 | How wide a faint beam's spot is, in scan lines: small leaves black between the lines |
| `Bloom` | 0.8 | How much wider the spot is at full current: 1 is twice as wide |
| `Smear` | 1.5 | How far along a line the signal takes to change, in screen pixels |
| `Mask` | `SlotMask` | `ApertureGrille` for unbroken stripes, `SlotMask` for stripes broken into bricks, `ShadowMask` for dots in threes |
| `Monochrome` | `false` | A tube with one gun and one phosphor, as in a green or amber monitor: no mask and nothing to converge |
| `Phosphor` | `#33FF66` | The colour a monochrome tube glows, as `#RRGGBB` |
| `MaskPitch` | 3 | Screen pixels across one set of red, green and blue phosphors |
| `MaskStrength` | 0.7 | How much of the mask shows: 1 is each colour only on its own phosphors |
| `Convergence` | 0.5 | How far from the green beam the red and blue land, in screen pixels |
| `EdgeConvergence` | 0.5 | How much further apart they land towards the edges |
| `Persistence` | 0.03 | How long the phosphors glow after the beam passes, in sweeps; from about 0.1, moving things leave trails |
| `Band` | 0.03 | How much of the screen's height the dark band covers that a camera catches where the beam is; 0 is none |
| `Halation` | 0.3 | Light scattered inside the glass around bright areas |
| `HalationSpread` | 2 | How far that light spreads, in scan lines |
| `Noise` | 0.01 | Noise on the signal as a fraction of full white, from 0 to 1 (static). It shows least in dark areas |
| `Jitter` | 0.15 | How far a scan line can start early or late, in screen pixels |
| `Weave` | 0 | How far the picture weaves from side to side all the time, in screen pixels |
| `WeaveBends` | 2 | How many bends the weave has down the screen |
| `WeaveDrift` | 0.5 | How fast the bends travel down the picture, in screens a second; negative travels up |
| `JoltSize` | 30 | How far a jolt makes the picture weave at its start, in screen pixels |
| `JoltLength` | 1.5 | How long a jolt's weave takes to die away, in seconds |
| `JoltEvery` | 0 | Seconds from one jolt to the next of its own accord; 0 is only when asked |

## Presets

`CrtPresets` has settings after particular CRTs, each with a name and a line about the
device, and `CrtPresets.All` lists them for a dropdown:

```csharp
Crt.Use(CrtPresets.Ibm5151.Settings);
```

| Preset | The device | Its tube |
|---|---|---|
| `Default` | A colour television in fair order | Slot mask |
| `SonyPvm20M2U` | Professional video monitor, 1990s | Aperture grille (Trinitron), 600 lines |
| `JvcAv27D201` | 27-inch living-room television, early 2000s | Coarse slot mask |
| `Commodore1084S` | Home-computer monitor of the Amiga years | Slot mask, 0.42 mm pitch |
| `NecMultiSync3D` | 14-inch PC monitor, 1990 | Shadow mask, 0.28 mm dot pitch |
| `SonyGdmFw900` | 24-inch widescreen PC monitor, 2000 | Aperture grille, 0.23 to 0.27 mm pitch |
| `Ibm5151` | The IBM PC's green text display, 1981 | Monochrome, long-glowing P39 phosphor |
| `AmdekVideo310A` | 12-inch amber monitor, 1983 | Monochrome, P134 phosphor |
| `MacintoshPlus` | The compact Macs' built-in 9-inch screen | Monochrome, white phosphor |

The kind of mask, the phosphor and whether it's monochrome are each device's own. The rest is set by
its reputation (how sharp, how coarse, how steady), not measured from one, and sizes are in screen
pixels, large enough to see rather than to scale. `Settings` gives a copy each time, so it can be
changed freely.

## Saving and loading

```csharp
File.WriteAllText(path, Crt.Settings.ToJson());

if (CrtSettings.FromJson(File.ReadAllText(path)) is { } look)
{
    Crt.Use(look);
}
```

`ToJson` writes every setting. `FromJson` gives null for text that isn't settings; a setting the
JSON leaves out keeps its default and anything it doesn't know is passed over, so a file from an
older or newer version still loads. Neither uses reflection, so they work in a trimmed or
ahead-of-time compiled app.

The limits a slider should use are constants on the record, such as `MinLineHeight` and
`MaxLineHeight`, as are three phosphors to start from: `GreenPhosphor`, `AmberPhosphor` and
`WhitePhosphor`.

A shadow mask's dots need two screen pixels each, so it's drawn at a `MaskPitch` of at least 6
whatever the setting. A monochrome tube ignores `Mask`, `MaskPitch`, `MaskStrength` and the two
convergence settings, and its phosphor glows for the one length of time, so its trails don't
change colour as they fade. Its long `Persistence` is what the old green and amber monitors had:

```csharp
Crt.Use(new CrtSettings
{
    Monochrome = true,
    Phosphor = CrtSettings.AmberPhosphor,
    Persistence = 3,
});
```

The weave is what a magnetic field swinging at the mains' frequency does to a tube: each scan line
is drawn at a different moment of the swing, so the picture's edges bend into a wave. `Weave` is one
that's always there, as from a transformer nearby. A jolt is one that starts strong and dies away,
as when a tube is degaussed at switching on or its supply is disturbed:

```csharp
Crt.Jolt();
```

While the picture weaves, what's drawn is not where the mouse clicks. With `CrtPainter`,
pass `Paint` the seconds since the jolt as `sinceJolt`.

Trails need somewhere to keep the light of earlier sweeps. `CrtBoundary` sees to it; with
`CrtPainter`, pass `Paint` the same `CrtScratch` each time, and paint the whole
screen (`area` covering `screen`) on each frame, as the history only moves on when that happens.

Other things `Crt` offers:

- `Crt.Settings`: the settings in use.
- `Crt.SettingsChanged`: raised when `Use` changes them.
- `Crt.Jolt()`: jolts every boundary's picture (see above).
- `Crt.Seconds`: the clock the CRT's movement runs on, for drawing of your own that should move in
  step with it.
