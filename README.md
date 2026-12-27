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

## Settings

`CrtSettings` is a record of plain values, so it can be saved as JSON, compared and copied with
`with`. There's a setting for each part of the tube: the scan lines and the beam's spot, the mask,
convergence, how long the phosphors glow, halation, noise, and how the picture weaves and jolts.

`CrtPresets` has settings after particular CRTs, among them a Sony PVM, an IBM 5151 and a
Macintosh Plus:

```csharp
Crt.Use(CrtPresets.Ibm5151.Settings);
```

- [Settings](https://github.com/fuzzcan/AvaloniaCrt/blob/main/docs/settings.md): every setting and its default, the presets, saving and loading,
  monochrome tubes, weave and jolts.
- [How it works](https://github.com/fuzzcan/AvaloniaCrt/blob/main/docs/how-it-works.md): what the effect follows of a tube, stage by stage.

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
dotnet run --project samples/AvaloniaCrt.Demo
```

The demo is the settings panel in a window that's on the CRT itself, with a choice of light, dark
or system theme.

## Licence

MIT. See [LICENSE](https://github.com/fuzzcan/AvaloniaCrt/blob/main/LICENSE).
