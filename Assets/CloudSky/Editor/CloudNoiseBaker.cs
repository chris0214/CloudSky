using System;
using System.Threading.Tasks;
using UnityEngine;

namespace CloudSky.Editor
{
    public sealed class CloudNoiseTextures
    {
        public Texture3D Shape;
        public Texture3D Detail;
        public Texture2D Weather;
        public Texture2D Profile;
    }

    public static class CloudNoiseBaker
    {
        private const uint ShapeSeed = 0x61C88647u;
        private const uint DetailSeed = 0xB5297A4Du;
        private const uint WeatherSeed = 0x68E31DA4u;

        public static CloudNoiseTextures Bake(
            int baseResolution = 128,
            int detailResolution = 64,
            int weatherResolution = 256)
        {
            ValidateResolution(baseResolution, 4, 256, nameof(baseResolution));
            ValidateResolution(detailResolution, 4, 256, nameof(detailResolution));
            ValidateResolution(weatherResolution, 16, 4096, nameof(weatherResolution));

            NoisePixel[] shape = BuildShape(baseResolution);
            NoisePixel[] detail = BuildDetail(detailResolution);
            NoisePixel[] weather = BuildWeather(weatherResolution);
            var textures = new CloudNoiseTextures();
            try
            {
                textures.Shape = CreateVolume("CloudSky Shape", baseResolution, shape);
                textures.Detail = CreateVolume("CloudSky Detail", detailResolution, detail);
                textures.Weather = new Texture2D(
                    weatherResolution, weatherResolution, TextureFormat.RGBA32, true, true)
                {
                    name = "CloudSky Weather",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 0
                };
                textures.Weather.SetPixels32(ToColors(weather));
                textures.Weather.Apply(true, false);
                textures.Profile = BuildProfile();
                return textures;
            }
            catch
            {
                if (textures.Shape != null)
                    UnityEngine.Object.DestroyImmediate(textures.Shape);
                if (textures.Detail != null)
                    UnityEngine.Object.DestroyImmediate(textures.Detail);
                if (textures.Weather != null)
                    UnityEngine.Object.DestroyImmediate(textures.Weather);
                if (textures.Profile != null)
                    UnityEngine.Object.DestroyImmediate(textures.Profile);
                throw;
            }
        }

        private static NoisePixel[] BuildShape(int resolution)
        {
            var pixels = new NoisePixel[resolution * resolution * resolution];
            float inverseResolution = 1.0f / resolution;
            Parallel.For(0, resolution, z =>
            {
                float pz = (z + 0.5f) * inverseResolution;
                for (int y = 0; y < resolution; ++y)
                {
                    float py = (y + 0.5f) * inverseResolution;
                    for (int x = 0; x < resolution; ++x)
                    {
                        float px = (x + 0.5f) * inverseResolution;
                        float wx = px + (GradientFbm(px, py, pz, 2, 2, ShapeSeed ^ 0xA511E9B3u) - 0.5f) * 0.18f;
                        float wy = py + (GradientFbm(px, py, pz, 2, 2, ShapeSeed ^ 0x63D83595u) - 0.5f) * 0.18f;
                        float wz = pz + (GradientFbm(px, py, pz, 2, 2, ShapeSeed ^ 0xB8D4A7C1u) - 0.5f) * 0.18f;
                        float perlin = GradientFbm(wx, wy, wz, 4, 5, ShapeSeed);
                        float cell4 = Worley(wx, wy, wz, 4, ShapeSeed);
                        float cell8 = Worley(wx, wy, wz, 8, ShapeSeed);
                        float cell16 = Worley(wx, wy, wz, 16, ShapeSeed);
                        float coarse = cell4 * 0.625f + cell8 * 0.25f + cell16 * 0.125f;
                        float compensation = (1.0f - coarse) * 0.8f;
                        float mainShape = Saturate((perlin + compensation) / (1.0f + compensation));
                        int index = x + resolution * (y + resolution * z);
                        pixels[index] = new NoisePixel(mainShape, cell4, cell8, cell16);
                    }
                }
            });
            return pixels;
        }

        private static Texture2D BuildProfile()
        {
            const int resolution = 128;
            var pixels = new Color32[resolution * resolution];
            for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                float coverage = (x + 0.5f) / resolution;
                float height = (y + 0.5f) / resolution;
                float crownStart = 0.08f + 0.20f * coverage;
                float crown = (float)Math.Pow(
                    Saturate((height - crownStart) / (1.0f - crownStart)), 1.6f);
                float floor = SmoothStep(0.0f, 0.055f, height);
                float erosion = 0.22f + 0.78f * SmoothStep(0.04f, 0.48f, height);
                pixels[x + y * resolution] = new Color32(
                    ToByte(1.0f - crown), ToByte(floor), ToByte(erosion), 255);
            }
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true)
            {
                name = "CloudSky Height Profile",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static NoisePixel[] BuildDetail(int resolution)
        {
            var pixels = new NoisePixel[resolution * resolution * resolution];
            float inverseResolution = 1.0f / resolution;
            Parallel.For(0, resolution, z =>
            {
                float pz = (z + 0.5f) * inverseResolution;
                for (int y = 0; y < resolution; ++y)
                {
                    float py = (y + 0.5f) * inverseResolution;
                    for (int x = 0; x < resolution; ++x)
                    {
                        float px = (x + 0.5f) * inverseResolution;
                        float cell2 = Worley(px, py, pz, 2, DetailSeed);
                        float cell4 = Worley(px, py, pz, 4, DetailSeed);
                        float cell8 = Worley(px, py, pz, 8, DetailSeed);
                        float cell16 = Worley(px, py, pz, 16, DetailSeed);
                        int index = x + resolution * (y + resolution * z);
                        pixels[index] = new NoisePixel(
                            cell2 * 0.625f + cell4 * 0.25f + cell8 * 0.125f,
                            cell4 * 0.625f + cell8 * 0.25f + cell16 * 0.125f,
                            cell2,
                            cell8 * 0.66f + cell16 * 0.34f);
                    }
                }
            });
            return pixels;
        }

        private static NoisePixel[] BuildWeather(int resolution)
        {
            var source = new NoisePixel[resolution * resolution];
            float inverseResolution = 1.0f / resolution;
            Parallel.For(0, resolution, y =>
            {
                float v = (y + 0.5f) * inverseResolution;
                for (int x = 0; x < resolution; ++x)
                {
                    float u = (x + 0.5f) * inverseResolution;
                    float warpedU = u + 0.12f * (GradientFbm(u, 0.37f, v, 2, 3, WeatherSeed) - 0.5f);
                    float warpedV = v + 0.12f * (GradientFbm(u, 0.73f, v, 2, 3, WeatherSeed ^ 0x9E3779B9u) - 0.5f);
                    float broad = GradientFbm(warpedU, 0.43f, warpedV, 3, 4, WeatherSeed);
                    float secondary = GradientFbm(warpedU, 0.79f, warpedV, 6, 3, WeatherSeed ^ 0xA511E9B3u);
                    float coverage = SmoothStep(0.35f, 0.67f, broad * 0.9f + secondary * 0.1f);
                    float type = SmoothStep(0.25f, 0.75f, GradientFbm(u, 0.61f, v, 2, 3, WeatherSeed ^ 0x63D83595u));
                    float thickness = 0.25f + 0.75f * SmoothStep(
                        0.25f, 0.75f, GradientFbm(u, 0.19f, v, 3, 3, WeatherSeed ^ 0xB8D4A7C1u));
                    source[x + y * resolution] = new NoisePixel(coverage, type, thickness, coverage);
                }
            });

            // This is a wrapped local coverage bound at mip 0, not a distance field.
            // Automatically averaged higher mip levels do not retain that bound.
            var bounded = new NoisePixel[source.Length];
            Parallel.For(0, resolution, y =>
            {
                for (int x = 0; x < resolution; ++x)
                {
                    float maximum = 0.0f;
                    for (int dy = -2; dy <= 2; ++dy)
                    {
                        int row = Wrap(y + dy, resolution) * resolution;
                        for (int dx = -2; dx <= 2; ++dx)
                            maximum = Math.Max(maximum, source[Wrap(x + dx, resolution) + row].R);
                    }
                    NoisePixel value = source[x + y * resolution];
                    bounded[x + y * resolution] = new NoisePixel(value.R, value.G, value.B, maximum);
                }
            });
            return bounded;
        }

        private static Texture3D CreateVolume(string textureName, int resolution, NoisePixel[] pixels)
        {
            // Unity's Texture3D TextureFormat constructor creates linear data.
            var texture = new Texture3D(resolution, resolution, resolution, TextureFormat.RGBA32, true)
            {
                name = textureName,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 0
            };
            texture.SetPixels32(ToColors(pixels));
            texture.Apply(true, false);
            return texture;
        }

        private static Color32[] ToColors(NoisePixel[] pixels)
        {
            var colors = new Color32[pixels.Length];
            for (int i = 0; i < colors.Length; ++i)
            {
                NoisePixel value = pixels[i];
                colors[i] = new Color32(ToByte(value.R), ToByte(value.G), ToByte(value.B), ToByte(value.A));
            }
            return colors;
        }

        private static float GradientFbm(float x, float y, float z, int frequency, int octaves, uint seed)
        {
            float sum = 0.0f;
            float weight = 1.0f;
            float totalWeight = 0.0f;
            for (int octave = 0; octave < octaves; ++octave)
            {
                sum += Gradient(x * frequency, y * frequency, z * frequency, frequency, seed) * weight;
                totalWeight += weight;
                frequency *= 2;
                weight *= 0.5f;
            }
            return Saturate(0.5f + 0.9f * sum / totalWeight);
        }

        private static float Gradient(float x, float y, float z, int period, uint seed)
        {
            int ix = (int)Math.Floor(x);
            int iy = (int)Math.Floor(y);
            int iz = (int)Math.Floor(z);
            float fx = x - ix;
            float fy = y - iy;
            float fz = z - iz;
            float tx = Fade(fx);
            float ty = Fade(fy);
            float tz = Fade(fz);
            float c000 = GradientDot(Hash(Wrap(ix, period), Wrap(iy, period), Wrap(iz, period), seed), fx, fy, fz);
            float c100 = GradientDot(Hash(Wrap(ix + 1, period), Wrap(iy, period), Wrap(iz, period), seed), fx - 1, fy, fz);
            float c010 = GradientDot(Hash(Wrap(ix, period), Wrap(iy + 1, period), Wrap(iz, period), seed), fx, fy - 1, fz);
            float c110 = GradientDot(Hash(Wrap(ix + 1, period), Wrap(iy + 1, period), Wrap(iz, period), seed), fx - 1, fy - 1, fz);
            float c001 = GradientDot(Hash(Wrap(ix, period), Wrap(iy, period), Wrap(iz + 1, period), seed), fx, fy, fz - 1);
            float c101 = GradientDot(Hash(Wrap(ix + 1, period), Wrap(iy, period), Wrap(iz + 1, period), seed), fx - 1, fy, fz - 1);
            float c011 = GradientDot(Hash(Wrap(ix, period), Wrap(iy + 1, period), Wrap(iz + 1, period), seed), fx, fy - 1, fz - 1);
            float c111 = GradientDot(Hash(Wrap(ix + 1, period), Wrap(iy + 1, period), Wrap(iz + 1, period), seed), fx - 1, fy - 1, fz - 1);
            return Lerp(Lerp(Lerp(c000, c100, tx), Lerp(c010, c110, tx), ty),
                Lerp(Lerp(c001, c101, tx), Lerp(c011, c111, tx), ty), tz);
        }

        private static float Worley(float x, float y, float z, int frequency, uint seed)
        {
            x *= frequency;
            y *= frequency;
            z *= frequency;
            int ix = (int)Math.Floor(x);
            int iy = (int)Math.Floor(y);
            int iz = (int)Math.Floor(z);
            float minimumSquared = float.MaxValue;
            for (int dz = -1; dz <= 1; ++dz)
            {
                for (int dy = -1; dy <= 1; ++dy)
                {
                    for (int dx = -1; dx <= 1; ++dx)
                    {
                        int cx = ix + dx;
                        int cy = iy + dy;
                        int cz = iz + dz;
                        uint hash = Hash(Wrap(cx, frequency), Wrap(cy, frequency), Wrap(cz, frequency), seed);
                        float px = cx + UnitFloat(hash) - x;
                        float py = cy + UnitFloat(Mix(hash ^ 0xA511E9B3u)) - y;
                        float pz = cz + UnitFloat(Mix(hash ^ 0x63D83595u)) - z;
                        float distanceSquared = px * px + py * py + pz * pz;
                        minimumSquared = Math.Min(minimumSquared, distanceSquared);
                    }
                }
            }
            return Saturate(1.0f - (float)Math.Sqrt(minimumSquared) * 0.85f);
        }

        private static float GradientDot(uint hash, float x, float y, float z)
        {
            uint direction = hash & 15u;
            float u = direction < 8u ? x : y;
            float v = direction < 4u ? y : (direction == 12u || direction == 14u ? x : z);
            return (((direction & 1u) == 0u ? u : -u) + ((direction & 2u) == 0u ? v : -v)) * 0.70710678f;
        }

        private static uint Hash(int x, int y, int z, uint seed)
        {
            unchecked
            {
                return Mix(seed ^ (uint)x * 0x8DA6B343u ^ (uint)y * 0xD8163841u ^ (uint)z * 0xCB1AB31Fu);
            }
        }

        private static uint Mix(uint value)
        {
            unchecked
            {
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                return value ^ (value >> 16);
            }
        }

        private static float UnitFloat(uint value) => (value & 0x00FFFFFFu) * (1.0f / 16777216.0f);
        private static float Fade(float t) => t * t * t * (t * (t * 6.0f - 15.0f) + 10.0f);
        private static float Saturate(float value) => Math.Min(1.0f, Math.Max(0.0f, value));
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static int Wrap(int value, int period) => (value % period + period) % period;
        private static byte ToByte(float value) => (byte)(Saturate(value) * 255.0f + 0.5f);

        private static float SmoothStep(float minimum, float maximum, float value)
        {
            float t = Saturate((value - minimum) / (maximum - minimum));
            return t * t * (3.0f - 2.0f * t);
        }

        private static void ValidateResolution(int resolution, int minimum, int maximum, string name)
        {
            if (resolution < minimum || resolution > maximum)
                throw new ArgumentOutOfRangeException(name, $"Resolution must be between {minimum} and {maximum}.");
        }

        private readonly struct NoisePixel
        {
            public readonly float R;
            public readonly float G;
            public readonly float B;
            public readonly float A;

            public NoisePixel(float r, float g, float b, float a)
            {
                R = r;
                G = g;
                B = b;
                A = a;
            }
        }
    }
}
