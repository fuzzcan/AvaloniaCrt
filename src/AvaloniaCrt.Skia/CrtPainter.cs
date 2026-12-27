using SkiaSharp;

namespace AvaloniaCrt;

/// <summary>
/// Renders a picture as if filmed off a CRT showing it, by following what the tube does: beams
/// that widen with their current sweeping the scan lines, light only through the mask onto each
/// colour's own phosphors, and phosphors that glow for a moment after the beam passes. It needs
/// only SkiaSharp, so anything that draws with Skia can use it, not just an Avalonia window.
/// </summary>
public static class CrtPainter
{
    private static readonly SKRuntimeEffect? AtOnceEffect = TryCreate(AtOnceSksl);
    private static readonly SKRuntimeEffect? ExcitedEffect = TryCreate(ExcitedSksl);
    private static readonly SKRuntimeEffect? ShownEffect = TryCreate(ShownSksl);
    private static readonly SKRuntimeEffect? HistoryEffect = TryCreate(HistorySksl);
    private static readonly SKRuntimeEffect? BrightShaderEffect = TryCreateBrightShaderEffect();

    /// <summary>False if the shaders failed to compile.</summary>
    public static bool IsAvailable => AtOnceEffect is not null && ExcitedEffect is not null && ShownEffect is not null && HistoryEffect is not null && BrightShaderEffect is not null;

    /// <summary>How far the effect spreads a picture past its own edges, in screen pixels.</summary>
    public static int Reach(CrtSettings look) =>
        (int)Math.Ceiling(Math.Max(1, look.LineHeight) + (2.5 * Math.Max(look.Smear, 0)) + Math.Max(look.Convergence, 0) + Math.Max(look.EdgeConvergence, 0) + Math.Max(look.Weave, 0) + Math.Max(look.JoltSize, 0)) + 1;

    /// <summary>The glow's blur radius, in screen pixels.</summary>
    public static float GlowSpread(CrtSettings look) => (float)(look.HalationSpread * Math.Max(1, look.LineHeight));

    /// <summary>
    /// Paints <paramref name="picture"/> with the effect over the canvas's existing content. All
    /// coordinates are in the canvas's device pixels, so its matrix must be the identity.
    /// </summary>
    /// <param name="graphics">The canvas's GPU context, if it has one, for the glow's own drawing.</param>
    /// <param name="at">The picture's top-left corner.</param>
    /// <param name="area">The area to paint; may extend past the picture to include what the effect spreads beyond its edges.</param>
    /// <param name="screen">The whole screen the picture is part of; the scan lines, the mask and the dark corners are laid out relative to it.</param>
    /// <param name="beyond">How the picture is sampled past its edges.</param>
    /// <param name="time">In seconds, for the picture's movement.</param>
    /// <param name="onLight">
    /// Whether the picture is dark on a light background. The dark areas then spread instead, like
    /// ink in paper, since a glow off the white would thin them; and the mask and scan lines fade as
    /// a colour nears white, where the lit parts can't get brighter to make up for the dark between them.
    /// </param>
    /// <param name="scratch">
    /// Surfaces to draw on that are kept from one painting to the next, for a caller painting often.
    /// Trails need one, as that's where the light of earlier sweeps is kept; and they
    /// only move on when <paramref name="area"/> covers the whole of <paramref name="screen"/>.
    /// </param>
    /// <param name="sinceJolt">Seconds since the picture was last jolted (see <see cref="CrtSettings.JoltSize"/>); leave it out for never.</param>
    public static void Paint(SKCanvas canvas, GRContext? graphics, SKImage picture, SKPointI at, SKRect area, SKRect screen, SKShaderTileMode beyond, CrtSettings look, float time, bool onLight = false, CrtScratch? scratch = null, float sinceJolt = float.PositiveInfinity)
    {
        if (!IsAvailable)
        {
            return;
        }

        var lineHeight = (float)Math.Max(1, look.LineHeight);
        var glowStrength = (float)look.Halation;
        using var imageShader = picture.ToShader(beyond, beyond, new SKSamplingOptions(SKFilterMode.Linear), SKMatrix.CreateTranslation(at.X, at.Y));
        using var glow = glowStrength > 0 ? Glow(graphics, imageShader, area, GlowSpread(look), onLight, scratch) : null;
        // Stands in for any picture a shader isn't given, and adds nothing.
        using var nothing = SKShader.CreateColor(SKColors.Transparent);

        // By colour, how much of a sweep's light the phosphors have still to give a sweep later
        // (the red glows half as long again as the green, the blue a third less), and how much of
        // the kept history is left by now.
        var persistence = Math.Max(0.001, look.Persistence);
        // A monochrome tube has the one phosphor, which glows its own colour for the one length of time.
        var mono = look.Monochrome;
        var phosphor = mono && SKColor.TryParse(look.Phosphor, out var parsed) ? parsed : SKColors.White;
        var glowsFor = mono ? new[] { 1f, 1f, 1f } : new[] { 1.5f, 1f, 0.67f };
        var fade = glowsFor.Select(share => (float)Math.Exp(-1 / (share * persistence))).ToArray();
        var carry = new float[3];

        SKRuntimeEffectUniforms Uniforms(SKRuntimeEffect effect)
        {
            var uniforms = new SKRuntimeEffectUniforms(effect);
            uniforms["u_origin"] = new[] { screen.Left, screen.Top };
            uniforms["u_size"] = new[] { Math.Max(1f, screen.Width), Math.Max(1f, screen.Height) };
            uniforms["u_lineHeight"] = lineHeight;
            uniforms["u_spot"] = (float)Math.Max(0.05, look.SpotSize);
            uniforms["u_bloom"] = (float)Math.Max(0, look.Bloom);
            uniforms["u_smear"] = (float)Math.Max(0, look.Smear);
            uniforms["u_apart"] = (float)look.Convergence;
            uniforms["u_apartAtEdge"] = (float)look.EdgeConvergence;

            // Each stripe needs a screen pixel of its own, and each dot two.
            var dots = look.Mask == CrtMask.ShadowMask;
            var maskPitch = (float)Math.Max(dots ? 6 : 3, look.MaskPitch);
            var layout = StripeLayout(maskPitch);
            var soft = 0.5f / maskPitch;
            uniforms["u_maskPitch"] = maskPitch;
            uniforms["u_maskStrength"] = mono ? 0f : (float)look.MaskStrength;
            uniforms["u_mask"] = (float)(int)look.Mask;
            uniforms["u_mono"] = mono ? 1f : 0f;
            uniforms["u_phosphor"] = new[] { phosphor.Red / 255f, phosphor.Green / 255f, phosphor.Blue / 255f };
            uniforms["u_glowsFor"] = glowsFor;
            uniforms["u_stripes"] = layout.Middles;
            uniforms["u_stripeEdges"] = new[] { layout.Lit, layout.Dark };
            uniforms["u_soft"] = soft;
            // The gain only changes with the mask, and the picture is painted many times a second.
            var gain = _gain;
            if (gain is null || gain.MaskPitch != maskPitch || gain.Dots != dots)
            {
                _gain = gain = new GainAt(maskPitch, dots, dots ? DotGain(maskPitch) : StripeGain(layout, soft));
            }

            uniforms["u_gain"] = gain.Gain;
            uniforms["u_persistence"] = (float)persistence;
            // The shutter is open for the rest of the sweep.
            uniforms["u_shutter"] = (float)(1 - Math.Clamp(look.Band, 0, 0.9));
            uniforms["u_noise"] = (float)look.Noise;
            uniforms["u_jitter"] = (float)look.Jitter;

            // A jolt is at its strongest when it happens and has all but died away a jolt's length later.
            var since = look.JoltEvery > 0 ? Math.Min(sinceJolt, time % (float)look.JoltEvery) : sinceJolt;
            var jolt = since >= 0 && look.JoltLength > 0 ? look.JoltSize * Math.Exp(-3 * since / look.JoltLength) : 0;
            uniforms["u_weave"] = (float)(Math.Max(look.Weave, 0) + Math.Max(jolt, 0));
            uniforms["u_weaveBends"] = (float)look.WeaveBends;
            uniforms["u_weaveAt"] = (float)((time * look.WeaveDrift) % 1.0);
            uniforms["u_time"] = time;
            uniforms["u_onLight"] = onLight ? 1f : 0f;
            uniforms["u_glowStrength"] = glowStrength;
            uniforms["u_fade"] = fade;
            uniforms["u_carry"] = carry;
            return uniforms;
        }

        void Draw(SKCanvas onto, SKRuntimeEffect effect, SKRect where, SKShader excited, SKShader history)
        {
            using var uniforms = Uniforms(effect);
            using var children = new SKRuntimeEffectChildren(effect);
            children["u_image"] = imageShader;
            children["u_glow"] = glow?.Shader ?? nothing;
            children["u_excited"] = excited;
            children["u_history"] = history;
            using var shader = effect.ToShader(uniforms, children);
            using var paint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.Src, IsAntialias = false };
            onto.DrawRect(where, paint);
        }

        // Phosphors that have faded by the next sweep leave no trail, so there's nothing to keep.
        var whole = SKRectI.Floor(screen);
        if (fade[0] < 0.002f || scratch is null || !scratch.KeepTrails(graphics, whole))
        {
            Draw(canvas, AtOnceEffect!, area, nothing, nothing);
            return;
        }

        // A sweep is a sixtieth of a second. The history is as the sweep after it was kept found
        // it; this one finds it fainter by each sweep since, and not at all if it was never kept.
        var sweeps = (time - scratch.TrailsKeptAt) * 60f;
        for (var colour = 0; colour < 3; colour++)
        {
            carry[colour] = sweeps >= 0 ? (float)Math.Pow(fade[colour], Math.Max(sweeps, 1) - 1) : 0;
        }

        // The kept surfaces cover the screen, with its corner at their own.
        void DrawKept(SKSurface onto, SKRuntimeEffect effect, SKRect where, SKShader excited, SKShader history)
        {
            onto.Canvas.Save();
            onto.Canvas.Translate(-whole.Left, -whole.Top);
            Draw(onto.Canvas, effect, where, excited, history);
            onto.Canvas.Restore();
        }

        var toScreen = SKMatrix.CreateTranslation(whole.Left, whole.Top);
        DrawKept(scratch.Excited!, ExcitedEffect!, area, nothing, nothing);
        using var excitedImage = scratch.Excited!.Snapshot();
        using var excitedShader = excitedImage.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, toScreen);
        using var historyImage = scratch.History!.Snapshot();
        using var historyShader = historyImage.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, toScreen);
        Draw(canvas, ShownEffect!, area, excitedShader, historyShader);

        // The history only moves on when the whole screen has been swept, or parts of it would be
        // a sweep ahead of the rest.
        if (area.Left <= whole.Left && area.Top <= whole.Top && area.Right >= whole.Right && area.Bottom >= whole.Bottom)
        {
            DrawKept(scratch.NextHistory!, HistoryEffect!, whole, excitedShader, historyShader);
            scratch.TrailsKept(time);
        }
    }

    // The last gain worked out, and the mask it's for. Replaced whole, so painting from
    // more than one thread at worst works it out twice.
    private sealed record GainAt(float MaskPitch, bool Dots, float[] Gain);

    private static GainAt? _gain;

    /// <summary>The glow over an area, drawn on its own and kept until the screen is drawn with it.</summary>
    private sealed class GlowImage(SKSurface? ownSurface, SKImage image, SKShader shader) : IDisposable
    {
        public SKShader Shader => shader;

        public void Dispose()
        {
            shader.Dispose();
            image.Dispose();
            ownSurface?.Dispose();
        }
    }

    // The bright areas only, blurred, as light scattered inside the glass. On light it's the dark areas instead, as the same
    // glow of the picture's negative. Blurred across a pixel and a half or more of it, it loses
    // nothing drawn at a half or a quarter of the screen's resolution, which spares most of the work
    // on a large window.
    private static GlowImage? Glow(GRContext? graphics, SKShader picture, SKRect area, float spread, bool onLight, CrtScratch? scratch)
    {
        var step = spread >= 6 ? 4 : spread >= 3 ? 2 : 1;
        var origin = new SKPoint(MathF.Floor(area.Left), MathF.Floor(area.Top));
        var width = (int)Math.Ceiling((area.Right - origin.X) / step);
        var height = (int)Math.Ceiling((area.Bottom - origin.Y) / step);
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var ownSurface = scratch is null ? NewSurface(graphics, width, height) : null;
        var surface = ownSurface ?? scratch?.GlowSurface(graphics, width, height);
        if (surface is null)
        {
            return null;
        }

        var (scale, shift) = onLight ? (-1.5f, 1.08f) : (1.5f, -0.42f);
        using (var uniforms = new SKRuntimeEffectUniforms(BrightShaderEffect!))
        using (var children = new SKRuntimeEffectChildren(BrightShaderEffect!))
        {
            uniforms["u_origin"] = new[] { origin.X, origin.Y };
            uniforms["u_step"] = (float)step;
            uniforms["u_scale"] = scale;
            uniforms["u_shift"] = shift;
            children["u_image"] = picture;
            using var bright = BrightShaderEffect!.ToShader(uniforms, children);
            using var blur = spread > 0 ? SKImageFilter.CreateBlur(spread / step, spread / step) : null;
            using var paint = new SKPaint { Shader = bright, ImageFilter = blur };
            // A kept surface can be larger than this glow, and still hold the last one. Its first
            // pixel past the glow is cleared too, as filtering reads that far.
            var canvas = surface.Canvas;
            canvas.Save();
            canvas.ClipRect(SKRect.Create(width + 1, height + 1));
            canvas.Clear(SKColors.Transparent);
            canvas.ClipRect(SKRect.Create(width, height));
            canvas.DrawRect(SKRect.Create(width, height), paint);
            canvas.Restore();
        }

        // All of it: a part would be copied out, where the whole shares the surface's pixels.
        var image = surface.Snapshot();
        var toScreen = SKMatrix.CreateScale(step, step).PostConcat(SKMatrix.CreateTranslation(origin.X, origin.Y));
        var shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear), toScreen);
        return new GlowImage(ownSurface, image, shader);
    }

    internal static SKSurface? NewSurface(GRContext? graphics, int width, int height)
    {
        var info = new SKImageInfo(width, height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
        return (graphics is null ? null : SKSurface.Create(graphics, true, info)) ?? SKSurface.Create(info);
    }

    // The CRT as it works, stage by stage: the signal drives three guns, whose beams sweep the
    // scan lines as spots that widen with their current; the light of each beam shows only through
    // the mask onto its own phosphors; and each phosphor glows for a moment after the beam has
    // passed, so a camera whose shutter isn't open for a whole sweep of the screen catches a dark
    // band, and a phosphor that glows long enough still shows what earlier sweeps drew.
    //
    // It's drawn in one go while the phosphors fade within a sweep. When they glow for longer, the
    // light the beams leave is drawn on its own first, so it can be both shown and kept for the
    // sweeps to come: see the four shaders made from this.
    private const string TubeSksl = """
        // The picture, one unit per screen pixel.
        uniform shader u_image;
        uniform float2 u_origin;
        uniform float2 u_size;
        // Screen pixels from one scan line to the next.
        uniform float u_lineHeight;
        // A faint beam's spot size in scan lines, and how much wider it is at full current.
        uniform float u_spot;
        uniform float u_bloom;
        // How far along a line the signal takes to change, in screen pixels.
        uniform float u_smear;
        // How far from the green beam the red and blue land, everywhere and more at the edges, in
        // screen pixels.
        uniform float u_apart;
        uniform float u_apartAtEdge;
        // Screen pixels per triplet of red, green and blue phosphor stripes, and how much of the
        // mask shows.
        uniform float u_maskPitch;
        uniform float u_maskStrength;
        // 0 for an aperture grille, 1 for a slot mask, 2 for a shadow mask's dots.
        uniform float u_mask;
        // 1 for a tube with one gun and one phosphor, and the colour that phosphor glows.
        uniform float u_mono;
        uniform float3 u_phosphor;
        // Each stripe's centre across a triplet, and the distances from it at which it's fully
        // lit and then dark, all in triplets.
        uniform float3 u_stripes;
        uniform float2 u_stripeEdges;
        // Half a screen pixel, in triplets. Every edge is softened by this much so a triplet
        // that isn't a whole number of screen pixels wide doesn't shimmer.
        uniform float u_soft;
        // Compensates for the dark area around each stripe so average brightness is kept.
        uniform float3 u_gain;
        // How long the green phosphor glows and how long the shutter is open, in sweeps of the
        // screen, and how long each colour's glows next to the green.
        uniform float3 u_glowsFor;
        uniform float u_persistence;
        uniform float u_shutter;
        uniform float u_noise;
        // How far a scan line can start early or late, in screen pixels.
        uniform float u_jitter;
        // How far the picture weaves from side to side in screen pixels, how many bends that
        // has down the screen, and how far down the bends have travelled, in screens.
        uniform float u_weave;
        uniform float u_weaveBends;
        uniform float u_weaveAt;
        // In seconds, for everything that moves.
        uniform float u_time;
        // 1 for a picture that's dark on light.
        uniform float u_onLight;
        // The picture's bright areas, blurred (see Glow), and how much light they add.
        uniform shader u_glow;
        uniform float u_glowStrength;
        // The light the phosphors got on this sweep and, in u_history, a share of what they got on
        // all those before, each as drawn at the time (see Paint).
        uniform shader u_excited;
        uniform shader u_history;
        // By colour: how much of a sweep's light is still to come a sweep later, and how much of
        // the kept history is left by now.
        uniform float3 u_fade;
        uniform float3 u_carry;

        // Dave Hoskins' sine-free hash: fract(sin(x)) loses precision on GPUs and shows up as stripes.
        float3 hash3(float2 p) {
            float3 p3 = fract(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
            p3 += dot(p3, p3.yxz + 33.33);
            return fract((p3.xxy + p3.yzz) * p3.zyx);
        }

        // The same hash over position and time together, so each frame's values are
        // uncorrelated with the last's.
        float3 hash3At(float3 p) {
            float3 p3 = fract(p * float3(0.1031, 0.1030, 0.0973));
            p3 += dot(p3, p3.yxz + 33.33);
            return fract((p3.xxy + p3.yxx) * p3.zyx);
        }

        // How far a line starts early or late this frame, in screen pixels.
        float jitterOf(float line) {
            return (hash3(float2(line, floor(u_time * 30.0))).x - 0.5) * 2.0 * u_jitter;
        }

        // How far a line is pushed sideways by a magnetic field that swings back and forth as
        // the beam works its way down the screen, in screen pixels. The lines are drawn at
        // different moments, so each is caught at a different point of the swing.
        float weaveOf(float line) {
            float down = ((line + 0.5) * u_lineHeight) / u_size.y;
            return u_weave * sin(6.2832 * ((down * u_weaveBends) - u_weaveAt));
        }

        // How far back along a line the signal's trail is read: the picture at 'step' of up to eight
        // steps back, and how much it counts for. The steps are close enough together (two screen
        // pixels at most, which one reading covers) that the trail is one smooth fade, not a row of
        // separate copies of the picture; a long trail is cut short rather than spread thin.
        float2 trailAt(float step) {
            float back = step * clamp(u_smear, 1.0, 2.0);
            float counts = step > 0.0 && back > 3.0 * u_smear ? 0.0 : exp(-back / max(u_smear, 0.001));
            return float2(back, counts);
        }

        // The video signal along a scan line at a point: the picture as that line carries it.
        // The signal can't change at once, so each point also carries a fading share of what
        // was to its left, and edges trail off to the right. It's read a little ahead to make
        // up for the delay that gives, which keeps the picture where it's drawn. The line
        // arrives slightly early or late, differently every frame, and the weave pushes it
        // aside: 'push' is how much of the weave this gun's beam takes.
        half4 signalOn(float2 p, float line, float push) {
            float total = 0.0;
            float delay = 0.0;
            for (int i = 0; i < 8; i++) {
                float2 trail = trailAt(float(i));
                total += trail.y;
                delay += trail.x * trail.y;
            }

            float2 c = float2(p.x + jitterOf(line) + (weaveOf(line) * push) + (delay / total), ((line + 0.5) * u_lineHeight) + u_origin.y);
            // The first reading is at the line's middle, and the rest alternately above and below
            // it, so that between them they take in the line's whole height.
            float up = 0.25 * u_lineHeight;
            half4 signal = u_image.eval(c);
            for (int i = 1; i < 8; i++) {
                float2 trail = trailAt(float(i));
                if (trail.y <= 0.0) {
                    break;
                }

                float side = (mod(float(i), 2.0) * 2.0) - 1.0;
                signal += u_image.eval(c + float2(-trail.x, up * side)) * half(trail.y);
            }

            return signal / half(total);
        }

        // The three guns' beam currents for a signal with noise on it. A gun's current rises as
        // about the 2.4th power of its voltage, which is where a picture's gamma comes from. A
        // monochrome tube's one gun is driven by the picture's brightness, given here three times.
        float3 currentOf(half4 signal, float3 noise) {
            float3 volts = float3(signal.rgb) + (noise * float(signal.a));
            volts = mix(volts, float3(dot(volts, float3(0.299, 0.587, 0.114))), u_mono);
            return pow(max(volts, float3(0.0)), float3(2.4));
        }

        // The light a line's beams leave at a distance from the line's centre, in lines. Each
        // beam's spot is brightest at its middle and falls off as a bell curve, and is wider
        // the stronger its current, so bright lines merge and dim ones stand apart. A wider
        // spot is no brighter overall: the same energy is spread further.
        float3 sweptBy(float3 current, float off, float focus) {
            float3 spot = u_spot * (1.0 + (u_bloom * sqrt(min(current, float3(1.0))))) * focus;
            return current * exp(-(off * off) / (2.0 * spot * spot)) / (spot * 2.5066);
        }

        // How much of the mask and the scan lines a colour shows on a light picture, from the
        // linear light of its brightest channel: all of them while there's room to make the lit
        // parts as much brighter as the gain asks, falling to a quarter as they saturate.
        // Otherwise white would only be darkened by them, and striped all over.
        float roomFor(float brightest) {
            float most = max(u_gain.r, max(u_gain.g, u_gain.b));
            float room = clamp(((1.0 / max(brightest, 0.001)) - 1.0) / max(most - 1.0, 0.001), 0.25, 1.0);
            return mix(1.0, room, u_onLight);
        }

        // The light the three beams leave at a point, before the mask: from the point's own
        // scan line and from the one above and below, whose spots reach it when they're wide.
        // Linear light, with the picture's alpha.
        half4 beams(float2 p, float3 noise, float focus, float push) {
            float down = (p.y - u_origin.y) / u_lineHeight;
            float nearest = floor(down);
            float off = down - nearest - 0.5;

            half4 signal = signalOn(p, nearest, push);
            float3 current = currentOf(signal, noise);
            float3 swept = sweptBy(current, off, focus) +
                           sweptBy(currentOf(signalOn(p, nearest - 1.0, push), noise), off + 1.0, focus) +
                           sweptBy(currentOf(signalOn(p, nearest + 1.0, push), noise), off - 1.0, focus);

            // Lines too fine for the screen's pixels to show are left unswept, as are those of
            // a white that's already as bright as the screen gets.
            float lines = smoothstep(1.0, 2.5, u_lineHeight) * roomFor(max(current.r, max(current.g, current.b)));
            return half4(half3(mix(current, swept, lines)), signal.a);
        }

        // How far a point is from the nearest dot of one colour in a given row of a shadow mask,
        // in screen pixels. A colour's dots are a pitch apart along a row, and each row is half a
        // pitch along from the last.
        float dotInRow(float2 q, float row, float rowHeight) {
            float along = q.x - (row * 0.5 * u_maskPitch);
            along -= u_maskPitch * floor((along / u_maskPitch) + 0.5);
            return length(float2(along, q.y - (row * rowHeight)));
        }

        // How lit a point is by one colour's dots, 'first' being where the first of them is.
        float dotsAt(float2 q, float first) {
            // The dots of all three colours together are packed as closely as circles go, each a
            // third of a pitch from its neighbours.
            float each = u_maskPitch / 3.0;
            float rowHeight = each * 0.866;
            q.x -= first * each;
            float row = floor((q.y / rowHeight) + 0.5);
            float away = min(dotInRow(q, row, rowHeight), min(dotInRow(q, row - 1.0, rowHeight), dotInRow(q, row + 1.0, rowHeight)));
            return 1.0 - smoothstep((0.35 * each) - 0.25, (0.55 * each) + 0.25, away);
        }

        // How much of each beam the mask lets onto its own colour's phosphors at a point. An
        // aperture grille leaves unbroken stripes. A slot mask also has a dark bar across each
        // stripe every so often, half a slot lower in each column than the last. A shadow mask
        // has dots in threes instead.
        float3 maskAt(float2 p) {
            if (u_mask > 1.5) {
                float2 q = p - u_origin;
                return float3(dotsAt(q, 0.0), dotsAt(q, 1.0), dotsAt(q, 2.0)) * u_gain;
            }

            float x = fract((p.x - u_origin.x) / u_maskPitch);
            float3 across = abs(fract((float3(x) - u_stripes) + 0.5) - 0.5);
            float3 open = (1.0 - smoothstep(u_stripeEdges.x - u_soft, u_stripeEdges.y + u_soft, across)) * u_gain;

            float slot = 2.0 * u_maskPitch;
            float column = floor((p.x - u_origin.x) / u_maskPitch);
            float along = fract(((p.y - u_origin.y) / slot) + (0.5 * mod(column, 2.0)));
            float bar = 1.0 / slot;
            return open * mix(1.0, smoothstep(0.0, bar, min(along, 1.0 - along)) / (1.0 - bar), min(u_mask, 1.0));
        }

        // The light the three beams leave on the phosphors at a point this sweep, through the
        // mask, with the picture's alpha. Linear, and more than 1 where the mask's gain makes up
        // for its dark parts.
        float4 excitedAt(float2 p) {
            float2 fromMiddle = ((p - u_origin) / u_size) - 0.5;

            // Noise on the signal, per screen pixel and different every frame, mostly the same
            // on all three guns. The setting is its RMS size as a fraction of full white, and
            // an even spread from -0.5 to 0.5 has an RMS of 1 / sqrt(12). Time goes into the
            // hash as a separate coordinate: added to the position, it would only slide one
            // pattern across the screen.
            float frame = mod(floor(u_time * 24.0), 1024.0);
            float3 speck = hash3At(float3(floor(p) + float2(3.0, 71.0), frame));
            float3 noise = (mix(float3(speck.x), speck, 0.35) - 0.5) * u_noise * 3.4641;

            // The three beams don't land in quite the same place, and less so towards the
            // edges, where they're also harder to focus: the red lands outwards of the green
            // and the blue inwards. The phosphors are part of the glass, so they stay put.
            float2 apart = (fromMiddle * 2.0 * u_apartAtEdge) + float2(u_apart, 0.0);
            float focus = 1.0 + (0.7 * dot(fromMiddle, fromMiddle));
            // The three beams take different paths through a field that weaves the picture,
            // so it pushes each a little differently and the colours part where it's strongest.
            // A monochrome tube has the one beam, and nothing for it to part from.
            half4 green = beams(p, noise, focus, 1.0);
            float3 light = float3(green.g);
            if (u_mono < 0.5) {
                light = float3(beams(p + apart, noise, focus, 1.04).r, green.g, beams(p - apart, noise, focus, 0.96).b);
            }

            float room = roomFor(max(light.r, max(light.g, light.b)));
            return float4(light * mix(float3(1.0), maskAt(p), u_maskStrength * room), float(green.a));
        }

        // Light as it's kept from one sweep to the next: a quarter of it, as it can be up to four
        // times what the screen shows, and gamma-encoded so the dark end of a trail has enough steps.
        half4 kept(float3 light) {
            return half4(half3(pow(clamp(light * 0.25, float3(0.0), float3(1.0)), float3(1.0 / 2.2))), 1.0);
        }

        float3 unkept(half4 was) {
            return pow(float3(was.rgb), float3(2.2)) * 4.0;
        }

        // What the phosphors at a point got on earlier sweeps, weighed so that a picture that
        // hasn't changed gives the same as this sweep's light. The sweeps since the history was
        // last kept are taken to have drawn what this one does.
        float3 beforeAt(float2 p, float3 now) {
            return mix(now, unkept(u_history.eval(p)), u_carry);
        }

        // What a camera shows of a point, from the light its phosphors got on this sweep and on
        // those before. The phosphors glow briefly after the beam passes, the red longest, and
        // the beam comes back once a sweep. So it depends on how long ago the beam was there
        // ('age', in sweeps) and how long the shutter is open: open for a whole sweep it catches
        // every line the same, and for less it misses the lines the beam reached just before it
        // opened, and has yet to see the light of those the beam has only just reached. That dark
        // band sits where the beam is, and rolls slowly as the camera and the screen drift out of
        // step. The camera makes up for a short exposure, so the rest is no darker.
        half4 shown(float3 now, float3 before, half alpha, float2 p) {
            float2 fromMiddle = ((p - u_origin) / u_size) - 0.5;
            float age = fract((u_time * 0.12) - (fromMiddle.y + 0.5));
            float3 glowsFor = u_persistence * u_glowsFor;
            float3 thisSweep = exp(-max(age - u_shutter, 0.0) / glowsFor) - exp(-age / glowsFor);
            float3 lastSweep = exp(-(age + 1.0 - u_shutter) / glowsFor) - exp(-(age + 1.0) / glowsFor);
            // Every sweep before the last adds the same again, fainter by a sweep's fading.
            float3 light = ((now * thisSweep) + (before * lastSweep / (1.0 - exp(-1.0 / glowsFor)))) / u_shutter;

            // The picture is dimmer towards the corners, where the beams strike the glass at a
            // slant. That is much weaker on light pictures: unnoticed on a dark one, it would
            // turn a white one grey from the edges in.
            light *= 1.0 - (mix(0.9, 0.2, u_onLight) * dot(fromMiddle, fromMiddle));
            // A monochrome tube's light is all its phosphor's colour.
            light *= pow(u_phosphor, float3(2.2));
            half3 colour = min(half3(pow(clamp(light, float3(0.0), float3(1.0)), float3(1.0 / 2.2))), half3(alpha));

            // Light scattered inside the glass adds to that, and none where the picture is
            // transparent (outside a window's rounded corners). On light it darkens instead.
            half3 glow = u_glow.eval(p).rgb * half(u_glowStrength);
            glow = mix(glow, dot(glow, half3(0.299, 0.587, 0.114)) * half3(u_phosphor), half(u_mono));
            half3 lit = colour + (glow * (half3(alpha) - colour));
            half3 inked = colour * (1.0 - glow);
            return half4(mix(lit, inked, half(u_onLight)), alpha);
        }
        """;

    // The whole of it at once, for phosphors that fade within a sweep.
    private const string AtOnceSksl = TubeSksl + """

        half4 main(float2 p) {
            float4 now = excitedAt(p);
            return shown(now.rgb, now.rgb, half(now.a), p);
        }
        """;

    // The light the beams leave this sweep, to be kept.
    private const string ExcitedSksl = TubeSksl + """

        half4 main(float2 p) {
            return kept(excitedAt(p).rgb);
        }
        """;

    // The picture from that light and the history of the sweeps before.
    private const string ShownSksl = TubeSksl + """

        half4 main(float2 p) {
            float3 now = unkept(u_excited.eval(p));
            return shown(now, beforeAt(p, now), u_image.eval(p).a, p);
        }
        """;

    // The history as the next sweep will find it: this sweep's light, and what's left of the rest.
    private const string HistorySksl = TubeSksl + """

        half4 main(float2 p) {
            float3 now = unkept(u_excited.eval(p));
            return kept(((1.0 - u_fade) * now) + (u_fade * beforeAt(p, now)));
        }
        """;

    private static SKRuntimeEffect? TryCreate(string sksl)
    {
        var effect = SKRuntimeEffect.CreateShader(sksl, out var errors);
        return string.IsNullOrWhiteSpace(errors) ? effect : null;
    }

    // The glow's source: each of its pixels is the picture's bright areas averaged over the screen
    // pixels it covers. Each is picked out before averaging, or a thin bright line would average
    // away to nothing among the dark around it.
    private static SKRuntimeEffect? TryCreateBrightShaderEffect()
    {
        const string sksl = """
            uniform shader u_image;
            // Where the glow's first pixel is on the screen, and how many screen pixels each one is across.
            uniform float2 u_origin;
            uniform float u_step;
            // Picks out the bright areas (or, on light, the dark ones) from a colour.
            uniform float u_scale;
            uniform float u_shift;

            half4 main(float2 q) {
                float2 first = u_origin + (floor(q) * u_step);
                half4 sum = half4(0.0);
                for (int y = 0; y < 4; y++) {
                    if (float(y) >= u_step) {
                        break;
                    }
                    for (int x = 0; x < 4; x++) {
                        if (float(x) >= u_step) {
                            break;
                        }
                        half4 c = u_image.eval(first + float2(float(x), float(y)) + 0.5);
                        half3 straight = c.a > 0.0 ? c.rgb / c.a : half3(0.0);
                        sum += half4(clamp((straight * half(u_scale)) + half(u_shift), 0.0, 1.0) * c.a, c.a);
                    }
                }
                return sum / half(u_step * u_step);
            }
            """;

        var effect = SKRuntimeEffect.CreateShader(sksl, out var errors);
        return string.IsNullOrWhiteSpace(errors) ? effect : null;
    }

    // The stripe centres across a triplet, and the distances from a centre at which a stripe is
    // fully lit and then dark, all in triplets. At three screen pixels per triplet each stripe gets
    // one; wider triplets leave room for the dark gap a real tube has between them.
    private static (float[] Middles, float Lit, float Dark) StripeLayout(float pitch) => pitch switch
    {
        < 4 => ([1f / 6, 3f / 6, 5f / 6], 0.1f, 0.55f / 3),
        _ => ([1f / 8, 3f / 8, 5f / 8], 0.075f, 0.1375f),
    };

    // For each stripe, the reciprocal of the share of a triplet it lights, found by integrating
    // the shader's own falloff across one.
    private static float[] StripeGain((float[] Middles, float Lit, float Dark) layout, float soft)
    {
        const int Steps = 64;
        var gain = new float[3];
        for (var light = 0; light < 3; light++)
        {
            double lit = 0;
            for (var x = 0; x < Steps; x++)
            {
                var across = ((x + 0.5) / Steps) - layout.Middles[light] + 0.5;
                across = Math.Abs(across - Math.Floor(across) - 0.5);
                lit += 1 - Smoothstep(layout.Lit - soft, layout.Dark + soft, across);
            }

            var share = lit / Steps;
            gain[light] = share > 0.01 ? (float)(1 / share) : 1;
        }

        return gain;
    }

    // The same for a shadow mask's dots: the reciprocal of the share of the screen one colour's
    // dots light, found by integrating the shader's falloff outwards from a dot's centre. Each
    // colour's dots are a pitch apart along a row, and the rows a pitch times root 3 over 6 apart.
    private static float[] DotGain(float pitch)
    {
        const int Steps = 64;
        var dot = pitch / 3;
        var (lit, dark) = ((0.35 * dot) - 0.25, (0.55 * dot) + 0.25);
        double light = 0;
        for (var step = 0; step < Steps; step++)
        {
            var away = (step + 0.5) / Steps * dark;
            light += (1 - Smoothstep(lit, dark, away)) * 2 * Math.PI * away * (dark / Steps);
        }

        var gain = (float)(pitch * pitch * Math.Sqrt(3) / 6 / Math.Max(light, 0.01));
        return [gain, gain, gain];
    }

    private static double Smoothstep(double from, double to, double x)
    {
        var t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - (2 * t));
    }
}
