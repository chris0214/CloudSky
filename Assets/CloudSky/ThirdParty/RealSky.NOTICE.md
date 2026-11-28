# Real sky sources and credits

## HYG v4.4

- Source: https://codeberg.org/astronexus/hyg
- Catalog: David Nash / Astronomy Nexus, HYG Database.
- License: Creative Commons Attribution-ShareAlike 4.0 International.
  https://creativecommons.org/licenses/by-sa/4.0/
- Original compressed CSV SHA256:
  `00b349893b9a53106dd488d8371e8d2fa586043e500bb3cdb8bff3931682197d`
- Changes: exclude the Sun, select apparent magnitude <= 7.5, retain J2000
  RA/declination, magnitude, B-V colour index and identification; encode expanded
  direction buckets in `HygStarData.asset`. The JSON subset and derived data
  texture are provided under CC BY-SA 4.0.
- Rendering uses approximate colour and artistic intensity, not calibrated
  stellar spectra. Proper motion, variable stars, planets and atmospheric
  refraction of point stars are not simulated.

## Milky Way panorama

- Image: `eso0932a`, The Milky Way panorama.
- Credit: **ESO/S. Brunier**
- Source: https://www.eso.org/public/images/eso0932a/
- Download: https://cdn.eso.org/images/large/eso0932a.jpg
- Usage terms: https://www.eso.org/public/copyright/
  Creative Commons Attribution 4.0 International, subject to the source terms.
- Changes: the original variant resizes 6000x3000 to 4096x2048.
  `ESO-MilkyWay-Diffuse6K.png` retains the source's native 6000x3000 dimensions.
  Both use local median luminance clipping to suppress compact photographed
  stars, with linear sampling, artistic gain, contrast and saturation in the
  shader. Some photographic stellar halos may remain.
- Optional procedural fine modulation adds bounded artistic texture over the
  observed structure. It does not recover real details absent from the source
  or provide a higher-resolution astronomical observation.
- This is a photographic colour panorama, not a calibrated HDR radiance map.
  Brightness is an artistic adjustment. No claim of photometric accuracy.

Include the credit `ESO/S. Brunier` and identify modifications when sharing
the panorama or a bake that uses it. Keep the HYG attribution and share-alike
notice with distributed derived star data. Review the source terms for the
particular exported combination; this notice does not change their licenses.

## Astronomy Engine

- Don Cross / cosinekitty.
- https://github.com/cosinekitty/astronomy
- Pinned commit: `865d3da7d8112bbc7911238052c6af4aaf877181`
- C# source is unmodified in `Editor/ThirdParty/AstronomyEngine/astronomy.cs`.
- MIT license: `Editor/ThirdParty/AstronomyEngine/LICENSE.txt`.
- Used in Unity's editor only for date/location transforms and Sun/Moon
  directions. Static bakes do not require this code at runtime.
