using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    internal static class CloudSkyIceHalos
    {
        internal static readonly float[] Elevations = { 21.8f, 37f };
        internal static readonly string[] Names =
        {
            "22° 日晕", "上凹 Parry 弧", "魏格纳反日弧", "Hastings 反日弧", "偕日弧", "下日弧",
            "上 Tape 弧", "下 Tape 弧", "特里克尔反日弧", "反日弥散弧（短光路）", "反日弥散弧（长光路）"
        };
        internal static readonly string[] DirectionHints =
        {
            "朝日", "朝日", "背日", "背日", "环天", "俯视",
            "朝日", "俯视", "背日", "背日", "背日"
        };
        internal static readonly float[] Gains =
        {
            0.09f, 0.12f, 0.085f, 0.063f, 0.09f, 0.08f, 0.095f, 0.095f, 0.08f, 0.065f, 0.065f
        };
        internal const int Count = 11;
        internal const int All = (1 << Count) - 1;
        internal const float DefaultStrength = 0.55f;
        private const float ElevationTolerance = 0.05f;
        private const int UpperTape = 6;
        private static readonly Texture2DArray[] Atlases = new Texture2DArray[2];
        private static readonly Vector4[] Projections = new Vector4[2];
        private static readonly string[] SettingsProperties = { "_IceHaloSettings0", "_IceHaloSettings1", "_IceHaloSettings2" };

        static CloudSkyIceHalos()
        {
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseAtlases;
        }

        internal static float[] DefaultStrengths()
        {
            var strengths = new float[Count];
            for (int arc = 0; arc < strengths.Length; arc++)
                strengths[arc] = DefaultStrength;
            return strengths;
        }

        internal static float Elevation(Vector3 sun)
        {
            return Mathf.Asin(Mathf.Clamp(sun.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        internal static int RareHeight(float elevation)
        {
            for (int i = 0; i < Elevations.Length; i++)
                if (Mathf.Abs(elevation - Elevations[i]) <= ElevationTolerance)
                    return i;
            return -1;
        }

        internal static bool Available(int arc, int height)
        {
            return arc == 0 || (height >= 0 && (height != 1 || arc != UpperTape));
        }

        internal static void ApplyProfile(Material material, Vector3 sun, int enabled, float[] strengths,
            bool freeElevation = false)
        {
            enabled &= All;
            // Preserve inactive controls when the profile is rebuilt from a material snapshot.
            var settings = new Vector4(0f, 0f, 0f, enabled);
            settings.x = Strength(strengths, 8);
            settings.y = Strength(strengths, 9);
            settings.z = Strength(strengths, 10);
            material.SetVector(SettingsProperties[0], new Vector4(Strength(strengths, 0), Strength(strengths, 1),
                Strength(strengths, 2), Strength(strengths, 3)));
            material.SetVector(SettingsProperties[1], new Vector4(Strength(strengths, 4), Strength(strengths, 5),
                Strength(strengths, 6), Strength(strengths, 7)));
            material.SetVector(SettingsProperties[2], settings);

            float elevation = Elevation(sun);
            int rareHeight = RareHeight(elevation);
            bool freeRotate = false;
            int atlasHeight = rareHeight >= 0 ? rareHeight : 1;
            if (freeElevation && rareHeight < 0 && elevation >= 0f)
            {
                atlasHeight = elevation < 29.4f ? 0 : 1;
                rareHeight = atlasHeight;
                freeRotate = true;
            }
            // The 37 degree atlas contains the full ring. Rotate it to the real sun outside the two rare-arc poses.
            Apply(material, atlasHeight, rareHeight, elevation, enabled, strengths, freeRotate);
        }

        internal static void Capture(Material material, out int enabled, out float[] strengths)
        {
            Capture(material, out enabled, out strengths, out _);
        }

        internal static void Capture(Material material, out int enabled, out float[] strengths, out bool freeElevation)
        {
            enabled = 0;
            strengths = DefaultStrengths();
            freeElevation = material != null && material.HasProperty("_IceHaloRingRotation")
                && material.GetVector("_IceHaloRingRotation").z > 0.5f;
            if (!material.HasProperty(SettingsProperties[2]))
                return;

            for (int group = 0; group < SettingsProperties.Length; group++)
            {
                Vector4 settings = material.GetVector(SettingsProperties[group]);
                int start = group * 4;
                for (int i = 0; i < 4 && start + i < Count; i++)
                    strengths[start + i] = Mathf.Clamp(settings[i], 0f, 2f);
                if (group == 2)
                    enabled = Mathf.RoundToInt(settings.w) & All;
            }
        }

        internal static Texture2DArray Apply(Material material, int atlasHeight, int rareHeight,
            float elevation, int enabled, float[] strengths, bool freeRotateRare = false)
        {
            float Weight(int arc)
            {
                if ((enabled & (1 << arc)) == 0 || !Available(arc, rareHeight) || elevation < 0f)
                    return 0f;
                return Gains[arc] * Strength(strengths, arc);
            }

            var first = new Vector4(Weight(0), Weight(1), Weight(2), Weight(3));
            var rare = new Vector4(Weight(4), Weight(5), Weight(6), Weight(7));
            var diffuse = new Vector4(Weight(8), Weight(9), Weight(10), 0f);
            Texture2DArray atlas = null;
            Vector4 projection = Vector4.zero;
            if (first.sqrMagnitude > 0f || rare.sqrMagnitude > 0f || diffuse.sqrMagnitude > 0f)
            {
                atlas = GetAtlas(atlasHeight);
                projection = Projections[atlasHeight];
            }
            float rotation = (Elevations[atlasHeight] - elevation) * Mathf.Deg2Rad;
            material.SetTexture("_ResearchHaloAtlas", atlas);
            material.SetVector("_ResearchHaloUv", projection);
            material.SetVector("_ResearchHaloGain", first);
            material.SetVector("_ResearchHaloRareGain", rare);
            material.SetVector("_ResearchHaloDiffuseGain", diffuse);
            material.SetVector("_IceHaloRingRotation",
                new Vector4(Mathf.Cos(rotation), Mathf.Sin(rotation), freeRotateRare ? 1f : 0f, 0f));
            return atlas;
        }

        private static float Strength(float[] strengths, int arc)
        {
            if (strengths == null || arc >= strengths.Length || float.IsNaN(strengths[arc]))
                return DefaultStrength;
            return Mathf.Clamp(strengths[arc], 0f, 2f);
        }

        private static Texture2DArray GetAtlas(int height)
        {
            if (Atlases[height] != null)
                return Atlases[height];

            string name = height == 0 ? "21.8" : "37.0";
            string path = "Assets/CloudSky/Editor/IceHaloData/" + name + "-rare-paths.bytes";
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (asset == null)
                throw new InvalidOperationException("Missing ice halo atlas: " + path);

            using (var input = new BinaryReader(new MemoryStream(asset.bytes, false)))
            {
                int size = input.ReadInt32();
                int radius = input.ReadInt32();
                const int layers = 18;
                if (size < 32 || size > 4096 || radius <= 0 || radius >= size / 2
                    || input.BaseStream.Length != 8 + (long)size * size * layers * 6)
                    throw new InvalidDataException("Invalid ice halo atlas: " + path);

                var lookup = new Texture2DArray(size, size, layers, TextureFormat.RGBAHalf, false, true)
                {
                    name = "Ice Halos " + name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
                try
                {
                    var colors = new Color[size * size];
                    for (int arc = 0; arc < layers; arc++)
                    {
                        for (int y = size - 1; y >= 0; y--)
                        for (int x = 0; x < size; x++)
                            colors[y * size + x] = new Color(input.ReadUInt16() / 65535f,
                                input.ReadUInt16() / 65535f, input.ReadUInt16() / 65535f, 1);
                        lookup.SetPixels(colors, arc);
                    }
                    lookup.Apply(false, true);
                }
                catch
                {
                    Object.DestroyImmediate(lookup);
                    throw;
                }
                Projections[height] = new Vector4((float)radius / size, 0.5f + 0.5f / size, 0.5f - 0.5f / size, 1f);
                Atlases[height] = lookup;
                return lookup;
            }
        }

        private static void ReleaseAtlases()
        {
            for (int i = 0; i < Atlases.Length; i++)
            {
                if (Atlases[i] != null)
                    Object.DestroyImmediate(Atlases[i]);
                Atlases[i] = null;
            }
        }
    }
}
