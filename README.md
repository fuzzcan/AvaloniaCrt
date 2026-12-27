# AvaloniaCrt

Makes a picture look as if filmed off a CRT showing it, by following what the tube does: beams
sweeping scan lines, a mask over the phosphors, colour fringing, glow, phosphor trails, and a
picture that weaves when the tube is jolted.

It works on a whole Avalonia window, menus and tooltips included, and on anything else drawn with
SkiaSharp.

## Packages

| Package | For | Depends on |
|---|---|---|
| `AvaloniaCrt.Skia` | The shaders, the painter and the settings. No Avalonia. | SkiaSharp 3 |
| `AvaloniaCrt` | `CrtBoundary`, which applies the effect to an Avalonia window or part of one, and `CrtSettingsPanel` | Avalonia 12, `AvaloniaCrt.Skia` |
| `AvaloniaCrt.Avalonia11` | The same control, for apps on Avalonia 11 | Avalonia 11.3, `AvaloniaCrt.Skia` |

Everything is in the `AvaloniaCrt` namespace. Reference `AvaloniaCrt` or `AvaloniaCrt.Avalonia11`,
whichever matches the app's Avalonia, never both.

## On an Avalonia window

`CrtBoundary` shows whatever is inside it on a CRT. Put one round a window's content:

```xml
<Window xmlns="https://github.com/avaloniaui" ...>
  <CrtBoundary CoversPopups="True">
    <!-- the window's content -->
  </CrtBoundary>
</Window>
```

It's found among Avalonia's own controls, so it needs no `xmlns` and no prefix.

`CoversPopups` puts the effect over the dropdowns, menus and tooltips that open over the boundary
too, which are otherwise drawn above it. They're reached only if they're drawn inside the window.
On the desktop Avalonia gives each a window of its own unless told otherwise:

```csharp
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .With(new Win32PlatformOptions { OverlayPopups = true })
    .With(new X11PlatformOptions { OverlayPopups = true })
    .With(new AvaloniaNativePlatformOptions { OverlayPopups = true });
```

Every boundary shares one set of settings, set from code:

```csharp
using AvaloniaCrt;

Crt.Use(new CrtSettings
{
    Mask = CrtMask.ApertureGrille,
    Band = 0,
});
```

`Use` takes effect on the next frame, so it can be called on every change of a slider.

The effect treats a light picture differently from a dark one: dark areas spread like ink instead
of bright ones glowing, and the corners darken less. Each boundary follows its theme variant, so an
app using Avalonia's light and dark themes, or the system's, needs nothing more. An app with its
own idea of light and dark can say so:

```csharp
Crt.OnLight = true;   // or false; null goes back to following the theme
```

## On part of a window

A boundary can go round any part of a layout instead, with settings of its own:

```xml
<CrtBoundary Monochrome="True" Persistence="3">
  <TextBlock Text="READY." />
</CrtBoundary>
```

- Any setting can be given on the boundary by name, and replaces that one alone. The rest follow
  the settings given to `Crt.Use`, and change with them. The one that's named differently is
  `IsOn`, for `Enabled`.
- `Preset` starts it from one of the presets by name instead:
  `<CrtBoundary Preset="IBM 5151" Persistence="3">`. Only the name's letters and digits count.
- From code, `boundary.Settings` takes a whole settings object to start from, such as one loaded
  from JSON. Give it new settings to change them, as changing the ones it has in place isn't noticed.
- `boundary.Jolt()` jolts that one alone; `Crt.Jolt()` jolts them all.
- The effect is drawn straight after what's inside the boundary, so anything later in the layout
  that overlaps it is drawn over the effect, not through it.
- A boundary inside another is shown on its own tube only: the outer one leaves that part of its
  picture alone, so nothing goes through two tubes. A boundary in a dropdown or other popup is the
  exception, and gets the effect of one that covers popups as well.
- The scan lines, the mask and the dark corners are laid out over the boundary's own rectangle,
  and it's taken to be upright: a rotated or half-transparent parent isn't allowed for.

## A settings panel

`CrtSettingsPanel` has a control for every setting, each with a line on what it does, along with
the presets and buttons to save the settings to a JSON file and load them back. Use it to find a
look while building an app, or leave it in as the app's own settings page:

```xml
<ScrollViewer>
  <CrtSettingsPanel />
</ScrollViewer>
```

- It changes the settings every boundary shares. To change one boundary's instead, name it and
  point the panel at it: `<CrtSettingsPanel Target="{Binding #Screen}" />`. A setting that boundary
  is given by name in markup stays as given whatever the panel says.
- It's made of Avalonia's own sliders, dropdowns and switches, so it looks like the rest of the
  app, and its text is in English.
- A control sits beside its setting's name where the panel is wide, and beneath it where it's narrow.
- It doesn't scroll, so it goes in a `ScrollViewer` where it's taller than its place.

## How it works

The picture is worked out the way a tube makes it, stage by stage:

1. Each scan line carries the picture as a signal, which can't change at once, so edges trail off
   to the right.
2. The signal drives three guns, whose beam current rises as about the 2.4th power of the voltage.
3. Each beam sweeps the line as a spot that is brightest in the middle and wider the stronger its
   current. Bright lines merge into their neighbours and dim ones stand apart.
4. The three beams don't land in quite the same place, while the phosphors, being part of the
   glass, stay put. The mask lets each beam onto its own colour's phosphors only.
5. The phosphors glow for a moment after the beam has passed, the red longest. A camera whose
   shutter is open for less than a whole sweep of the screen catches a dark band where the beam is,
   which rolls slowly down the picture.
6. Phosphors that are still glowing when the beam comes back show what earlier sweeps drew as
   well, so anything that moves leaves a fading trail, and anything that appears takes a moment to
   reach full brightness. A colour tube's phosphors are too quick for it; the slow ones of old
   green and amber monitors are not. A sweep is taken to be a sixtieth of a second.

It stops short of a tube's curved glass, which would move what's drawn away from where the mouse
clicks, and of interlacing.

## Settings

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

### Presets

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

### Saving and loading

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

## Without Avalonia

`CrtPainter.Paint` draws a picture through the effect onto any `SKCanvas`:

```csharp
using AvaloniaCrt;
using SkiaSharp;

if (CrtPainter.IsAvailable)
{
    var whole = SKRect.Create(picture.Width, picture.Height);
    CrtPainter.Paint(
        canvas,
        graphics: null,              // the canvas's GRContext, if it has one
        picture,                     // an SKImage of what the screen shows
        at: new SKPointI(0, 0),
        area: whole,                 // the part to paint
        screen: whole,               // the whole screen the picture is part of
        beyond: SKShaderTileMode.Clamp,
        look: new CrtSettings(),
        time: seconds);              // for a CRT's movement
}
```

- The canvas's matrix must be the identity: every coordinate is in device pixels.
- `IsAvailable` is false if the shaders failed to compile, and `Paint` then does nothing.
- `CrtPainter.Reach(look)` says how far the effect spreads a picture past its own edges, for
  sizing a surface around something smaller than the screen.
- Pass a `CrtScratch` when painting often, so the glow's surface is kept between frames;
  trails need one. One per screen and GPU context, used from one thread.

## Building

```
dotnet build AvaloniaCrt.sln
dotnet pack AvaloniaCrt.sln -c Release
```

Packages land in `artifacts/packages`.

To try the effect, run the demo: the settings panel in a window that's on the CRT itself, with a
choice of light, dark or system theme.

```
dotnet run --project samples/AvaloniaCrt.Demo
```

`src/AvaloniaCrt.Avalonia11` has no sources of its own: it compiles the files in `src/AvaloniaCrt`
against Avalonia 11. Code that has to differ between the two can test `#if AVALONIA12`.

## Versions and publishing

The version comes from git tags, through MinVer.

| On | Version | Example |
|---|---|---|
| A commit tagged `v1.2.0` | That version | `1.2.0` |
| Commits after it | Previews of the next patch, numbered by commits since the tag | `1.2.1-preview.0.3` |
| Before any tag | Previews of `0.0.0` | `0.0.0-preview.0.5` |

`.github/workflows/publish.yml` builds and packs every push and pull request. It publishes to
nuget.org on pushes to `main` (previews) and on `v*` tags (releases), once the repository has a
`NUGET_API_KEY` secret. Without the secret the publish step is skipped.

A published version can't be changed afterwards.

## Licence

MIT. See [LICENSE](LICENSE).
