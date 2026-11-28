using System;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    // One body replaces the low cloud field; it is not a second transparent cloud layer.
    public static class CloudSkyCloudBodyMaterial
    {
        public const string Keyword = "_CLOUDSKY_CLOUD_BODY";
        public const string AssetTag = "CloudSkyCloudBodyAsset";
        public const string RecipeTag = "CloudSkyCloudBodyRecipe";
        public const string HashTag = "CloudSkyCloudBodyHash";

        [Serializable]
        public sealed class FrozenRecord
        {
            public string RecipeJson;
            public string GeneratedContentHash;
            public string TextureContentHash;
            public string SourceGuid;
            public string Coordinates;
            public string Format;
            public Vector3 SizeMeters;
            public Vector3 CenterMeters;
            public Vector4 YawCosSin;
            public Vector3Int Resolution;
            public int MipCount;
        }

        public static bool IsEnabled(Material material)
        {
            return material != null && material.HasProperty("_CloudBodyEnabled")
                && material.GetFloat("_CloudBodyEnabled") > 0.5f;
        }

        public static void Apply(CloudSkyProfile profile, Material material)
        {
            material.SetFloat("_CloudBodyEnabled", profile.CloudBodyEnabled ? 1f : 0f);
            if (!profile.CloudBodyEnabled)
            {
                material.SetTexture("_CloudBodyTex", null);
                material.SetOverrideTag(AssetTag, "");
                material.SetOverrideTag(RecipeTag, "");
                material.SetOverrideTag(HashTag, "");
                return;
            }
            CloudSkyCloudBody body = profile.CloudBody;
            if (body == null || body.DensityTexture == null)
                throw new InvalidOperationException("Assign a generated cloud body before enabling its preview.");
            Vector3 size = body.SizeMeters;
            RequireFinite(size, "Cloud body size");
            RequireFinite(profile.CloudBodyCenter, "Cloud body center");
            if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 1f
                || !Finite(profile.CloudBodyRotation) || !Finite(profile.CloudBodyDensity))
                throw new ArgumentException("Cloud body dimensions must be positive metres and its transform must be finite.");
            float yaw = Mathf.Repeat(profile.CloudBodyRotation, 360f) * Mathf.Deg2Rad;
            material.SetTexture("_CloudBodyTex", body.DensityTexture);
            material.SetVector("_CloudBodyCenter", profile.CloudBodyCenter);
            material.SetVector("_CloudBodySize", size);
            material.SetVector("_CloudBodyYaw", new Vector4(Mathf.Cos(yaw), Mathf.Sin(yaw), 0f, 0f));
            material.SetFloat("_CloudBodyDensity", Mathf.Clamp(profile.CloudBodyDensity, 0f, 4f));
            material.SetOverrideTag(AssetTag, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(body)));
            material.SetOverrideTag(RecipeTag, body.RecipeJson ?? "");
            material.SetOverrideTag(HashTag, body.ContentHash ?? "");
        }

        public static void Capture(CloudSkyProfile profile, Material material)
        {
            CloudSkyCloudBody body = ResolveCaptureSource(material);
            profile.CloudBodyEnabled = body != null;
            profile.CloudBody = body;
            if (body == null) return;
            profile.CloudBodyCenter = material.GetVector("_CloudBodyCenter");
            Vector4 yaw = material.GetVector("_CloudBodyYaw");
            profile.CloudBodyRotation = Mathf.Atan2(yaw.y, yaw.x) * Mathf.Rad2Deg;
            profile.CloudBodyDensity = material.GetFloat("_CloudBodyDensity");
        }

        public static void ValidateCapture(Material material) { ResolveCaptureSource(material); }

        private static CloudSkyCloudBody ResolveCaptureSource(Material material)
        {
            if (!IsEnabled(material)) return null;
            Validate(material);
            string guid = material.GetTag(AssetTag, false, "");
            var body = AssetDatabase.LoadAssetAtPath<CloudSkyCloudBody>(AssetDatabase.GUIDToAssetPath(guid));
            if (body == null)
                throw new InvalidOperationException("Save the generated cloud body asset before capturing its material into a profile.");
            Vector3 size = material.GetVector("_CloudBodySize");
            if (material.GetTexture("_CloudBodyTex") != body.DensityTexture
                || (size - body.SizeMeters).sqrMagnitude > 0.000001f
                || material.GetTag(RecipeTag, false, "") != (body.RecipeJson ?? "")
                || material.GetTag(HashTag, false, "") != (body.ContentHash ?? ""))
                throw new ArgumentException("The material's cloud body differs from its source asset. Save it as a separate body before capturing.");
            return body;
        }

        public static void Sync(Material material)
        {
            if (!IsEnabled(material))
            {
                material.DisableKeyword(Keyword);
                return;
            }
            Validate(material);
            var texture = (Texture3D)material.GetTexture("_CloudBodyTex");
            material.SetVector("_CloudBodyResolution",
                new Vector4(texture.width, texture.height, texture.depth, texture.mipmapCount - 1));
            material.SetFloat("_CloudBodyTopAltitude", MaximumAltitude(
                material.GetVector("_CloudBodyCenter"), material.GetVector("_CloudBodySize"),
                material.GetVector("_CloudBodyYaw")));
            material.EnableKeyword(Keyword);
        }

        public static void Validate(Material material)
        {
            if (!IsEnabled(material)) return;
            var texture = material.GetTexture("_CloudBodyTex") as Texture3D;
            if (texture == null || texture.width < 8 || texture.height < 8 || texture.depth < 8)
                throw new ArgumentException("A generated cloud body needs a valid three-dimensional density texture.");
            Vector3 size = material.GetVector("_CloudBodySize");
            Vector3 center = material.GetVector("_CloudBodyCenter");
            Vector4 yaw = material.GetVector("_CloudBodyYaw");
            float density = material.GetFloat("_CloudBodyDensity");
            RequireFinite(size, "Cloud body size");
            RequireFinite(center, "Cloud body center");
            if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 1f
                || !Finite(yaw.x) || !Finite(yaw.y)
                || Mathf.Abs(yaw.x * yaw.x + yaw.y * yaw.y - 1f) > 0.001f
                || !Finite(density) || density < 0f || density > 4f)
                throw new ArgumentException("The cloud body's size, rotation or density multiplier is invalid.");
            if (texture.wrapMode != TextureWrapMode.Clamp)
                throw new ArgumentException("A non-periodic cloud body must use Clamp texture addressing.");
        }

        public static float MaximumAltitude(Vector3 center, Vector3 size, Vector4 yaw)
        {
            const double earth = 6360000d;
            double radiusSquared = 0d;
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                double px = center.x + x * size.x * 0.5d * yaw.x + z * size.z * 0.5d * yaw.y;
                double pz = center.z - x * size.x * 0.5d * yaw.y + z * size.z * 0.5d * yaw.x;
                radiusSquared = Math.Max(radiusSquared, px * px + pz * pz);
            }
            double py = earth + center.y + size.y * 0.5d;
            return (float)(Math.Sqrt(py * py + radiusSquared) - earth);
        }

        public static Texture3D FreezeTexture(Material material)
        {
            if (!IsEnabled(material)) return null;
            Sync(material);
            var texture = UnityEngine.Object.Instantiate((Texture3D)material.GetTexture("_CloudBodyTex"));
            texture.name += " Frozen";
            texture.hideFlags = HideFlags.HideAndDontSave;
            material.SetTexture("_CloudBodyTex", texture);
            return texture;
        }

        public static FrozenRecord Describe(Material material)
        {
            if (!IsEnabled(material)) return null;
            Validate(material);
            var texture = (Texture3D)material.GetTexture("_CloudBodyTex");
            string hash;
            using (SHA256 sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(texture.GetPixelData<byte>(0).ToArray()))
                    .Replace("-", "").ToLowerInvariant();
            return new FrozenRecord
            {
                RecipeJson = material.GetTag(RecipeTag, false, ""),
                GeneratedContentHash = material.GetTag(HashTag, false, ""),
                TextureContentHash = hash,
                SourceGuid = material.GetTag(AssetTag, false, ""),
                Coordinates = CloudSkyCloudBody.CoordinateConvention,
                Format = texture.format.ToString(),
                SizeMeters = material.GetVector("_CloudBodySize"),
                CenterMeters = material.GetVector("_CloudBodyCenter"),
                YawCosSin = material.GetVector("_CloudBodyYaw"),
                Resolution = new Vector3Int(texture.width, texture.height, texture.depth),
                MipCount = texture.mipmapCount
            };
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        private static void RequireFinite(Vector3 value, string name)
        {
            if (!Finite(value.x) || !Finite(value.y) || !Finite(value.z))
                throw new ArgumentException(name + " must contain finite coordinates.");
        }
    }
}
