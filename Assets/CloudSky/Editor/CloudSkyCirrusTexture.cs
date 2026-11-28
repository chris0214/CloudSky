using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    public static class CloudSkyCirrusTexture
    {
        public const int DefaultResolution = 2048;

        public static Texture2D Bake(int resolution = DefaultResolution)
        {
            if (resolution < 64 || resolution > 4096)
                throw new ArgumentOutOfRangeException(nameof(resolution),
                    "Cirrus texture resolution must be between 64 and 4096.");

            var pixels = new byte[resolution * resolution];
            float inverseResolution = 1.0f / resolution;
            Parallel.For(0, resolution, y =>
            {
                float v = (y + 0.5f) * inverseResolution;
                for (int x = 0; x < resolution; ++x)
                {
                    float u = (x + 0.5f) * inverseResolution;
                    pixels[x + y * resolution] = (byte)(SampleFiber(u, v) * 255.0f + 0.5f);
                }
            });

            var texture = new Texture2D(resolution, resolution, TextureFormat.R8, true, true)
            {
                name = "CloudSky Cirrus Fibers",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 0
            };
            try
            {
                texture.SetPixelData(pixels, 0);
                texture.Apply(true, false);
                return texture;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw;
            }
        }

        // Matches the shader's unfiltered fallback. All component periods fit exactly one UV tile.
        public static float SampleFiber(float u, float v)
        {
            FieldSample bend = Noise(u * 3.0f + 0.37f, v * 3.0f + 1.71f, 3, 3);
            float qx = u + bend.Dy * 0.055f;
            float qy = v - bend.Dx * 0.055f;
            float coarse = Noise(qx * 3.0f + 1.37f, qy * 13.0f + 2.71f, 3, 13).Value;
            float fibers = Noise(qx * 7.0f + 2.13f, qy * 59.0f + 5.19f, 7, 59).Value;
            float fine = Noise(qx * 13.0f + 7.31f, qy * 127.0f + 11.73f, 13, 127).Value;
            return Saturate(coarse * 0.48f + fibers * 0.38f + fine * 0.14f);
        }

#if CLOUDSKY_DEV_TOOLS
        [MenuItem("Tools/CloudSky/Create Cirrus Fiber Texture")]
#endif
        private static void CreateTextureAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create cirrus fiber texture",
                "CirrusFibers", "asset", "Save the optional periodic cirrus density texture.");
            if (string.IsNullOrEmpty(path))
                return;
            Texture2D texture = Bake();
            try
            {
                AssetDatabase.CreateAsset(texture, path);
                AssetDatabase.SaveAssets();
                Selection.activeObject = texture;
            }
            catch
            {
                if (!AssetDatabase.Contains(texture))
                    UnityEngine.Object.DestroyImmediate(texture);
                throw;
            }
        }

        private static FieldSample Noise(float x, float y, int periodX, int periodY)
        {
            int ix = (int)Math.Floor(x);
            int iy = (int)Math.Floor(y);
            float fx = x - ix;
            float fy = y - iy;
            float tx = Fade(fx);
            float ty = Fade(fy);
            float dx = 30.0f * fx * fx * (fx - 1.0f) * (fx - 1.0f);
            float dy = 30.0f * fy * fy * (fy - 1.0f) * (fy - 1.0f);
            float a = Random(ix, iy, periodX, periodY);
            float b = Random(ix + 1, iy, periodX, periodY);
            float c = Random(ix, iy + 1, periodX, periodY);
            float d = Random(ix + 1, iy + 1, periodX, periodY);
            float cross = a - b - c + d;
            return new FieldSample(
                a + (b - a) * tx + (c - a) * ty + cross * tx * ty,
                dx * (b - a + cross * ty),
                dy * (c - a + cross * tx));
        }

        private static float Random(int x, int y, int periodX, int periodY)
        {
            unchecked
            {
                uint value = 0xA24BAED5u ^ (uint)Wrap(x, periodX) * 0x8DA6B343u
                                         ^ (uint)Wrap(y, periodY) * 0xD8163841u;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return (value & 0x00FFFFFFu) * (1.0f / 16777216.0f);
            }
        }

        private static int Wrap(int value, int period) => (value % period + period) % period;
        private static float Fade(float t) => t * t * t * (t * (t * 6.0f - 15.0f) + 10.0f);
        private static float Saturate(float value) => Math.Min(1.0f, Math.Max(0.0f, value));

        private readonly struct FieldSample
        {
            public readonly float Value;
            public readonly float Dx;
            public readonly float Dy;

            public FieldSample(float value, float dx, float dy)
            {
                Value = value;
                Dx = dx;
                Dy = dy;
            }
        }
    }
}
