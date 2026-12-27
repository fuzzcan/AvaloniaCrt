# Settings

`CrtSettings` is a record of plain values, so it can be serialised to JSON, compared by value and
copied with `with`. A settings screen can bind to its properties and pass the result to `Crt.Use`.

| Property | Default | Description |
|---|---|---|
| `Enabled` | `true` | Turns the effect on or off without discarding the other settings |
| `LineHeight` | 1 | Scanline height in screen pixels. At 1 no scanlines are drawn; they are fully visible from about 2.5, and the beam profile shows from about 3 |
| `SpotSize` | 0.25 | Beam spot width at low brightness, in scanlines. Small values leave black gaps between scanlines |
| `Bloom` | 0.8 | How much the spot widens at full brightness. 1 doubles its width |
| `Smear` | 1.5 | Distance the signal takes to respond to a change along a scanline, in screen pixels. Higher values blur edges to the right |
| `Mask` | `SlotMask` | Phosphor mask type: `ApertureGrille` (continuous vertical stripes), `SlotMask` (stripes broken into staggered slots) or `ShadowMask` (dot triads) |
| `Monochrome` | `false` | Single-gun, single-phosphor tube, as in a green or amber monitor. Disables the mask and convergence |
| `Phosphor` | `#33FF66` | Phosphor colour of a monochrome tube, as `#RRGGBB` |
| `MaskPitch` | 3 | Width of one set of red, green and blue phosphors, in screen pixels |
| `MaskStrength` | 0.7 | Mask intensity. At 1, each colour is visible only on its own phosphors |
| `Convergence` | 0.5 | Offset of the red and blue beams from the green beam, in screen pixels |
| `EdgeConvergence` | 0.5 | Additional offset towards the edges of the screen |
| `Persistence` | 0.03 | Phosphor decay time, in sweeps (1 sweep is 1/60 s). From about 0.1, moving content leaves visible trails |
| `Band` | 0.03 | Height of the dark rolling band a camera captures at the beam's position, as a fraction of the screen height. 0 disables it |
| `Halation` | 0.3 | Amount of light scattered inside the glass around bright areas |
| `HalationSpread` | 2 | Radius of that scattering, in scanlines |
| `Noise` | 0.01 | Signal noise amplitude as a fraction of full white, from 0 to 1 (static). Less visible in dark areas |
| `Jitter` | 0.15 | Maximum horizontal offset of a scanline's start, in screen pixels |
| `Weave` | 0 | Amplitude of the constant horizontal weave, in screen pixels |
| `WeaveBends` | 2 | Number of bends in the weave over the height of the screen |
| `WeaveDrift` | 0.5 | Speed at which the bends travel down the screen, in screen heights per second. Negative values travel up |
| `JoltSize` | 30 | Initial weave amplitude of a jolt, in screen pixels |
| `JoltLength` | 1.5 | Time a jolt takes to decay, in seconds |
| `JoltEvery` | 0 | Interval between automatic jolts, in seconds. 0 means jolts happen only when triggered |
| `FrameRate` | 30 | Redraws per second while the content is not changing. Higher values animate more smoothly and use more GPU time. Applies to `CrtBoundary` only |

Recommended slider ranges are constants on `CrtSettings`, such as `MinLineHeight` and
`MaxLineHeight`. It also has three phosphor colours: `GreenPhosphor`, `AmberPhosphor` and
`WhitePhosphor`.

## Presets

`CrtPresets` provides settings modelled on specific CRTs. Each preset has a name and a short
description of the device. `CrtPresets.All` lists them, for example to fill a dropdown:

```csharp
Crt.Use(CrtPresets.Ibm5151.Settings);
```

| Preset | Device | Tube |
|---|---|---|
| `Default` | The default settings: a colour tube with no visible scanlines | Slot mask |
| `SonyPvm20M2U` | Professional video monitor, 1990s | Aperture grille (Trinitron), 600 lines |
| `JvcAv27D201` | 27-inch living-room television, early 2000s | Coarse slot mask |
| `Commodore1084S` | Home-computer monitor from the Amiga era | Slot mask, 0.42 mm pitch |
| `NecMultiSync3D` | 14-inch PC monitor, 1990 | Shadow mask, 0.28 mm dot pitch |
| `SonyGdmFw900` | 24-inch widescreen PC monitor, 2000 | Aperture grille, 0.23 to 0.27 mm pitch |
| `Ibm5151` | The IBM PC's green text display, 1981 | Monochrome, long-persistence P39 phosphor |
| `AmdekVideo310A` | 12-inch amber monitor, 1983 | Monochrome, P134 phosphor |
| `MacintoshPlus` | The built-in 9-inch screen of the compact Macs | Monochrome, white phosphor |

Each preset's mask type, phosphor colour and monochrome flag match the real device. The other
values are tuned to the device's reputation (sharpness, coarseness, stability) and are not
measurements. Sizes are in screen pixels and are chosen to be visible, not to scale. `Settings`
returns a new copy each time, so it can be modified freely.

## Saving and loading

```csharp
File.WriteAllText(path, Crt.Settings.ToJson());

if (CrtSettings.FromJson(File.ReadAllText(path)) is { } look)
{
    Crt.Use(look);
}
```

`ToJson` writes every setting. `FromJson` returns null if the text is not settings JSON. Settings
missing from the JSON keep their defaults and unknown properties are ignored, so files from older
and newer versions still load. Neither method uses reflection, so both work in trimmed and
ahead-of-time compiled apps.

## Masks and monochrome mode

A shadow mask needs two screen pixels per dot, so it is rendered with a `MaskPitch` of at least 6
regardless of the setting.

Monochrome mode ignores `Mask`, `MaskPitch`, `MaskStrength`, `Convergence` and `EdgeConvergence`.
It uses a single decay time for the phosphor, so trails do not change colour as they fade. Old
green and amber monitors had long persistence:

```csharp
Crt.Use(new CrtSettings
{
    Monochrome = true,
    Phosphor = CrtSettings.AmberPhosphor,
    Persistence = 3,
});
```

## Weave and jolts

Weave simulates a mains-frequency magnetic field interfering with the tube. Each scanline is drawn
at a different phase of the field, so the edges of the picture bend into a wave. `Weave` sets a
constant weave, as caused by a nearby transformer. A jolt is a strong weave that decays, as when a
tube degausses at power-on or its power supply is disturbed:

```csharp
Crt.Jolt();
```

While the picture is weaving, the rendered content is offset from where pointer input lands.

With `CrtPainter`, the seconds since the jolt are passed to `Paint` as `sinceJolt`.

## Trails

Phosphor trails need state from previous frames. `CrtBoundary` manages this itself. With
`CrtPainter`, the same `CrtScratch` has to be passed to every `Paint` call and the full screen
painted each frame (`area` covering `screen`), because the trail history only advances on a
full-screen paint.

## Other `Crt` members

- `Crt.Settings`: the current global settings.
- `Crt.SettingsChanged`: raised when `Crt.Use` changes them.
- `Crt.Jolt()`: triggers a jolt on every boundary.
- `Crt.Seconds`: the clock that drives the effect's animation. Other drawing can use it to stay
  synchronised with the effect.
