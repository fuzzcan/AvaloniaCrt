# AvaloniaCRT

Makes a picture look like a photograph of a screen showing it: an LCD's subpixel grid or a CRT's scan
lines and phosphor stripes, colour fringing from the lens, glow off anything bright, grain, and a
CRT's sway, flicker and rolling band.

It works on a whole Avalonia window, menus and tooltips included, and on anything else drawn with
SkiaSharp.

## Packages

| Package | For | Depends on |
|---|---|---|
| `AvaloniaCRT.Skia` | The shaders, the painter and the settings. No Avalonia. | SkiaSharp 3 |
| `AvaloniaCRT` | `ScreenEffectLayer`, which applies the effect to an Avalonia window | Avalonia 12, `AvaloniaCRT.Skia` |
| `AvaloniaCRT.Avalonia11` | The same layer, for apps on Avalonia 11 | Avalonia 11.3, `AvaloniaCRT.Skia` |

Everything is in the `AvaloniaCRT` namespace. Reference `AvaloniaCRT` or `AvaloniaCRT.Avalonia11`,
whichever matches the app's Avalonia, never both.

## On an Avalonia window

```csharp
using AvaloniaCRT;

public MainWindow()
{
    InitializeComponent();

    // Covers everything inside the border named WindowBorder, popups too
    ScreenEffectLayer.CoverWindow(this, WindowBorder);
}
```

`CoverWindow` takes the `Border` whose inside the effect should fill. Its own border line, and any
transparent margin outside it, are left alone.

The look is shared by every covered window:

```csharp
ScreenEffectLayer.Use(new ScreenEffectSettings
{
    Kind = ScreenEffectKind.Crt,
    PixelSize = 2,
    GlowStrength = 0.3,
});
```

`Use` takes effect on the next frame, so it can be called on every change of a slider.

The effect treats a light window differently from a dark one: dark areas spread like ink instead
of bright ones glowing, and the corners darken less. Each layer follows its window's theme variant,
so an app using Avalonia's light and dark themes, or the system's, needs nothing more. An app with
its own idea of light and dark can say so:

```csharp
ScreenEffectLayer.OnLight = true;   // or false; null goes back to following the theme
```

## Settings

`ScreenEffectSettings` is a record of plain values, so it can be saved as JSON, compared and copied
with `with`. A settings screen binds to its properties and passes the result to `Use`.

| Property | Default | What it does |
|---|---|---|
| `Enabled` | `true` | Turns the effect off without losing the rest |
| `Kind` | `Crt` | `Lcd` for a subpixel grid, `Crt` for scan lines and stripes, which keep moving |
| `PixelSize` | 2 | Screen pixels per panel pixel; 1 is native |
| `GridStrength` | 0.5 | How distinct the subpixels or stripes are: 0 none, 1 with black between |
| `Blockiness` | 1 | How much each panel pixel is one flat colour: 0 the sharp picture |
| `Fringe` | 1.05 | Red and blue offset from green everywhere, in screen pixels |
| `EdgeFringe` | 0 | Extra offset towards the edges |
| `GlowStrength` | 0.3 | Light added around bright areas |
| `GlowSpread` | 3.2 | The glow's reach, in panel pixels |
| `Unevenness` | 0.075 | Random brightness difference between subpixels |
| `Grain` | 0.0037 | Noise over everything |
| `Sway` | 2.5 | CRT only: sideways jitter of scan lines; 1 is a CRT in good order |
| `SwayHeight` | 1 | CRT only: scan lines that sway together as a band |
| `SwayCoverage` | 0.2 | CRT only: share of the picture swaying at any moment |
| `Flicker` | 0 | CRT only: brightness change from moment to moment |
| `Roll` | 0.32 | CRT only: darkness of the band rolling down the picture |

The limits a slider should use are constants on the record: `MinPixelSize`, `MaxPixelSize`,
`MaxFringe`, `MaxGlowStrength`, `MinGlowSpread`, `MaxGlowSpread`, `MaxUnevenness`, `MaxGrain`,
`MinSwayHeight`, `MaxSwayHeight` and `MaxUnsteadiness` (for `Sway`, `Flicker` and `Roll`).

Other things the layer offers:

- `ScreenEffectLayer.Look`: the settings in use.
- `ScreenEffectLayer.LookChanged`: raised when `Use` changes them.
- `ScreenEffectLayer.Seconds`: the clock the CRT's movement runs on, for drawing of your own that
  should move in step with it.

## Without Avalonia

`ScreenEffectPainter.Paint` draws a picture through the effect onto any `SKCanvas`:

```csharp
using AvaloniaCRT;
using SkiaSharp;

if (ScreenEffectPainter.IsAvailable)
{
    var whole = SKRect.Create(picture.Width, picture.Height);
    ScreenEffectPainter.Paint(
        canvas,
        graphics: null,              // the canvas's GRContext, if it has one
        picture,                     // an SKImage of what the screen shows
        at: new SKPointI(0, 0),
        area: whole,                 // the part to paint
        screen: whole,               // the whole screen the picture is part of
        beyond: SKShaderTileMode.Clamp,
        look: new ScreenEffectSettings(),
        time: seconds);              // for a CRT's movement
}
```

- The canvas's matrix must be the identity: every coordinate is in device pixels.
- `IsAvailable` is false if the shaders failed to compile, and `Paint` then does nothing.
- `ScreenEffectPainter.Reach(look)` says how far the effect spreads a picture past its own edges, for
  sizing a surface around something smaller than the screen.
- Pass a `ScreenEffectScratch` when painting often, so the glow's surface is kept between frames.
  One per GPU context, used from one thread.

## Building

```
dotnet build AvaloniaCRT.sln
dotnet pack AvaloniaCRT.sln -c Release
```

Packages land in `artifacts/packages`.

To try the effect, run the demo: a settings page with a slider for each setting and a choice of
light, dark or system theme.

```
dotnet run --project samples/AvaloniaCRT.Demo
```

`src/AvaloniaCRT.Avalonia11` has no sources of its own: it compiles the files in `src/AvaloniaCRT`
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

Before the first publish, add to `Directory.Build.props`: `Authors`, a licence
(`PackageLicenseExpression`) and `RepositoryUrl`. A published version can't be changed afterwards.
