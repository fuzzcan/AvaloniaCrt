using SkiaSharp;

namespace AvaloniaCrt;

/// <summary>
/// Renders a picture through the CRT shader. The shader simulates the stages of a tube: beams that
/// widen with current as they sweep the scanlines, a mask that restricts each beam to the phosphors
/// of its own colour, and phosphors that keep glowing briefly after the beam passes. It depends
/// only on SkiaSharp, so it can be used on any Skia canvas, not only in an Avalonia window.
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

    /// <summary>How far the effect extends past the picture's edges, in screen pixels.</summary>
    public static int Reach(CrtSettings look) =>
        (int)Math.Ceiling(Math.Max(1, look.LineHeight) + (2.5 * Math.Max(look.Smear, 0)) + Math.Max(look.Convergence, 0) + Math.Max(look.EdgeConvergence, 0) + Math.Max(look.Weave, 0) + Math.Max(look.JoltSize, 0)) + 1;

    /// <summary>The glow's blur radius, in screen pixels.</summary>
    public static float GlowSpread(CrtSettings look) => (float)(look.HalationSpread * Math.Max(1, look.LineHeight));

    /// <summary>
    /// Paints <paramref name="picture"/> with the effect over the canvas's existing content. All
    /// coordinates are in the canvas's device pixels, so its matrix must be the identity.
    /// </summary>
    /// <param name="graphics">The canvas's GPU context, if it has one. Used to create the intermediate surfaces.</param>
    /// <param name="at">The picture's top-left corner.</param>
    /// <param name="area">The area to paint. It may extend past the picture to include the pixels the effect adds beyond the picture's edges.</param>
    /// <param name="screen">The full screen the picture belongs to. The scanlines, mask and vignette are laid out relative to it.</param>
    /// <param name="beyond">How the picture is sampled past its edges.</param>
    /// <param name="time">Time in seconds. Drives the animated parts of the effect.</param>
    /// <param name="onLight">
    /// Whether the picture is dark content on a light background. In that case the dark areas
    /// spread instead of the bright areas glowing, because a glow from the white background would
    /// erode them. The mask and scanlines also fade as a colour approaches white, because the lit
    /// parts cannot get brighter to compensate for the dark gaps between them.
    /// </param>
    /// <param name="scratch">
    /// Intermediate surfaces that are reused between calls, for a caller that paints every frame.
    /// Trails require one, because it stores the light from earlier sweeps. The trail history only
    /// advances when <paramref name="area"/> covers all of <paramref name="screen"/>.
    /// </param>
    /// <param name="sinceJolt">Seconds since the last jolt (see <see cref="CrtSettings.JoltSize"/>). Omit it if there has been none.</param>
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
        // Placeholder for a child shader that has no input. It contributes nothing.
        using var nothing = SKShader.CreateColor(SKColors.Transparent);

        // Per colour: the fraction of a sweep's light that the phosphors still emit one sweep later
        // (red's decay time is 1.5 times green's and blue's is 0.67 times), and the fraction of the
        // stored history that remains now.
        var persistence = Math.Max(0.001, look.Persistence);
        // A monochrome tube has a single phosphor, with one colour and one decay time.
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

            // Each stripe needs at least one screen pixel, and each dot two.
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
            // The gain depends only on the mask, so it is cached between frames.
            var gain = _gain;
            if (gain is null || gain.MaskPitch != maskPitch || gain.Dots != dots)
            {
                _gain = gain = new GainAt(maskPitch, dots, dots ? DotGain(maskPitch) : StripeGain(layout, soft));
            }

            uniforms["u_gain"] = gain.Gain;
            uniforms["u_persistence"] = (float)persistence;
            // The shutter is open for the remainder of the sweep.
            uniforms["u_shutter"] = (float)(1 - Math.Clamp(look.Band, 0, 0.9));
            uniforms["u_noise"] = (float)look.Noise;
            uniforms["u_jitter"] = (float)look.Jitter;

            // A jolt is strongest when it starts and has almost fully decayed after JoltLength
            // seconds.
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

        // If the phosphors have fully decayed by the next sweep there is no trail, so no history is
        // needed.
        var whole = SKRectI.Floor(screen);
        if (fade[0] < 0.002f || scratch is null || !scratch.KeepTrails(graphics, whole))
        {
            Draw(canvas, AtOnceEffect!, area, nothing, nothing);
            return;
        }

        // A sweep is 1/60 s. The stored history is as it was one sweep after it was stored, so it
        // is attenuated by one fade factor for each further sweep since then, and is zero if it was
        // never stored.
        var sweeps = (time - scratch.TrailsKeptAt) * 60f;
        for (var colour = 0; colour < 3; colour++)
        {
            carry[colour] = sweeps >= 0 ? (float)Math.Pow(fade[colour], Math.Max(sweeps, 1) - 1) : 0;
        }

        // The stored surfaces cover the screen, with the screen's top-left corner at their origin.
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

        // The history only advances after a full-screen paint. Otherwise parts of it would be one
        // sweep ahead of the rest.
        if (area.Left <= whole.Left && area.Top <= whole.Top && area.Right >= whole.Right && area.Bottom >= whole.Bottom)
        {
            DrawKept(scratch.NextHistory!, HistoryEffect!, whole, excitedShader, historyShader);
            scratch.TrailsKept(time);
        }
    }

    // The most recently computed gain and the mask it applies to. The record is replaced as a
    // whole, so painting from several threads at worst computes it twice.
    private sealed record GainAt(float MaskPitch, bool Dots, float[] Gain);

    private static GainAt? _gain;

    /// <summary>The glow for an area, rendered separately and kept alive until the screen has been drawn with it.</summary>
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

    // The picture's bright areas, blurred, to simulate light scattered inside the glass. On a light
    // background it uses the dark areas instead, which is the same glow applied to the picture's
    // negative. When the blur radius is at least 1.5 glow pixels, rendering at half or quarter
    // resolution loses no visible detail and saves most of the work on a large window.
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
            // A reused surface can be larger than this glow and still contain the previous one. The
            // first pixel beyond the glow is also cleared, because filtering reads that far.
            var canvas = surface.Canvas;
            canvas.Save();
            canvas.ClipRect(SKRect.Create(width + 1, height + 1));
            canvas.Clear(SKColors.Transparent);
            canvas.ClipRect(SKRect.Create(width, height));
            canvas.DrawRect(SKRect.Create(width, height), paint);
            canvas.Restore();
        }

        // Snapshot the whole surface: a partial snapshot copies pixels, while a full one shares the
        // surface's pixels.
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

    // The CRT simulation, in stages. The signal drives three guns. Their beams sweep the scanlines
    // as spots that widen with current. Each beam's light reaches only its own phosphors through
    // the mask. Each phosphor keeps glowing briefly after the beam passes, so a camera whose
    // shutter is open for less than a full sweep captures a dark band, and a phosphor with a long
    // enough decay still shows light from earlier sweeps.
    //
    // When the phosphors decay within one sweep, everything is drawn in a single pass. With a
    // longer decay, the light the beams deposit is first drawn to a separate surface, so that it
    // can be both displayed and stored for later sweeps. See the four shaders built from this
    // source.
    private const string TubeSksl = """
        // The picture. One unit is one screen pixel.
        uniform shader u_image;
        uniform float2 u_origin;
        uniform float2 u_size;
        // Scanline spacing, in screen pixels.
        uniform float u_lineHeight;
        // The beam spot size at low current, in scanlines, and how much it widens at full current.
        uniform float u_spot;
        uniform float u_bloom;
        // Distance the signal takes to respond to a change along a scanline, in screen pixels.
        uniform float u_smear;
        // Offset of the red and blue beams from the green beam, in screen pixels: a constant part
        // and an additional part that grows towards the edges.
        uniform float u_apart;
        uniform float u_apartAtEdge;
        // Width of one triplet of red, green and blue phosphor stripes in screen pixels, and the
        // mask's intensity.
        uniform float u_maskPitch;
        uniform float u_maskStrength;
        // 0 for an aperture grille, 1 for a slot mask, 2 for a shadow mask.
        uniform float u_mask;
        // 1 for a single-gun, single-phosphor tube, and that phosphor's colour.
        uniform float u_mono;
        uniform float3 u_phosphor;
        // Each stripe's centre within a triplet, and the distances from the centre at which the
        // stripe is fully lit and fully dark. All in triplet widths.
        uniform float3 u_stripes;
        uniform float2 u_stripeEdges;
        // Half a screen pixel, in triplet widths. Every edge is softened by this amount so that a
        // triplet width that is not a whole number of screen pixels does not shimmer.
        uniform float u_soft;
        // Compensates for the dark area around each stripe so average brightness is kept.
        uniform float3 u_gain;
        // Each colour's decay time relative to green's, then the green phosphor's decay time and
        // the shutter's open time, both in sweeps.
        uniform float3 u_glowsFor;
        uniform float u_persistence;
        uniform float u_shutter;
        uniform float u_noise;
        // Maximum horizontal offset of a scanline's start, in screen pixels.
        uniform float u_jitter;
        // Weave amplitude in screen pixels, the number of bends down the screen, and how far the
        // bends have travelled down, in screen heights.
        uniform float u_weave;
        uniform float u_weaveBends;
        uniform float u_weaveAt;
        // Time in seconds. Drives all animation.
        uniform float u_time;
        // 1 for dark content on a light background.
        uniform float u_onLight;
        // The picture's bright areas, blurred (see Glow), and how much light they add.
        uniform shader u_glow;
        uniform float u_glowStrength;
        // u_excited is the light deposited on the phosphors this sweep. u_history is a weighted sum
        // of the light from all earlier sweeps. Both are as rendered at the time (see Paint).
        uniform shader u_excited;
        uniform shader u_history;
        // Per colour: the fraction of a sweep's light still emitted one sweep later, and the
        // fraction of the stored history that remains now.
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

        // Horizontal offset of a scanline's start this frame, in screen pixels.
        float jitterOf(float line) {
            return (hash3(float2(line, floor(u_time * 30.0))).x - 0.5) * 2.0 * u_jitter;
        }

        // Horizontal displacement of a scanline, in screen pixels, caused by a magnetic field that
        // oscillates while the beam moves down the screen. Each scanline is drawn at a different
        // time, so each is displaced by a different phase of the oscillation.
        float weaveOf(float line) {
            float down = ((line + 0.5) * u_lineHeight) / u_size.y;
            return u_weave * sin(6.2832 * ((down * u_weaveBends) - u_weaveAt));
        }

        // One tap of the signal's horizontal trail: x is the distance back along the scanline for
        // tap 'step' (of up to eight), and y is its weight. Taps are at most two screen pixels
        // apart, which a single filtered sample covers, so the trail is a smooth fade and not a row
        // of separate copies of the picture. A long trail is truncated instead of being sampled
        // sparsely.
        float2 trailAt(float step) {
            float back = step * clamp(u_smear, 1.0, 2.0);
            float counts = step > 0.0 && back > 3.0 * u_smear ? 0.0 : exp(-back / max(u_smear, 0.001));
            return float2(back, counts);
        }

        // The video signal on a scanline at a point. The signal has limited bandwidth, so each
        // point also includes a decaying fraction of the signal to its left, which blurs edges to
        // the right. Sampling is shifted ahead to cancel the delay this introduces, so the picture
        // stays aligned with its position. The scanline is offset by jitter, which differs every
        // frame, and by the weave. 'push' scales the weave for this gun's beam.
        half4 signalOn(float2 p, float line, float push) {
            float total = 0.0;
            float delay = 0.0;
            for (int i = 0; i < 8; i++) {
                float2 trail = trailAt(float(i));
                total += trail.y;
                delay += trail.x * trail.y;
            }

            float2 c = float2(p.x + jitterOf(line) + (weaveOf(line) * push) + (delay / total), ((line + 0.5) * u_lineHeight) + u_origin.y);
            // The first sample is at the scanline's centre. The others alternate above and below
            // it, so that together they cover the scanline's full height.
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

        // The beam currents of the three guns for a signal with noise added. A gun's current rises
        // as roughly the 2.4th power of its voltage, which is the origin of display gamma. A
        // monochrome tube's single gun is driven by the picture's luminance, returned here in all
        // three channels.
        float3 currentOf(half4 signal, float3 noise) {
            float3 volts = float3(signal.rgb) + (noise * float(signal.a));
            volts = mix(volts, float3(dot(volts, float3(0.299, 0.587, 0.114))), u_mono);
            return pow(max(volts, float3(0.0)), float3(2.4));
        }

        // The light deposited by a scanline's beams at a distance 'off' from the scanline's centre,
        // in scanlines. Each beam spot has a Gaussian profile that widens with current, so bright
        // scanlines merge and dim ones stay separate. The profile is normalised, so a wider spot
        // has the same total energy.
        float3 sweptBy(float3 current, float off, float focus) {
            float3 spot = u_spot * (1.0 + (u_bloom * sqrt(min(current, float3(1.0))))) * focus;
            return current * exp(-(off * off) / (2.0 * spot * spot)) / (spot * 2.5066);
        }

        // The fraction of the mask and scanline effect to apply on a light background, from the
        // linear value of the brightest channel. It is 1 while the lit parts have headroom to be
        // brightened by the full gain, and falls to 0.25 as they saturate. Without this, white
        // could only be darkened by the mask and scanlines, and would show stripes everywhere.
        float roomFor(float brightest) {
            float most = max(u_gain.r, max(u_gain.g, u_gain.b));
            float room = clamp(((1.0 / max(brightest, 0.001)) - 1.0) / max(most - 1.0, 0.001), 0.25, 1.0);
            return mix(1.0, room, u_onLight);
        }

        // The light the three beams deposit at a point, before the mask: from the point's own
        // scanline and from the scanlines above and below, whose spots reach it when they are wide.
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

            // Skip the scanline profile when the scanlines are too fine for the screen's pixels to
            // resolve, and for white that is already at the screen's maximum brightness.
            float lines = smoothstep(1.0, 2.5, u_lineHeight) * roomFor(max(current.r, max(current.g, current.b)));
            return half4(half3(mix(current, swept, lines)), signal.a);
        }

        // Distance from a point to the nearest dot of one colour in a given row of a shadow mask,
        // in screen pixels. Dots of one colour are one pitch apart along a row, and each row is
        // offset by half a pitch from the previous one.
        float dotInRow(float2 q, float row, float rowHeight) {
            float along = q.x - (row * 0.5 * u_maskPitch);
            along -= u_maskPitch * floor((along / u_maskPitch) + 0.5);
            return length(float2(along, q.y - (row * rowHeight)));
        }

        // How strongly a point is lit by one colour's dots. 'first' is the index of that colour's
        // first dot.
        float dotsAt(float2 q, float first) {
            // The dots of all three colours together are hexagonally close-packed, each a third of
            // a pitch from its neighbours.
            float each = u_maskPitch / 3.0;
            float rowHeight = each * 0.866;
            q.x -= first * each;
            float row = floor((q.y / rowHeight) + 0.5);
            float away = min(dotInRow(q, row, rowHeight), min(dotInRow(q, row - 1.0, rowHeight), dotInRow(q, row + 1.0, rowHeight)));
            return 1.0 - smoothstep((0.35 * each) - 0.25, (0.55 * each) + 0.25, away);
        }

        // The fraction of each beam that the mask passes to the phosphors of its own colour at a
        // point. An aperture grille gives continuous stripes. A slot mask adds a dark bar across
        // each stripe at intervals, offset by half a slot in alternate columns. A shadow mask uses
        // dot triads instead.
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

        // The light the three beams deposit on the phosphors at a point this sweep, after the mask,
        // with the picture's alpha. Linear, and above 1 where the mask's gain compensates for its
        // dark parts.
        float4 excitedAt(float2 p) {
            float2 fromMiddle = ((p - u_origin) / u_size) - 0.5;

            // Signal noise, per screen pixel and different every frame, mostly correlated across
            // the three guns. The setting is the RMS amplitude as a fraction of full white, and a
            // uniform distribution from -0.5 to 0.5 has an RMS of 1 / sqrt(12). Time is passed to
            // the hash as a separate coordinate, because adding it to the position would only slide
            // one pattern across the screen.
            float frame = mod(floor(u_time * 24.0), 1024.0);
            float3 speck = hash3At(float3(floor(p) + float2(3.0, 71.0), frame));
            float3 noise = (mix(float3(speck.x), speck, 0.35) - 0.5) * u_noise * 3.4641;

            // The three beams land at slightly different positions, increasingly so towards the
            // edges, where focus is also worse: red lands outward of green and blue inward. The
            // phosphors are fixed to the glass and do not move.
            float2 apart = (fromMiddle * 2.0 * u_apartAtEdge) + float2(u_apart, 0.0);
            float focus = 1.0 + (0.7 * dot(fromMiddle, fromMiddle));
            // The three beams take different paths through the field that causes the weave, so each
            // is displaced slightly differently and the colours separate where the weave is
            // strongest. A monochrome tube has a single beam, so there is no separation.
            half4 green = beams(p, noise, focus, 1.0);
            float3 light = float3(green.g);
            if (u_mono < 0.5) {
                light = float3(beams(p + apart, noise, focus, 1.04).r, green.g, beams(p - apart, noise, focus, 0.96).b);
            }

            float room = roomFor(max(light.r, max(light.g, light.b)));
            return float4(light * mix(float3(1.0), maskAt(p), u_maskStrength * room), float(green.a));
        }

        // Encodes light for storage between sweeps. It is scaled by 0.25, because it can be up to
        // four times what the screen displays, and gamma-encoded to keep enough precision at the
        // dark end of a trail.
        half4 kept(float3 light) {
            return half4(half3(pow(clamp(light * 0.25, float3(0.0), float3(1.0)), float3(1.0 / 2.2))), 1.0);
        }

        float3 unkept(half4 was) {
            return pow(float3(was.rgb), float3(2.2)) * 4.0;
        }

        // The light the phosphors at a point received on earlier sweeps, weighted so that an
        // unchanged picture gives the same value as this sweep's light. Sweeps since the history
        // was last stored are assumed to have drawn the same as this one.
        float3 beforeAt(float2 p, float3 now) {
            return mix(now, unkept(u_history.eval(p)), u_carry);
        }

        // What a camera records at a point, from the light its phosphors received on this sweep and
        // on earlier ones. The phosphors keep glowing briefly after the beam passes, red the
        // longest, and the beam returns once per sweep. The result therefore depends on how long
        // ago the beam was at the point ('age', in sweeps) and on how long the shutter is open. If
        // it is open for a full sweep, every scanline is exposed equally. If it is open for less,
        // it misses the scanlines the beam reached just before it opened, and has not yet received
        // the light of those the beam has just reached. This produces a dark band at the beam's
        // position, which rolls slowly as the camera and the screen drift out of sync. Brightness
        // is divided by the shutter time, as a camera's exposure compensation would do, so the rest
        // of the picture is not darkened.
        half4 shown(float3 now, float3 before, half alpha, float2 p) {
            float2 fromMiddle = ((p - u_origin) / u_size) - 0.5;
            float age = fract((u_time * 0.12) - (fromMiddle.y + 0.5));
            float3 glowsFor = u_persistence * u_glowsFor;
            float3 thisSweep = exp(-max(age - u_shutter, 0.0) / glowsFor) - exp(-age / glowsFor);
            float3 lastSweep = exp(-(age + 1.0 - u_shutter) / glowsFor) - exp(-(age + 1.0) / glowsFor);
            // Each sweep before the last contributes the same amount again, reduced by one sweep's
            // decay.
            float3 light = ((now * thisSweep) + (before * lastSweep / (1.0 - exp(-1.0 / glowsFor)))) / u_shutter;

            // The picture is dimmer towards the corners, where the beams hit the glass at an angle.
            // This vignette is much weaker on a light background: it is hardly noticeable on a dark
            // picture, but it would turn a white one grey from the edges inward.
            light *= 1.0 - (mix(0.9, 0.2, u_onLight) * dot(fromMiddle, fromMiddle));
            // A monochrome tube emits only its phosphor's colour.
            light *= pow(u_phosphor, float3(2.2));
            half3 colour = min(half3(pow(clamp(light, float3(0.0), float3(1.0)), float3(1.0 / 2.2))), half3(alpha));

            // Add the light scattered inside the glass, except where the picture is transparent
            // (outside a window's rounded corners). On a light background it darkens instead.
            // The glow is made from the picture before it is displaced, so it is sampled where the
            // weave moves this scanline to. Otherwise a jolt would leave the glow behind at the
            // picture's resting position.
            float line = floor((p.y - u_origin.y) / u_lineHeight);
            half3 glow = u_glow.eval(p + float2(weaveOf(line), 0.0)).rgb * half(u_glowStrength);
            glow = mix(glow, dot(glow, half3(0.299, 0.587, 0.114)) * half3(u_phosphor), half(u_mono));
            half3 lit = colour + (glow * (half3(alpha) - colour));
            half3 inked = colour * (1.0 - glow);
            return half4(mix(lit, inked, half(u_onLight)), alpha);
        }
        """;

    // Single pass, for phosphors that decay within one sweep.
    private const string AtOnceSksl = TubeSksl + """

        half4 main(float2 p) {
            float4 now = excitedAt(p);
            return shown(now.rgb, now.rgb, half(now.a), p);
        }
        """;

    // The light the beams deposit this sweep, encoded for storage.
    private const string ExcitedSksl = TubeSksl + """

        half4 main(float2 p) {
            return kept(excitedAt(p).rgb);
        }
        """;

    // The displayed picture, from that light and the history of earlier sweeps.
    private const string ShownSksl = TubeSksl + """

        half4 main(float2 p) {
            float3 now = unkept(u_excited.eval(p));
            return shown(now, beforeAt(p, now), u_image.eval(p).a, p);
        }
        """;

    // The history for the next sweep: this sweep's light plus the remaining part of the earlier
    // history.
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

    // The glow's source. Each glow pixel is the average of the picture's bright areas over the
    // screen pixels it covers. The bright areas are extracted before averaging, otherwise a thin
    // bright line would be averaged away by the dark pixels around it.
    private static SKRuntimeEffect? TryCreateBrightShaderEffect()
    {
        const string sksl = """
            uniform shader u_image;
            // The screen position of the glow's first pixel, and the size of one glow pixel in
            // screen pixels.
            uniform float2 u_origin;
            uniform float u_step;
            // Scale and offset that extract the bright areas (or, on a light background, the dark
            // ones) from a colour.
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

    // The stripe centres within a triplet, and the distances from a centre at which a stripe is
    // fully lit and fully dark, all in triplet widths. At three screen pixels per triplet each
    // stripe gets one pixel. Wider triplets leave room for the dark gap a real tube has between
    // stripes.
    private static (float[] Middles, float Lit, float Dark) StripeLayout(float pitch) => pitch switch
    {
        < 4 => ([1f / 6, 3f / 6, 5f / 6], 0.1f, 0.55f / 3),
        _ => ([1f / 8, 3f / 8, 5f / 8], 0.075f, 0.1375f),
    };

    // For each stripe, the reciprocal of the fraction of a triplet it lights, computed by
    // integrating the shader's own falloff across one triplet.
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

    // The same for a shadow mask: the reciprocal of the fraction of the screen that one colour's
    // dots light, computed by integrating the shader's falloff outward from a dot's centre. Dots of
    // one colour are one pitch apart along a row, and rows are pitch * sqrt(3) / 6 apart.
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
