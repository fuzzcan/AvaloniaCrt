# How it works

The shader simulates the stages of a CRT in order:

1. **Signal.** Each scanline carries the picture as an analogue signal with limited bandwidth, so
   edges blur to the right.
2. **Guns.** The signal drives three electron guns. Beam current rises as roughly the 2.4th power
   of the voltage.
3. **Beam.** Each beam sweeps its scanline as a spot that is brightest at the centre and widens
   with current. Bright scanlines merge with their neighbours; dim ones stay separate.
4. **Convergence and mask.** The three beams land at slightly different positions, while the
   phosphors are fixed to the glass. The mask restricts each beam to the phosphors of its own
   colour.
5. **Decay.** The phosphors keep glowing briefly after the beam passes, red the longest. A camera
   with a shutter time shorter than one full sweep captures a dark band at the beam's position,
   which rolls slowly down the picture.
6. **Persistence.** Phosphors that are still glowing when the beam returns add light from earlier
   sweeps, so moving content leaves a fading trail and new content takes a moment to reach full
   brightness. The phosphors of a colour tube decay too quickly for this to be visible; the slow
   phosphors of old green and amber monitors do not. One sweep is 1/60 of a second.

Not simulated:

- Screen curvature, because it would offset the rendered content from where pointer input lands.
- Interlacing.
