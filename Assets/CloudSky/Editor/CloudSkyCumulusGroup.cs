using System;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    public sealed class CloudSkyCumulusGroup : ScriptableObject
    {
        [Serializable]
        public sealed class Cloud
        {
            public Vector2 Position;
            public Vector2 WidthDepth = new Vector2(900f, 700f);
            [Min(80f)] public float Height = 450f;
            [Range(-250f, 250f)] public float BaseOffset;
            [Range(2, 7)] public int Crowns = 4;
            [Range(0f, 1f)] public float Density = 1f;
        }

        public int Seed = 73021;
        [Min(300f)] public float CloudBase = 780f;
        [Range(0.5f, 1.5f)] public float Footprint = 1f;
        [Range(0.5f, 1.75f)] public float Thickness = 1f;
        [Range(0f, 1f)] public float Billows = 0.84f;
        [Range(0f, 1f)] public float Erosion = 0.76f;
        [Range(10f, 120f)] public float BaseSoftness = 25f;
        [Range(0f, 4f)] public float OpticalDensity = 2.2f;
        [Range(64, 256)] public int Resolution = 224;
        public Cloud[] Clouds =
        {
            new Cloud { Position = new Vector2(-420f, 3300f), WidthDepth = new Vector2(2250f, 1570f), Height = 950f, Crowns = 7 },
            new Cloud { Position = new Vector2(-1430f, 4020f), WidthDepth = new Vector2(1080f, 900f), Height = 560f, Crowns = 4, BaseOffset = -35f },
            new Cloud { Position = new Vector2(1250f, 3650f), WidthDepth = new Vector2(1120f, 850f), Height = 540f, Crowns = 4, BaseOffset = 40f },
            new Cloud { Position = new Vector2(2140f, 4700f), WidthDepth = new Vector2(780f, 640f), Height = 360f, Crowns = 3, Density = 0.84f },
            new Cloud { Position = new Vector2(-2580f, 5300f), WidthDepth = new Vector2(1000f, 720f), Height = 465f, Crowns = 5, BaseOffset = 70f },
            new Cloud { Position = new Vector2(2700f, 6800f), WidthDepth = new Vector2(1320f, 950f), Height = 570f, Crowns = 5, BaseOffset = 90f },
            new Cloud { Position = new Vector2(550f, 7200f), WidthDepth = new Vector2(830f, 690f), Height = 470f, Crowns = 3 },
            new Cloud { Position = new Vector2(-1870f, 7880f), WidthDepth = new Vector2(850f, 550f), Height = 360f, Crowns = 4, Density = 0.85f },
        };

        public Bounds GetBounds() => Layout().bounds;

        public CloudSkyCloudBody Generate(Func<float, bool> cancel = null)
        {
            var (fields, bounds) = Layout();
            string recipe = JsonUtility.ToJson(this);
            float billows = Limit(Billows, 0f, 1f);
            float erosion = Limit(Erosion, 0f, 1f);
            float baseSoftness = Limit(BaseSoftness, 10f, 120f);
            int n = Mathf.Clamp(Resolution, 64, 256);
            var voxels = new ushort[n * n * n];
            Vector3 origin = bounds.min;
            Vector3 step = bounds.size / n;
            for (int batch = 2; batch < n - 2; batch += 6)
            {
                if (cancel != null && cancel(batch / (float)n))
                    throw new OperationCanceledException();
                Parallel.For(batch, Math.Min(n - 2, batch + 6), z =>
                {
                    float pz = origin.z + (z + 0.5f) * step.z;
                    for (int y = 2; y < n - 2; ++y)
                    {
                        float py = origin.y + (y + 0.5f) * step.y;
                        for (int x = 2; x < n - 2; ++x)
                        {
                            var p = new Vector3(origin.x + (x + 0.5f) * step.x, py, pz);
                            float value = 0f;
                            foreach (Field field in fields)
                                if (field.Bounds.Contains(p))
                                    value = Mathf.Max(value, Density(p - field.Origin, field, billows, erosion, baseSoftness));
                            voxels[x + n * (y + n * z)] = CloudSkyCloudBodyGenerator.ToHalf(value);
                        }
                    }
                });
            }

            var body = CreateInstance<CloudSkyCloudBody>();
            try
            {
                body.DensityTexture = new Texture3D(n, n, n, TextureFormat.RHalf, true)
                {
                    name = "Cumulus density",
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                body.DensityTexture.SetPixelData(voxels, 0);
                body.DensityTexture.Apply(true, false);
                body.SizeMeters = bounds.size;
                body.RecipeJson = recipe;
                body.ContentHash = CloudSkyCloudBodyGenerator.Hash(body.DensityTexture.GetPixelData<byte>(0).ToArray());
                body.AlgorithmVersion = 2;
                body.Resolution = n;
                body.Detailed = true;
                return body;
            }
            catch
            {
                if (body.DensityTexture != null) Object.DestroyImmediate(body.DensityTexture);
                Object.DestroyImmediate(body);
                throw;
            }
        }

        private (Field[] fields, Bounds bounds) Layout()
        {
            if (Clouds == null || Clouds.Length < 1 || Clouds.Length > 24)
                throw new ArgumentException("Use 1 to 24 clouds.");
            var fields = new Field[Clouds.Length];
            Bounds bounds = default;
            for (int i = 0; i < fields.Length; ++i)
            {
                Cloud cloud = Clouds[i] ?? throw new ArgumentException("A cloud entry is missing.");
                Vector2 width = new Vector2(
                    Limit(cloud.WidthDepth.x, 150f, 5000f) * Limit(Footprint, 0.5f, 1.5f),
                    Limit(cloud.WidthDepth.y, 150f, 5000f) * Limit(Footprint, 0.5f, 1.5f));
                float height = Limit(cloud.Height, 80f, 3000f) * Limit(Thickness, 0.5f, 1.75f);
                var origin = new Vector3(Limit(cloud.Position.x, -50000f, 50000f),
                    Limit(CloudBase, 300f, 12000f) + Limit(cloud.BaseOffset, -250f, 250f),
                    Limit(cloud.Position.y, -50000f, 50000f));
                int seed = unchecked(Seed + i * 13231);
                var random = new System.Random(seed);
                int count = Mathf.Clamp(cloud.Crowns, 2, 7);
                var lobes = new Lobe[1 + count * 3];
                lobes[0] = new Lobe(new Vector3(0f, height * 0.22f, 0f),
                    new Vector3(width.x * 0.44f, height * 0.34f, width.y * 0.44f));
                for (int c = 0; c < count; ++c)
                {
                    float angle = c * (2.4f + Between(random, -0.20f, 0.20f));
                    float reach = c == 0 ? 0.06f : Between(random, 0.16f, 0.32f);
                    float elevation = c == 0 ? 0.74f : Between(random, 0.24f, 0.63f);
                    float span = Between(random, 0.14f, 0.22f);
                    var center = new Vector3(Mathf.Cos(angle) * reach * width.x,
                        elevation * height, Mathf.Sin(angle) * reach * width.y);
                    var radius = new Vector3(width.x * span, height * Between(random, 0.21f, 0.37f),
                        width.y * span * Between(random, 0.8f, 1.15f));
                    lobes[1 + c * 3] = new Lobe(center, radius);
                    for (int child = 0; child < 2; ++child)
                    {
                        float childAngle = angle + (child == 0 ? -0.65f : 0.78f);
                        float childReach = Between(random, 0.73f, 0.98f);
                        var childOffset = new Vector3(Mathf.Cos(childAngle) * radius.x * childReach,
                            radius.y * Between(random, 0.21f, 0.62f),
                            Mathf.Sin(childAngle) * radius.z * childReach);
                        lobes[2 + c * 3 + child] = new Lobe(center + childOffset,
                            radius * Between(random, 0.36f, 0.60f));
                    }
                }

                var support = new Bounds(origin + lobes[0].Center, lobes[0].Radius * 2f);
                foreach (Lobe lobe in lobes)
                {
                    support.Encapsulate(origin + lobe.Center - lobe.Radius);
                    support.Encapsulate(origin + lobe.Center + lobe.Radius);
                }
                support.Expand(250f);
                fields[i] = new Field
                {
                    Origin = origin, Bounds = support, Lobes = lobes, Height = height,
                    Seed = unchecked((uint)seed), Density = Limit(cloud.Density, 0f, 1f)
                };
                if (i == 0) bounds = support;
                else bounds.Encapsulate(support);
            }
            bounds.Expand(bounds.size * 0.12f);
            return (fields, bounds);
        }

        private static float Density(Vector3 p, Field field, float billows, float erosion, float baseSoftness)
        {
            if (p.y <= -baseSoftness) return 0f;
            float signed = -100000f;
            float blend = Mathf.Clamp(field.Height * 0.024f, 5f, 18f);
            foreach (Lobe lobe in field.Lobes)
            {
                Vector3 delta = Vector3.Scale(p - lobe.Center, lobe.InverseRadius);
                float distance = (1f - delta.magnitude) * lobe.MinRadius;
                float join = Mathf.Max(blend - Mathf.Abs(signed - distance), 0f) / blend;
                signed = Mathf.Max(signed, distance) + join * join * blend * 0.25f;
            }

            float relief = Mathf.Clamp(field.Height * 0.18f, 28f, 118f);
            if (signed < -relief || field.Density <= 0f) return 0f;
            float baseShift = (Noise(new Vector3(p.x, 0f, p.z) / 400f, field.Seed) - 0.5f) * baseSoftness;
            float floor = Smooth(-baseSoftness, baseSoftness, p.y - baseShift);
            float coarse = Noise(p / Mathf.Clamp(field.Height * 0.39f, 80f, 250f), field.Seed);
            float middle = Noise(p / 99f, field.Seed ^ 0x7f4a7c15u);
            signed += billows * relief * ((coarse - 0.56f) * 1.45f + (middle - 0.54f) * 0.89f);
            if (erosion > 0f && signed < 65f)
            {
                float fine = Noise(p / 68f, field.Seed ^ 0x94d049bbu);
                signed -= erosion * (1f - Smooth(14f, 68f, signed)) * (5f + fine * fine * 66f);
            }
            return floor * Smooth(-17f, 35f, signed) * field.Density * (0.60f + 0.40f * coarse);
        }

        private static float Noise(Vector3 p, uint seed) => CloudSkyCloudBodyGenerator.Noise(p, seed);
        private static float Between(System.Random random, float a, float b) =>
            Mathf.Lerp(a, b, (float)random.NextDouble());

        private static float Limit(float value, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException("Cloud controls must be finite.");
            return Mathf.Clamp(value, min, max);
        }

        private static float Smooth(float a, float b, float value)
        {
            float t = Mathf.Clamp01((value - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private sealed class Field
        {
            public Bounds Bounds;
            public Vector3 Origin;
            public Lobe[] Lobes;
            public float Height;
            public float Density;
            public uint Seed;
        }

        private readonly struct Lobe
        {
            public readonly Vector3 Center;
            public readonly Vector3 Radius;
            public readonly Vector3 InverseRadius;
            public readonly float MinRadius;

            public Lobe(Vector3 center, Vector3 radius)
            {
                Center = center;
                Radius = radius;
                InverseRadius = new Vector3(1f / radius.x, 1f / radius.y, 1f / radius.z);
                MinRadius = Mathf.Min(radius.x, Mathf.Min(radius.y, radius.z));
            }
        }
    }
}
