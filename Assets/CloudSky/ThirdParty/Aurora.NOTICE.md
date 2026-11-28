# Aurora reference

The procedural curtain implementation was informed by the footprint and
altitude-emission organization described in:

- Orion Lawlor and Jon Genetti, *Interactive Volume Rendering Aurora on the GPU*.
- Author's Unity implementation: https://github.com/olawlor/AuroraRendererUnity
- Reviewed commit: `5bf5d619c4a3ee9344ec81e9b7895fe7afa795a7`.

The author's repository releases its shader code and datasets not otherwise
copyrighted into the public domain, with an Unlicense text. The reviewed
README, shader and license are archived in
`Evidence/NightSkyResearch-20261110/VisualSources/`.

CloudSky generates its curtain procedurally and integrates its own atmosphere
and foreground cloud transmission. It does not include the reference volume
datasets or repeat the reference renderer's display gamma and atmosphere.
This attribution does not license unrelated third-party datasets.

The user-provided Shadertoy references were successfully inspected through
ego-browser on 2026-11-10 after earlier HTTP 403 failures:
XtGGRt (nimitz), ttScDc (alro), ftyyzw (fishy), 3ss3R4 (supervitas).
Their visual rhythm, sparse filaments and layered curtains informed the art
direction. CloudSky's density, analytic noise gradient, volume integration and
air-path composition are independently written; no Shadertoy source, texture,
scene geometry or display effects are bundled in Assets or the bake.
The 2026-11-11 continuous mode replaces the finite set of curtain centerlines
with independently written, domain-warped iso-contours over a horizontal
field. Analytic gradients filter the contours over ray segments and pixels.
Field coverage and a soft geographic radius control the extent; the original
discrete mode remains available. No triangular-noise or glow-density code
from Shadertoy is copied.
The inspected reference code stays in Evidence only. This does not relicense
the reference works, which retain their respective terms.

The overlapping-layer and height-color revision on 2026-11-11 shares the
existing analytic fold field across independently bent contours. Its three
color bands are defined by emission altitude, not by the integration sample
index. These additions are independently written; no new third-party source
or dataset is distributed.

The free-height-gradient and finite-width refinement also consults:

- Lawlor / Genetti, Interactive Volume Rendering Aurora on the GPU, WSCG 2011:
  https://www.cs.uaf.edu/~olawlor/papers/2010/aurora/lawlor_aurora_2010.pdf
- Baranoski / Wan / Rokne / Bell, Simulating the Dynamics of Auroral Phenomena,
  ACM Transactions on Graphics 24(1), 2005, pp. 37-59:
  https://www.npsg.uwaterloo.ca/resources/docs/aurora-dynamics.pdf

The soft emitting body, height-dependent bend and separated layer contours are
independent artistic approximations, not the papers' complete plasma solver or
a calibrated spectral simulation. Unity's editable HDR Gradient supplies the
height colors and emission strength. User-provided real aurora footage informs
the sample palette and shape balance only; no video pixels, frames or audio
are included in Assets or baked outputs. Research receipts stay in Evidence.

The coherent-arc mode adds an independently written, single-valued analytic
centerline with bounded folds. Its along-curve parameter organizes travelling
rays; it is not an exact arc-length map and does not represent self-intersecting
or overhanging plasma vortices. Height emission, finite curtain width, companion
arcs, and broad faint emission are separate controls. Pixel and ray-segment
footprints filter thin structures. Broad faint emission is an art approximation,
not a complete multiple-scattering solution or a camera bloom pass.

Additional structure references inspected on 2026-11-11:

- Baranoski et al., Simulating the Aurora, 2003:
  https://www.npsg.uwaterloo.ca/resources/docs/aurora1.pdf
- AuroraSketcher, https://github.com/lun0522/AuroraSketcher
  (path-authoring structure only; no code or textures redistributed).

XtGGRt and ttScDc were also re-inspected in a live browser. The new arc,
ray-filtering, and emission code is original; no NC Shadertoy code is copied.
