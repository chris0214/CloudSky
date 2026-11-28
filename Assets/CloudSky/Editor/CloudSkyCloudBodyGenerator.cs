using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace CloudSky.Editor
{
    public static class CloudSkyCloudBodyGenerator
    {
        public const int AlgorithmVersion = 2;

        private struct Plume
        {
            public Vector3 Root;
            public Vector3 Tip;
            public Vector2 RootRadius;
            public Vector2 TipRadius;
            public Vector2 Bend;
            public float BottomCap;
            public float TopCap;
            public float Bulge;
        }

        private struct Lobe
        {
            public Vector3 Center;
            public Vector3 Radius;
        }

        private sealed class Structure
        {
            public Plume[] Connections;
            public Lobe[] Lobes;
        }

        private struct RandomStream
        {
            private uint state;

            public RandomStream(int seed)
            {
                state = unchecked((uint)seed) ^ 0x9e3779b9u;
                if (state == 0u) state = 0xa341316cu;
            }

            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0x00ffffffu) / 16777216f;
            }

            public float Between(float a, float b)
            {
                return a + (b - a) * Next();
            }
        }

        public static CloudSkyCloudBody Generate(CloudSkyCloudBodyRecipe recipe,
            int resolution = 128, bool detailed = true,
            Func<float, bool> cancelRequested = null)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            if (resolution < 16 || resolution > 256)
                throw new ArgumentOutOfRangeException(nameof(resolution), "Use 16 to 256 voxels per axis.");

            CloudSkyCloudBodyRecipe frozen = Sanitize(recipe);
            Structure structure = BuildSkeleton(frozen);
            var values = new ushort[resolution * resolution * resolution];
            float inverseResolution = 1f / resolution;
            uint noiseSeed = unchecked((uint)frozen.Seed) ^ 0x68e31da4u;
            const int slicesPerBatch = 4;

            // Sample voxel centers. X varies fastest, followed by Y, then Z.
            for (int batch = 0; batch < resolution; batch += slicesPerBatch)
            {
                CheckCancellation(cancelRequested, batch / (float)resolution);
                int end = Math.Min(batch + slicesPerBatch, resolution);
                Parallel.For(batch, end, z =>
                {
                    float pz = (z + 0.5f) * inverseResolution;
                    for (int y = 0; y < resolution; ++y)
                    {
                        float py = (y + 0.5f) * inverseResolution;
                        for (int x = 0; x < resolution; ++x)
                        {
                            if (x < 2 || y < 2 || z < 2
                                || x >= resolution - 2 || y >= resolution - 2 || z >= resolution - 2)
                                continue;
                            var position = new Vector3((x + 0.5f) * inverseResolution, py, pz);
                            float density = Evaluate(position, frozen, structure, noiseSeed, detailed);
                            values[x + resolution * (y + resolution * z)] = ToHalf(density);
                        }
                    }
                });
            }
            CheckCancellation(cancelRequested, 1f);

            Texture3D texture = null;
            CloudSkyCloudBody body = null;
            try
            {
                texture = new Texture3D(resolution, resolution, resolution, TextureFormat.RHalf, true)
                {
                    name = "CloudSky " + frozen.Kind + " Density",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 0
                };
                texture.SetPixelData(values, 0);
                texture.Apply(true, false);
                body = ScriptableObject.CreateInstance<CloudSkyCloudBody>();
                body.name = "CloudSky " + frozen.Kind + " Body";
                body.DensityTexture = texture;
                body.SizeMeters = frozen.SizeMeters;
                body.RecipeJson = JsonUtility.ToJson(frozen);
                body.ContentHash = Hash(texture.GetPixelData<byte>(0).ToArray());
                body.AlgorithmVersion = AlgorithmVersion;
                body.Resolution = resolution;
                body.Detailed = detailed;
                return body;
            }
            catch
            {
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
                if (body != null) UnityEngine.Object.DestroyImmediate(body);
                throw;
            }
        }

        private static CloudSkyCloudBodyRecipe Sanitize(CloudSkyCloudBodyRecipe source)
        {
            if (source.Kind != CloudSkyCloudBodyKind.Cumulus
                && source.Kind != CloudSkyCloudBodyKind.Cumulonimbus)
                throw new ArgumentOutOfRangeException(nameof(source.Kind));
            Vector3 size = source.SizeMeters;
            if (!Finite(size.x) || !Finite(size.y) || !Finite(size.z)
                || size.x < 100f || size.y < 100f || size.z < 100f
                || size.x > 1000000f || size.y > 1000000f || size.z > 1000000f)
                throw new ArgumentException("Cloud body dimensions must be finite meters between 100 and 1000000.");
            return new CloudSkyCloudBodyRecipe
            {
                Kind = source.Kind,
                Seed = source.Seed,
                SizeMeters = size,
                Development = Unit(source.Development),
                Branching = Unit(source.Branching),
                CrownVariation = Unit(source.CrownVariation),
                WindShear = Unit(source.WindShear),
                AnvilExpansion = Unit(source.AnvilExpansion),
                BaseFlattening = Unit(source.BaseFlattening),
                MediumStrength = Unit(source.MediumStrength),
                EdgeStrength = Unit(source.EdgeStrength),
                Density = Unit(source.Density)
            };
        }

        private static Structure BuildSkeleton(CloudSkyCloudBodyRecipe recipe)
        {
            var random = new RandomStream(recipe.Seed);
            var connections = new List<Plume>();
            var lobes = new List<Lobe>();
            bool storm = recipe.Kind == CloudSkyCloudBodyKind.Cumulonimbus;
            float shear = recipe.WindShear * (storm ? 0.16f : 0.1f);
            float[] offsetX = { -0.02f, -0.17f, 0.16f, 0.035f, -0.11f };
            float[] offsetZ = { 0.01f, -0.055f, 0.065f, -0.16f, 0.16f };
            int towerCount = offsetX.Length;
            for (int tower = 0; tower < towerCount; ++tower)
            {
                bool principal = tower == 0;
                float ox = offsetX[tower] + random.Between(-0.025f, 0.025f);
                float oz = offsetZ[tower] + random.Between(-0.025f, 0.025f);
                float top = principal
                    ? (storm ? 0.65f + recipe.Development * 0.095f : 0.49f + recipe.Development * 0.16f)
                    : random.Between(storm ? 0.48f : 0.34f, storm ? 0.7f : 0.56f)
                        * Mathf.Lerp(0.8f, 1f, recipe.Development);
                float radius = principal ? 0.117f : random.Between(0.078f, 0.115f);
                var plume = new Plume
                {
                    Root = new Vector3(0.47f + ox * 0.7f, 0.225f, 0.49f + oz * 0.7f),
                    Tip = new Vector3(0.47f + ox + shear * (top - 0.18f),
                        top, 0.49f + oz + random.Between(-0.025f, 0.025f)),
                    RootRadius = new Vector2(radius * 0.62f, radius * 0.63f),
                    TipRadius = new Vector2(radius * 0.58f, radius * 0.62f),
                    Bend = new Vector2(random.Between(-0.035f, 0.035f), random.Between(-0.04f, 0.04f)),
                    BottomCap = radius * 0.6f,
                    TopCap = radius * 0.55f,
                    Bulge = 0.1f
                };
                connections.Add(plume);

                // Shared growth paths connect unequal crowns; the thin path itself is not the silhouette.
                int crownCount = principal ? 5 : 3;
                for (int crown = 0; crown < crownCount; ++crown)
                {
                    float along = crown / (float)(crownCount - 1);
                    Vector3 center = PlumeCenter(plume, along);
                    float growth = Mathf.Lerp(1f, random.Between(0.76f, 1.3f), recipe.CrownVariation);
                    float r = radius * growth * Mathf.Lerp(1.22f, 1f, along);
                    var lobe = ContainedLobe(new Lobe
                    {
                        Center = center,
                        Radius = new Vector3(r * random.Between(0.84f, 1.16f),
                            r * random.Between(0.82f, 1.13f), r * random.Between(0.82f, 1.17f))
                    });
                    lobes.Add(lobe);
                    int shoulders = recipe.Branching > 0.4f ? 3 : 1;
                    for (int shoulder = 0; shoulder < shoulders; ++shoulder)
                    {
                        float angle = random.Between(0f, Mathf.PI * 2f);
                        Vector3 direction = new Vector3(Mathf.Cos(angle),
                            random.Between(-0.2f, 0.6f), Mathf.Sin(angle));
                        Vector3 childCenter = lobe.Center + Vector3.Scale(lobe.Radius, direction) * 0.88f;
                        float ratio = random.Between(0.39f, 0.63f);
                        Vector3 childRadius = lobe.Radius * ratio;
                        childRadius.y *= random.Between(0.75f, 1.2f);
                        Lobe child = ContainedLobe(new Lobe { Center = childCenter, Radius = childRadius });
                        lobes.Add(child);
                        if (shoulder == 0 && crown > 0)
                        {
                            Vector3 tipCenter = child.Center + Vector3.Scale(childRadius,
                                new Vector3(direction.x, 0.5f, direction.z)) * 0.85f;
                            lobes.Add(ContainedLobe(new Lobe { Center = tipCenter, Radius = childRadius * 0.48f }));
                        }
                    }
                }
            }
            return new Structure { Connections = connections.ToArray(), Lobes = lobes.ToArray() };
        }

        private static float Evaluate(Vector3 p, CloudSkyCloudBodyRecipe recipe,
            Structure structure, uint seed, bool detailed)
        {
            float field = -1f;
            for (int i = 0; i < structure.Connections.Length; ++i)
                field = SmoothMaximum(field, PlumeField(p, structure.Connections[i]), 0.009f);
            for (int i = 0; i < structure.Lobes.Length; ++i)
                field = SmoothMaximum(field, LobeField(p, structure.Lobes[i]), 0.006f);
            if (recipe.Kind == CloudSkyCloudBodyKind.Cumulonimbus)
                field = SmoothMaximum(field, AnvilField(p, recipe, seed), 0.018f);
            if (field < -0.045f) return 0f;

            float bodyHeight = Smooth(0.18f, 0.72f, p.y);
            if (detailed)
            {
                Vector3 q = p + new Vector3(
                    Noise(p * 4.7f, seed ^ 0x63d83595u) - 0.5f,
                    Noise(p * 4.1f, seed ^ 0xb8d4a7c1u) - 0.5f,
                    Noise(p * 4.4f, seed ^ 0xa511e9b3u) - 0.5f) * 0.045f;
                float medium = Noise(q * 10f, seed);
                float medium2 = Noise(q * 19f, seed ^ 0xc2b2ae35u);
                float recess = 1f - Smooth(0.3f, 0.61f, medium);
                float billow = Smooth(0.48f, 0.78f, medium2);
                float anvilProtection = recipe.Kind == CloudSkyCloudBodyKind.Cumulonimbus
                    ? Mathf.Lerp(1f, 0.42f, Smooth(0.69f, 0.77f, p.y)) : 1f;
                field += recipe.MediumStrength * (billow * 0.013f - recess * 0.03f)
                    * Mathf.Lerp(0.7f, 1f, bodyHeight) * anvilProtection;
                float fine = Noise(q * 36f, seed ^ 0x27d4eb2fu);
                field -= recipe.EdgeStrength * (0.55f * medium2 + 0.45f * fine)
                    * 0.008f * Mathf.Lerp(0.5f, 1f, bodyHeight) * anvilProtection;
            }

            float bottomVariation = (Noise(new Vector3(p.x * 8f, 0.7f, p.z * 8f), seed) - 0.5f)
                * (0.035f - recipe.BaseFlattening * 0.025f);
            float bottom = Smooth(0.12f + bottomVariation, 0.145f + bottomVariation, p.y);
            float padding = Smooth(0.025f, 0.06f, p.x) * (1f - Smooth(0.94f, 0.975f, p.x))
                * Smooth(0.025f, 0.06f, p.y) * (1f - Smooth(0.94f, 0.975f, p.y))
                * Smooth(0.025f, 0.06f, p.z) * (1f - Smooth(0.94f, 0.975f, p.z));
            float interior = 0.78f + 0.22f * Noise(p * 6f, seed ^ 0x165667b1u);
            return Mathf.Clamp01(Smooth(-0.002f, 0.017f, field) * bottom * padding
                * recipe.Density * interior);
        }

        private static Vector3 PlumeCenter(Plume plume, float along)
        {
            Vector3 center = Vector3.Lerp(plume.Root, plume.Tip, along);
            float bend = Mathf.Sin(along * Mathf.PI);
            center.x += plume.Bend.x * bend;
            center.z += plume.Bend.y * bend;
            return center;
        }

        private static Lobe ContainedLobe(Lobe lobe)
        {
            lobe.Center.x = Mathf.Clamp(lobe.Center.x, 0.075f + lobe.Radius.x, 0.925f - lobe.Radius.x);
            lobe.Center.y = Mathf.Clamp(lobe.Center.y, 0.075f + lobe.Radius.y, 0.925f - lobe.Radius.y);
            lobe.Center.z = Mathf.Clamp(lobe.Center.z, 0.075f + lobe.Radius.z, 0.925f - lobe.Radius.z);
            return lobe;
        }

        private static float LobeField(Vector3 p, Lobe lobe)
        {
            Vector3 delta = p - lobe.Center;
            float dx = delta.x / lobe.Radius.x;
            float dy = delta.y / lobe.Radius.y;
            float dz = delta.z / lobe.Radius.z;
            return (1f - Mathf.Sqrt(dx * dx + dy * dy + dz * dz))
                * Mathf.Min(lobe.Radius.x, Mathf.Min(lobe.Radius.y, lobe.Radius.z));
        }

        private static float PlumeField(Vector3 p, Plume plume)
        {
            float t = (p.y - plume.Root.y) / Mathf.Max(plume.Tip.y - plume.Root.y, 0.02f);
            float along = Mathf.Clamp01(t);
            float easing = along * along * (3f - 2f * along);
            Vector3 center = PlumeCenter(plume, along);
            float bend = Mathf.Sin(along * Mathf.PI);
            Vector2 radius = Vector2.Lerp(plume.RootRadius, plume.TipRadius, easing)
                * (1f + plume.Bulge * bend);
            float dx = (p.x - center.x) / radius.x;
            float dz = (p.z - center.z) / radius.y;
            float dy = t < 0f ? (p.y - plume.Root.y) / plume.BottomCap
                : t > 1f ? (p.y - plume.Tip.y) / plume.TopCap : 0f;
            float radiusScale = Mathf.Min(radius.x, radius.y);
            if (t < 0f) radiusScale = Mathf.Min(radiusScale, plume.BottomCap);
            if (t > 1f) radiusScale = Mathf.Min(radiusScale, plume.TopCap);
            return (1f - Mathf.Sqrt(dx * dx + dz * dz + dy * dy)) * radiusScale;
        }

        private static float AnvilField(Vector3 p, CloudSkyCloudBodyRecipe recipe, uint seed)
        {
            float start = 0.16f;
            float end = 0.69f + recipe.AnvilExpansion * 0.2f;
            float t = Mathf.Clamp01((p.x - start) / (end - start));
            float centerZ = 0.5f + 0.025f * Mathf.Sin(t * 5f)
                + 0.015f * Mathf.Sin(t * 12f + 0.6f);
            float width = (0.13f + recipe.AnvilExpansion * 0.17f * Smooth(0.02f, 0.6f, t))
                * Mathf.Lerp(1f, 0.82f, Smooth(0.76f, 1f, t));
            width *= 0.9f + 0.16f * Noise(new Vector3(t * 12f, 0.4f, 0.7f), seed ^ 0x9e3779b9u);
            float centerY = 0.735f + recipe.Development * 0.025f + t * 0.025f
                + 0.008f * Mathf.Sin(t * 8f);
            float thickness = Mathf.Lerp(0.061f, 0.034f, t)
                * (0.9f + 0.16f * Mathf.Sin(t * 6f + 0.5f));
            float dx = p.x < start ? (p.x - start) / 0.045f
                : p.x > end ? (p.x - end) / 0.045f : 0f;
            float dz = (p.z - centerZ) / Mathf.Max(width, 0.025f);
            float dy = (p.y - centerY) / thickness;
            return (1f - Mathf.Sqrt(dx * dx + dz * dz + dy * dy)) * thickness;
        }

        private static float SmoothMaximum(float a, float b, float width)
        {
            float h = Mathf.Clamp01(0.5f + (a - b) * 0.5f / width);
            return Mathf.Lerp(b, a, h) + width * h * (1f - h);
        }

        private static float Smooth(float a, float b, float value)
        {
            float t = Mathf.Clamp01((value - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        internal static float Noise(Vector3 p, uint seed)
        {
            int x = Mathf.FloorToInt(p.x);
            int y = Mathf.FloorToInt(p.y);
            int z = Mathf.FloorToInt(p.z);
            float fx = p.x - x;
            float fy = p.y - y;
            float fz = p.z - z;
            fx = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            fy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            fz = fz * fz * fz * (fz * (fz * 6f - 15f) + 10f);
            float a = Mathf.Lerp(HashNoise(x, y, z, seed), HashNoise(x + 1, y, z, seed), fx);
            float b = Mathf.Lerp(HashNoise(x, y + 1, z, seed), HashNoise(x + 1, y + 1, z, seed), fx);
            float c = Mathf.Lerp(HashNoise(x, y, z + 1, seed), HashNoise(x + 1, y, z + 1, seed), fx);
            float d = Mathf.Lerp(HashNoise(x, y + 1, z + 1, seed), HashNoise(x + 1, y + 1, z + 1, seed), fx);
            return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
        }

        private static float HashNoise(int x, int y, int z, uint seed)
        {
            uint hash;
            unchecked
            {
                hash = (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)z * 0xcb1ab31fu ^ seed;
                hash ^= hash >> 16;
                hash *= 0x7feb352du;
                hash ^= hash >> 15;
                hash *= 0x846ca68bu;
                hash ^= hash >> 16;
            }
            return (hash & 0x00ffffffu) / 16777215f;
        }

        internal static ushort ToHalf(float value)
        {
            if (value <= 0f) return 0;
            int exponent = 0;
            while (value < 1f && exponent > -24)
            {
                value *= 2f;
                --exponent;
            }
            if (exponent < -14)
                return (ushort)Mathf.Clamp(Mathf.RoundToInt(value * Mathf.Pow(2f, exponent + 24)), 0, 1024);
            int fraction = Mathf.RoundToInt((value - 1f) * 1024f);
            if (fraction == 1024)
            {
                fraction = 0;
                ++exponent;
            }
            return (ushort)(((exponent + 15) << 10) | fraction);
        }

        internal static string Hash(byte[] bytes)
        {
            using (SHA256 algorithm = SHA256.Create())
            {
                byte[] hash = algorithm.ComputeHash(bytes);
                var text = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; ++i) text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }

        private static void CheckCancellation(Func<float, bool> callback, float progress)
        {
            if (callback != null && callback(progress))
                throw new OperationCanceledException("Cloud body generation cancelled.");
        }

        private static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float Unit(float value)
        {
            if (!Finite(value)) throw new ArgumentException("Cloud body parameters must be finite.");
            return Mathf.Clamp01(value);
        }
    }
}
