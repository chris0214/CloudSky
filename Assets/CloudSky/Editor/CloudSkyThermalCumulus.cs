using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    internal static class CloudSkyThermalCumulus
    {
        internal const string ReviewFolder = "Assets/CloudSky/Profiles/OriginalCumulus/ThermalStudy";
        internal const string ProfilePath = ReviewFolder + "/ThermalCumulus.asset";
        internal static readonly Vector3 Center = new Vector3(-420f, 1200f, 3300f);
        private static readonly Vector3 Size = new Vector3(3150f, 1520f, 2100f);
        private const int Resolution = 240;
        private const uint Seed = 93751;

        private static void Open()
        {
            if (AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(ProfilePath) == null)
                CreateProfile();
            CloudSkyAuthoringWindow.OpenCloudReview(ProfilePath, CloudSkyCumulusGroupEditor.Observer,
                CloudSkyCumulusGroupEditor.ReviewRotation);
        }

        internal static CloudSkyProfile CreateProfile()
        {
            var source = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(CloudSkyCumulusGroupEditor.StarterSkyPath);
            if (source == null) throw new InvalidOperationException("Missing the fair-weather reference sky.");
            if (System.IO.File.Exists(ProfilePath)) throw new InvalidOperationException("Study profile already exists.");
            var body = Generate(true);
            CloudSkyBuilder.EnsureFolder(ReviewFolder);
            var profile = source.DuplicateToAsset(ProfilePath);
            AssetDatabase.AddObjectToAsset(body, profile);
            AssetDatabase.AddObjectToAsset(body.DensityTexture, profile);
            Assign(profile, body);
            EditorUtility.SetDirty(body);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        internal static void Assign(CloudSkyProfile profile, CloudSkyCloudBody body)
        {
            profile.CloudBody = body;
            profile.CloudBodyEnabled = true;
            profile.CloudBodyCenter = Center;
            profile.CloudBodyRotation = 0f;
            profile.UdsCloudAssets = null;
        }

        // Each thermal has its own footprint, condensation level and vertical development.
        // Coordinates are metres relative to the volume centre, with wind along +X.
        private static readonly Vector4[] Thermals = {
            new Vector4(-570, 40, 485, 590), new Vector4(-260, 145, 415, 890),
            new Vector4(85, 120, 368, 720), new Vector4(405, 115, 322, 520),
            new Vector4(686, 145, 270, 350), new Vector4(932, 195, 225, 215),
            new Vector4(-410, -263, 305, 450), new Vector4(210, -235, 290, 390),
            new Vector4(-835, 15, 235, 295), new Vector4(535, -75, 188, 235)
        };

        private static float SignedNoise(Vector3 p, uint salt) =>
            2f * CloudSkyCloudBodyGenerator.Noise(p, Seed ^ salt) - 1f;

        private static float Density(Vector3 p, bool detailed)
        {
            if (p.y < -570f || p.y > 700f || Mathf.Abs(p.z) > 840f) return 0f;
            var q = p;
            q.x -= 0.22f * (p.y + 425f);
            if (detailed)
            {
                var t = p / 240f;
                q += new Vector3(SignedNoise(t, 71), SignedNoise(t, 157), SignedNoise(t, 263)) * 85f;
            }
            float surface = -2000f;
            for (int i = 0; i < Thermals.Length; i++)
            {
                var plume = Thermals[i];
                float dx = (q.x - plume.x) / plume.z;
                float dz = (q.z - plume.y) / (plume.z * 0.83f);
                float footprint = 1f - dx * dx - dz * dz;
                if (footprint < -1.2f) continue;
                float baseY = -411f + (i % 4) * 21f + 95f * (1f - Mathf.Clamp01(footprint));
                float cap = baseY + plume.w * Mathf.Sqrt(Mathf.Max(0f, footprint));
                float wall = footprint * plume.z * 0.55f;
                float column = Mathf.Min(wall, Mathf.Min(cap - q.y, (q.y - baseY) * 1.4f));
                surface = Mathf.Max(surface, column);
            }
            if (surface < -154f) return 0f;
            if (!detailed) return Mathf.Clamp01((surface + 8f) / 83f);

            // Rotate the noise axes across octaves and warp them before evaluating erosion.
            // Thin skirts lose mass first, while eddies carve channels through the interior.
            var w = q + new Vector3(SignedNoise(q / 111f, 41), SignedNoise(q / 117f, 53),
                SignedNoise(q / 106f, 67)) * 43f;
            var r = new Vector3(w.z + 0.37f * w.y, w.x - 0.23f * w.z, w.y + 0.41f * w.x);
            float coarse = SignedNoise(w / 247f, 331);
            float fold = SignedNoise(r / 101f, 89);
            float ripple = SignedNoise(w / 42f, 197);
            float fringe = SignedNoise(r / 21f, 101);
            float turbulentSurface = surface + 92f * coarse + 60f * fold + 29f * ripple + 13f * fringe - 23f;
            float shell = Mathf.Clamp01((turbulentSurface + 8f) / 84f);
            float pockets = Mathf.Clamp01(0.46f + 0.66f * coarse + 0.49f * fold + 0.16f * ripple);
            return shell * shell * (0.08f + 1.74f * pockets * pockets);
        }

        internal static CloudSkyCloudBody Generate(bool detailed)
        {
            var n = Resolution;
            var voxels = new ushort[n * n * n];
            var step = Size / n;
            Parallel.For(1, n - 1, z =>
            {
                for (int y = 1; y < n - 1; y++)
                for (int x = 1; x < n - 1; x++)
                {
                    var p = Vector3.Scale(step, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f)) - Size * 0.5f;
                    voxels[x + n * (y + n * z)] = CloudSkyCloudBodyGenerator.ToHalf(Density(p, detailed));
                }
            });
            var tex = new Texture3D(n, n, n, TextureFormat.RHalf, true)
            {
                name = "Thermal density", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            tex.SetPixelData(voxels, 0);
            tex.Apply(true, false);
            var body = ScriptableObject.CreateInstance<CloudSkyCloudBody>();
            body.name = "Thermal cumulus";
            body.DensityTexture = tex;
            body.SizeMeters = Size;
            body.Resolution = n;
            body.Detailed = detailed;
            body.AlgorithmVersion = 1;
            body.ContentHash = CloudSkyCloudBodyGenerator.Hash(tex.GetPixelData<byte>(0).ToArray());
            body.RecipeJson = "{\"model\":\"ThermalCumulus-v1\",\"seed\":" + Seed
                + ",\"detailed\":" + (detailed ? "true" : "false") + "}";
            return body;
        }
    }
}
