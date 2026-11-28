# Moon surface source and usage notice

Recorded: 2026-11-10.

## NASA lunar color map

- Production asset: `Assets/CloudSky/Textures/Celestial/lroc_color_poles_1k.jpg`.
- Original file: https://www.nasa.gov/wp-content/uploads/2019/09/lroc_color_poles_1k.jpg
- Official article: https://www.nasa.gov/missions/nasa-goddard-creates-cgi-moon-kit-as-a-form-of-visual-storytelling/
- CGI Moon Kit: https://svs.gsfc.nasa.gov/4720/
- Credit: **NASA/Goddard/Scientific Visualization Studio**.
- Original dimensions: 1024 x 512, 24-bit RGB.
- Original file size: 139068 bytes.
- Original SHA256: `B246064F217F8D479DF78C49C7C8595A8F5FBDA008A72FD539978D2E121E0109`.

The official article directly links this JPEG as the lunar color map and
describes the mapping as centered on zero longitude. The downloaded original is
actual lunar surface imagery; it is not the article's sphere-wrapping animation.
The source JPEG was retained without modification. Its production copy has the
same SHA256, and Unity 2022.3.22f1 imported and rendered it in the isolated
M4.1 validation project. Evidence is recorded under `Evidence/MoonNight/`.

## Color interpretation

This exact JPEG has no embedded ICC profile and no EXIF ColorSpace field.
Its original transfer function has not been independently confirmed.
CloudSky's initial **sRGB display-texture import is an artistic convention**,
not a claim that this file contains calibrated linear lunar reflectance.
Do not assign the metadata of a different TIFF, EXR, or later Moon Kit release
to this JPEG. The color map must not be treated as measured absolute albedo.

## Source acknowledgement and use

NASA Images and Media Usage Guidelines:
https://www.nasa.gov/nasa-brand-center/images-and-media/

Retain the source acknowledgement above. NASA's guidance distinguishes its media
from protected identifiers and from third-party material, and does not permit
implied NASA endorsement. Check asset-specific credits and the applicable
guidelines when distributing a product. This notice does not designate the image
as CC0 or grant rights beyond the original source conditions.

The original article and usage guidance, download hash, and image metadata are
retained in the project research archive under
`.analysis/NightResearch/MoonSources/` and `.analysis/NightResearch/MoonAssets/`.
Archive availability is separate from the self-contained production asset.

## Moon shading reference

Henrik Wann Jensen et al., *A Physically-Based Night Sky Model*, SIGGRAPH 2001:
https://graphics.stanford.edu/~henrik/papers/nightsky/

The author's PDF, pages 4-5, provides the Hapke-Lommel-Seeliger surface response
(Equations 2-4) and the simplified integrated moonlight phase law (Equation 5).
CloudSky uses these as algorithm references; the PDF's prose and illustrations
are not included in the texture asset. Surface appearance, integrated moonlight,
and artistic exposure are separate quantities. Their use does not establish
absolute photometric calibration.
