# Godot-RealisticEnvironments & NASA SVS 2020 Milky Way Reference and License

NNK-Cloud / CloudSky incorporates clean-room HLSL adaptations of the following components
and public-domain astronomical map from `itzMeerkat/Godot-RealisticEnvironments`:

1. **NASA SVS Deep Star Maps 2020 Calibrated Milky Way (`NASA-SVS2020-MilkyWay.exr`)**
   - Source astronomical map: **NASA/Goddard Space Flight Center Scientific Visualization Studio**,
     *Deep Star Maps 2020* (https://svs.gsfc.nasa.gov/4851) — **Public Domain**;
     Gaia DR2 data: **ESA/Gaia/DPAC**.
   - Photometric integrated-starlight calibration (`tools/bake_milky_way.py`, Benn & Ellison 1998
     S10(V) calibration into $\mu\text{cd}/\text{m}^2$ J2000 equatorial plate carrée EXR):
     adapted from `itzMeerkat/Godot-RealisticEnvironments` (MIT License).

2. **Air-Mass Chromatic Star Scintillation (`CloudSkyStars.cginc`)**
   - Relative air-mass formula (Kasten & Young 1989), log-normal scintillation spread
     (Young 1967), and low-horizon atmospheric dispersion RGB channel decorrelation,
     adapted to HLSL from `addons/sky_system/shaders/starfield.gdshader` (MIT License).

3. **Delta-Eddington Forward-Peak Cloud Backdrop Transmission (`CloudSkyClouds.cginc`)**
   - Droplet forward-peak transport transmittance vs. true extinction transmittance
     (`(T_transport - T_true) * sky_behind`, Joseph, Wiscombe & Weinman 1976),
     adapted to HLSL from `addons/sky_system/shaders/compute/cloud_common.glslinc` (MIT License).

---

## MIT License (`itzMeerkat/Godot-RealisticEnvironments`)

Copyright (c) 2026 itzMeerkat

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
