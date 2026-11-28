# Spectral atmosphere reference and license

CloudSky's optional spectral atmosphere adapts the atmospheric coefficients,
four-wavelength spectrum-to-XYZ fit, phase functions, and analytical multiple
scattering approximation from Blender's `intern/sky/source/sky_multiple_scattering.cpp`.

- Upstream: https://github.com/blender/blender/blob/a61c7412cfffed04db4504ca9c3aaaf585f02ae8/intern/sky/source/sky_multiple_scattering.cpp
- Source SHA256: `D294D573644771D50D70960BF54088BD66264FC5315819397B93B8C1BA9EF783`
- Retrieved: 2026-11-09.
- Author's explanation: https://fgarlin.com/blog/spectral-sky/
- Blender manual: https://docs.blender.org/manual/en/latest/render/shader_nodes/textures/sky.html
- Unmodified reference retained in `.analysis/BlenderSkyReference/sky_multiple_scattering.cpp`.

This is an adaptation for a Unity editor sky workflow, not a pixel-identical
Blender renderer. CloudSky uses linear sRGB, normalizes extraterrestrial solar
white to its existing unit-energy controls, concentrates transmittance LUT rows
near the ground, integrates transmission and view rays with a squared distance distribution, and
keeps the existing user ground color. Blender color management and its sun-disc
photometric calibration are not reproduced.

The four-wavelength fit and high-order approximation are specific to Earth's
atmosphere and the associated molecular, aerosol and ozone profiles. They are
not a general spectral radiative-transfer solver.

In `AtmosphereRevision = 5` (2026-11-28), CloudSky replaces the legacy four
monochromatic delta spikes (`630/560/490/430 nm`) with a continuous 4-partition
CIE 1931 2-deg × ASTM G-173 AM0 solar-weighted spectral quadrature across
`[608..725, 534..608, 478..534, 380..478] nm` (eliminating out-of-sRGB `430 nm`
negative-green violet clipping in Chappuis twilight), adds King molecular
depolarization (`rho_n = 0.0279`), finite `±0.266 deg` solar-disk Earth-shadow
penumbra, Neckel & Labs (1994) wavelength-dependent solar limb darkening, and
Sæmundsson (1986) differential horizon refraction flattening.

---

## Horizon-aware transmittance LUT parameterization & isotropic multi-scattering

The non-linear horizon-aware `(height, cosine) <-> (x_mu, x_r)` transmittance LUT
mapping (`CSSpectralTransmittanceParamsToUv` / `CSSpectralUvToTransmittanceParams`)
and isotropic multi-scattering transfer formulation are adapted from:

1. **Eric Bruneton — Precomputed Atmospheric Scattering (BSD-3-Clause)**
   - Upstream: https://github.com/ebruneton/precomputed_atmospheric_scattering (`atmosphere/functions.glsl`, commit `34f14e745cff948f4ca3157d1b62a445ffa7286f`)
   - Copyright (c) 2017 Eric Bruneton. All rights reserved.
   - Redistribution and use in source and binary forms, with or without modification, are permitted under the 3-Clause BSD License provided the copyright notice, list of conditions, and disclaimer are retained.

2. **Sébastien Hillaire / Epic Games — UnrealEngineSkyAtmosphere (MIT)**
   - Upstream: https://github.com/sebh/UnrealEngineSkyAtmosphere (`Resources/SkyAtmosphereCommon.hlsl`, commit `183ead5bdacc701b3b626347a680a2f3cd3d4fbd`)
   - Copyright (c) 2020 Epic Games, Inc. Licensed under the MIT License.

## MIT License

Copyright (c) 2022 Fernando García Liñán
Copyright (c) 2011-2025 Blender Authors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
