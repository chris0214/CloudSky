using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    [Serializable]
    public sealed class CloudSkyReferenceSettings
    {
        public Vector4 Coverage = new Vector4(0f, .75f, .75f, 0f);
        public Vector4 CoverageVariation = new Vector4(.5f, .5f, .5f, 0f);
        public Vector4 HeightVariation = Vector4.one * .5f;
        public Vector3 DensityHeight = new Vector3(.001f, .05f, .1f);
        public Vector4 ShapeWeights = new Vector4(.5f, .625f, .25f, .125f);
        public Vector3 DetailWeights = new Vector3(.625f, .25f, .125f);
        public float MapScale = 50000f;
        public float VariationScale = 50000f;
        public float TurbulenceScale = 4000f;
        public Vector2 MapOffset;
        [Range(0f, 1f)] public float Anvil;
        [Range(0f, 1f)] public float Turbulence = .25f;
        [Range(0f, .5f)] public float WindSkew;
        [Range(0f, 1f)] public float DetailStrength = 1f;
        [Range(0f, 3f)] public float StormBodyStrength;
        [Range(.45f, 1f)] public float StormBodyHeight = .9f;
        [Range(.15f, 1f)] public float StormBodyWidth = .55f;
        [Range(0f, .75f)] public float StormCrownBase;
        public Vector2 StormBodyCenter = new Vector2(30000f, 24000f);
        public Vector2 StormBodyRadius = new Vector2(7500f, 6000f);
        [Range(0f, 1f)] public float StructureStrength;
        public float StructureScale = 1800f;
        [Range(0f, 1f)] public float FineStrength;
        public float FineScale = 180f;
        [Range(0f, 1f)] public float VolumeStrength;
        [Range(0f, .35f)] public float BaseRelief;
        public float LobeScale = 2400f;
        [Range(0f, 1f)] public float StormLocalization;
        public Vector4 FairWeatherLayer = new Vector4(0f, 1600f, 5000f, 1.61f);
        public Vector3 FairWeatherScales = new Vector3(7000f, 450f, 15000f);
        public Vector3 BackgroundLayers = Vector3.one * .5f;
        [Range(0f, 10f)] public float BackgroundIntensity = 1f;
        [Range(.1f, 6f)] public float BackgroundContrast = 3f;
        [Range(0f, 360f)] public float BackgroundRotation;
        public Vector3 BackgroundScale = Vector3.one;
        public Vector3 BackgroundLayerRotation;
        public Vector3 BackgroundCoverage = Vector3.one;
        public Vector3 BackgroundAngularSpeed;
        [Range(0f, 1f)] public float BackgroundSoftness;
        [Range(0f, 8f)] public float BackgroundOpticalDepth;

        public CloudSkyReferenceSettings Copy()
        {
            return JsonUtility.FromJson<CloudSkyReferenceSettings>(JsonUtility.ToJson(this));
        }
    }

    [Serializable]
    public sealed class CloudSkyReferencePreset
    {
        public string Name;
        public CloudSkyReferenceSettings Settings = new CloudSkyReferenceSettings();
    }

    // Owns immutable imported source pixels. Per-profile edits live in ReferenceSettings.
    public sealed class CloudSkyReferenceClouds : ScriptableObject
    {
        public const string Keyword = "_CLOUDSKY_REFERENCE_CLOUDS";
        public const string ArtKeyword = "_CLOUDSKY_REFERENCE_ART";
        public const string AssetTag = "CloudSkyReferenceSource";
        public const string CompositionRoot = "Assets/CloudSky/Profiles/CloudCompositionsRefined";
        public const string FairWeatherSource = "Assets/CloudSky/Profiles/Templates/FairWeatherCumulus.asset";
        public static readonly string[] CompositionNames = {
            "晴天疏积云", "成片厚积云", "局地积雨云", "连续阴云"
        };
        public static readonly string[] CompositionAssets = {
            "FairWeather", "BillowingBank", "LocalThunderhead", "Overcast"
        };
        public Texture2D CloudMap, CoverageVariation, TurbulenceMap, HeightLayers, HeightParameters;
        public Texture3D ShapeNoise, DetailNoise;
        public Texture2D BackgroundMap;
        public string SourceReceipt;
        public CloudSkyReferencePreset[] Presets = Array.Empty<CloudSkyReferencePreset>();

        public bool IsComplete => CloudMap != null && CoverageVariation != null && TurbulenceMap != null
            && HeightLayers != null && HeightParameters != null && ShapeNoise != null && DetailNoise != null;

        public static bool IsEnabled(Material material)
        {
            return material != null && material.HasProperty("_ReferenceCloudsEnabled")
                && material.GetFloat("_ReferenceCloudsEnabled") > .5f
                && material.GetTexture("_ReferenceCloudMap") != null
                && material.GetTexture("_ReferenceHeightLayers") != null
                && material.GetTexture("_ReferenceHeightParameters") != null
                && material.GetTexture("_ReferenceShapeTex") != null
                && material.GetTexture("_ReferenceDetailTex") != null;
        }

        public static bool HasLowClouds(Material material)
        {
            int mask = material.HasProperty("_CloudShapeMask")
                ? Mathf.RoundToInt(material.GetFloat("_CloudShapeMask")) : -1;
            if (CloudSkyUdsClouds.IsEnabled(material))
            {
                Vector4 udsShape = material.GetVector("_UdsShape");
                Vector4 udsForm = material.GetVector("_UdsFormation");
                float dayCutoff = udsForm.w > 0.5f ? -0.199f : 0.00001f;
                bool hasPaint = material.HasProperty("_NnkDetailExtra") && material.GetVector("_NnkDetailExtra").w > 0.5f;
                bool hasDay = (udsShape.x > dayCutoff || hasPaint) && udsForm.z > 0f;
                bool hasStorm = material.HasProperty("_NnkCbGeo") && material.GetVector("_NnkCbGeo").x > 0.002f && udsForm.z > 0f;
                if (hasDay || hasStorm)
                    return true;
                if (mask <= 0 || (mask & CloudSkyProfile.ProceduralCloudMask) == 0)
                    return false;
            }
            if (material.GetFloat("_Coverage") <= 0f) return false;
            if (!IsEnabled(material)) return mask != 0;
            Vector4 coverage = material.GetVector("_ReferenceCoverage");
            return Mathf.Max(Mathf.Max(coverage.x, coverage.y), Mathf.Max(coverage.z, coverage.w)) > 0f
                || material.GetVector("_ReferenceFairWeather").x > 0f;
        }

        public static bool HasBackground(Material material)
        {
            if (material == null || material.GetFloat("_ReferenceBackgroundEnabled") <= .5f
                || material.GetTexture("_ReferenceBackgroundTex") == null)
                return false;
            Vector4 layers = material.GetVector("_ReferenceBackgroundLayers");
            return (layers.w > 0f || material.GetVector("_ReferenceBackgroundOptics").y > 0f)
                && Mathf.Max(layers.x, Mathf.Max(layers.y, layers.z)) > 0f;
        }

        public static void Apply(CloudSkyProfile profile, Material material)
        {
            bool enabled = profile.ReferenceCloudsEnabled && profile.ReferenceCloudAssets != null
                && profile.ReferenceCloudAssets.IsComplete && !profile.CloudBodyEnabled
                && profile.EffectiveCloudShape != CloudSkyCloudShape.UdsNative;
            material.SetFloat("_ReferenceCloudsEnabled", enabled ? 1f : 0f);
            material.SetFloat("_ReferenceBackgroundEnabled", profile.ReferenceCloudAssets != null
                && profile.ReferenceBackgroundClouds
                && profile.ReferenceCloudAssets.BackgroundMap != null ? 1f : 0f);
            CloudSkyReferenceClouds assets = profile.ReferenceCloudAssets;
            var s = profile.ReferenceSettings ?? new CloudSkyReferenceSettings();
            bool composition = s.BackgroundScale != Vector3.one || s.BackgroundCoverage != Vector3.one
                || s.BackgroundLayerRotation != Vector3.zero || s.BackgroundAngularSpeed != Vector3.zero
                || s.BackgroundSoftness > 0f || s.BackgroundOpticalDepth > 0f;
            if (composition) material.EnableKeyword("_CLOUDSKY_SC_COMPOSITION");
            else material.DisableKeyword("_CLOUDSKY_SC_COMPOSITION");
            if (assets != null && profile.ReferenceBackgroundClouds)
            {
                material.SetTexture("_ReferenceBackgroundTex", assets.BackgroundMap);
                Vector3 background = s.BackgroundLayers;
                material.SetVector("_ReferenceBackgroundLayers", new Vector4(Mathf.Clamp01(background.x),
                    Mathf.Clamp01(background.y), Mathf.Clamp01(background.z), Mathf.Clamp(s.BackgroundIntensity, 0f, 10f)));
                material.SetFloat("_ReferenceBackgroundContrast", Mathf.Clamp(s.BackgroundContrast, .1f, 6f));
                material.SetFloat("_ReferenceBackgroundRotation", Mathf.Repeat(s.BackgroundRotation, 360f));
                material.SetVector("_ReferenceBackgroundScale", Clamp(s.BackgroundScale, .25f, 4f));
                Vector3 rotation = s.BackgroundLayerRotation;
                material.SetVector("_ReferenceBackgroundLayerRotation", new Vector4(
                    Mathf.Repeat(rotation.x, 360f), Mathf.Repeat(rotation.y, 360f), Mathf.Repeat(rotation.z, 360f), 0f));
                material.SetVector("_ReferenceBackgroundCoverage", Clamp(s.BackgroundCoverage, 0f, 1f));
                material.SetVector("_ReferenceBackgroundAngularSpeed", Clamp(s.BackgroundAngularSpeed, -10f, 10f));
                material.SetVector("_ReferenceBackgroundOptics", new Vector4(
                    Mathf.Clamp01(s.BackgroundSoftness), Mathf.Clamp(s.BackgroundOpticalDepth, 0f, 8f), 0f, 0f));
                material.SetOverrideTag(AssetTag, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(assets)));
            }
            else if (material.HasProperty("_ReferenceBackgroundTex"))
            {
                material.SetTexture("_ReferenceBackgroundTex", null);
                material.SetOverrideTag(AssetTag, "");
            }
            if (!enabled)
            {
                if (material.HasProperty("_ReferenceCloudMap")) material.SetTexture("_ReferenceCloudMap", null);
                if (material.HasProperty("_ReferenceVariationMap")) material.SetTexture("_ReferenceVariationMap", null);
                if (material.HasProperty("_ReferenceShapeTex")) material.SetTexture("_ReferenceShapeTex", null);
                if (material.HasProperty("_ReferenceDetailTex")) material.SetTexture("_ReferenceDetailTex", null);
                return;
            }
            material.SetTexture("_ReferenceCloudMap", profile.ReferenceCloudMap != null
                ? profile.ReferenceCloudMap : assets.CloudMap);
            material.SetTexture("_ReferenceVariationMap", assets.CoverageVariation);
            material.SetTexture("_ReferenceTurbulenceMap", assets.TurbulenceMap);
            material.SetTexture("_ReferenceHeightLayers", assets.HeightLayers);
            material.SetTexture("_ReferenceHeightParameters", assets.HeightParameters);
            material.SetTexture("_ReferenceShapeTex", assets.ShapeNoise);
            material.SetTexture("_ReferenceDetailTex", assets.DetailNoise);
            Vector4 coverage = Clamp(s.Coverage, 0f, 2f);
            // Storm coverage above one creates density even where the map is empty.
            coverage.w = Mathf.Clamp01(coverage.w);
            material.SetVector("_ReferenceCoverage", coverage);
            material.SetVector("_ReferenceCoverageVariation", Clamp(s.CoverageVariation, 0f, 1f));
            material.SetVector("_ReferenceHeightVariation", Clamp(s.HeightVariation, 0f, 2f));
            material.SetVector("_ReferenceDensityHeight", Clamp(s.DensityHeight, 0f, 1f));
            material.SetVector("_ReferenceShapeWeights", Clamp(s.ShapeWeights, 0f, 1f));
            material.SetVector("_ReferenceDetailWeights", Clamp(s.DetailWeights, 0f, 1f));
            material.SetVector("_ReferenceScales", new Vector4(Mathf.Max(s.MapScale, 1000f),
                Mathf.Max(s.VariationScale, 1000f), Mathf.Max(s.TurbulenceScale, 100f), 0f));
            material.SetVector("_ReferenceMapOffset", s.MapOffset);
            material.SetFloat("_ReferenceAnvil", Mathf.Clamp01(s.Anvil));
            material.SetFloat("_ReferenceTurbulence", Mathf.Clamp01(s.Turbulence));
            material.SetFloat("_ReferenceWindSkew", Mathf.Clamp(s.WindSkew, 0f, .5f));
            material.SetFloat("_ReferenceDetailStrength", Mathf.Clamp01(s.DetailStrength));
            material.SetVector("_ReferenceStormBody", new Vector4(Mathf.Clamp(s.StormBodyStrength, 0f, 3f),
                Mathf.Clamp(s.StormBodyHeight, .45f, 1f), Mathf.Clamp(s.StormBodyWidth, .15f, 1f),
                Mathf.Clamp(s.StormCrownBase, 0f, .75f)));
            material.SetVector("_ReferenceStormRegion", new Vector4(s.StormBodyCenter.x, s.StormBodyCenter.y,
                Mathf.Max(s.StormBodyRadius.x, 100f), Mathf.Max(s.StormBodyRadius.y, 100f)));
            material.SetVector("_ReferenceSculpt", new Vector4(Mathf.Clamp01(s.StructureStrength),
                Mathf.Max(s.StructureScale, 100f), Mathf.Clamp01(s.FineStrength), Mathf.Max(s.FineScale, 25f)));
            material.SetVector("_ReferenceVolume", new Vector4(Mathf.Clamp01(s.VolumeStrength),
                Mathf.Clamp(s.BaseRelief, 0f, .35f), Mathf.Max(s.LobeScale, 100f),
                Mathf.Clamp01(s.StormLocalization)));
            material.SetVector("_ReferenceFairWeather", new Vector4(Mathf.Clamp01(s.FairWeatherLayer.x),
                Mathf.Max(s.FairWeatherLayer.y, 0f), Mathf.Max(s.FairWeatherLayer.z, 1f),
                Mathf.Clamp(s.FairWeatherLayer.w, 0f, 5f)));
            material.SetVector("_ReferenceFairWeatherScales", new Vector4(
                Mathf.Max(s.FairWeatherScales.x, 100f), Mathf.Max(s.FairWeatherScales.y, 25f),
                Mathf.Max(s.FairWeatherScales.z, 1000f), 0f));
            material.SetFloat("_ReferenceShapeResolution", assets.ShapeNoise.width);
            material.SetFloat("_ReferenceDetailResolution", assets.DetailNoise.width);
        }

        public static void Capture(CloudSkyProfile profile, Material material)
        {
            profile.ReferenceCloudsEnabled = IsEnabled(material);
            profile.ReferenceBackgroundClouds = material.HasProperty("_ReferenceBackgroundEnabled")
                && material.GetFloat("_ReferenceBackgroundEnabled") > .5f;
            string guid = material.GetTag(AssetTag, false, "");
            profile.ReferenceCloudAssets = AssetDatabase.LoadAssetAtPath<CloudSkyReferenceClouds>(
                AssetDatabase.GUIDToAssetPath(guid));
            if (!profile.ReferenceCloudsEnabled && !profile.ReferenceBackgroundClouds
                && profile.ReferenceCloudAssets == null) return;
            var s = new CloudSkyReferenceSettings
            {
                Coverage = material.GetVector("_ReferenceCoverage"),
                CoverageVariation = material.GetVector("_ReferenceCoverageVariation"),
                HeightVariation = material.GetVector("_ReferenceHeightVariation"),
                DensityHeight = material.GetVector("_ReferenceDensityHeight"),
                ShapeWeights = material.GetVector("_ReferenceShapeWeights"),
                DetailWeights = material.GetVector("_ReferenceDetailWeights"),
                MapOffset = material.GetVector("_ReferenceMapOffset"),
                Anvil = material.GetFloat("_ReferenceAnvil"),
                Turbulence = material.GetFloat("_ReferenceTurbulence"),
                WindSkew = material.GetFloat("_ReferenceWindSkew"),
                DetailStrength = material.GetFloat("_ReferenceDetailStrength")
            };
            Vector4 scales = material.GetVector("_ReferenceScales");
            s.MapScale = scales.x; s.VariationScale = scales.y; s.TurbulenceScale = scales.z;
            Vector4 background = material.GetVector("_ReferenceBackgroundLayers");
            s.BackgroundLayers = background; s.BackgroundIntensity = background.w;
            s.BackgroundContrast = material.GetFloat("_ReferenceBackgroundContrast");
            s.BackgroundRotation = material.GetFloat("_ReferenceBackgroundRotation");
            s.BackgroundScale = material.GetVector("_ReferenceBackgroundScale");
            s.BackgroundLayerRotation = material.GetVector("_ReferenceBackgroundLayerRotation");
            s.BackgroundCoverage = material.GetVector("_ReferenceBackgroundCoverage");
            s.BackgroundAngularSpeed = material.GetVector("_ReferenceBackgroundAngularSpeed");
            Vector4 optics = material.GetVector("_ReferenceBackgroundOptics");
            s.BackgroundSoftness = optics.x;
            s.BackgroundOpticalDepth = optics.y;
            Vector4 storm = material.GetVector("_ReferenceStormBody");
            s.StormBodyStrength = storm.x; s.StormBodyHeight = storm.y; s.StormBodyWidth = storm.z;
            s.StormCrownBase = storm.w;
            Vector4 region = material.GetVector("_ReferenceStormRegion");
            s.StormBodyCenter = new Vector2(region.x, region.y);
            s.StormBodyRadius = new Vector2(region.z, region.w);
            Vector4 sculpt = material.GetVector("_ReferenceSculpt");
            s.StructureStrength = sculpt.x; s.StructureScale = sculpt.y;
            s.FineStrength = sculpt.z; s.FineScale = sculpt.w;
            Vector4 volume = material.GetVector("_ReferenceVolume");
            s.VolumeStrength = volume.x; s.BaseRelief = volume.y;
            s.LobeScale = volume.z; s.StormLocalization = volume.w;
            s.FairWeatherLayer = material.GetVector("_ReferenceFairWeather");
            s.FairWeatherScales = material.GetVector("_ReferenceFairWeatherScales");
            profile.ReferenceSettings = s;
            Texture2D map = material.GetTexture("_ReferenceCloudMap") as Texture2D;
            profile.ReferenceCloudMap = profile.ReferenceCloudAssets != null
                && map == profile.ReferenceCloudAssets.CloudMap ? null : map;
            if (profile.ReferenceCloudAssets == null)
                throw new InvalidOperationException("Reference cloud source asset is missing; keep its source bundle.");
        }

        public static void ApplyPreset(CloudSkyProfile profile, int index)
        {
            var assets = profile.ReferenceCloudAssets;
            if (assets == null || index < 0 || index >= assets.Presets.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            profile.ReferenceCloudsEnabled = true;
            profile.CloudBodyEnabled = false;
            profile.ReferenceSettings = assets.Presets[index].Settings.Copy();
            profile.ReferencePresetIndex = index;
            profile.CloudCompositionIndex = -1;
            profile.WeatherPresetIndex = -1;
            profile.Coverage = profile.Density = 1f;
            profile.CloudBase = 2000f;
            profile.CloudThickness = 8000f;
            profile.BaseScale = 6000f;
            profile.DetailScale = 750f;
        }

        public static void ApplyComposition(CloudSkyProfile profile, int index)
        {
            if (index < 0 || index >= CompositionNames.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            var assets = profile.ReferenceCloudAssets;
            if (index > 0 && (assets == null || !assets.IsComplete))
                throw new InvalidOperationException("A complete cloud source bundle is required.");
            RestoreFairWeatherShape(profile);
            profile.WeatherPresetIndex = -1;
            profile.CloudBodyEnabled = false;
            profile.CloudCompositionIndex = index;
            if (index == 0) return;
            Vector4 fairWeather = new Vector4(profile.Coverage, profile.CloudBase,
                profile.CloudThickness, profile.Density);
            Vector3 fairScales = new Vector3(profile.BaseScale, profile.DetailScale, profile.WeatherWorldSize);
            profile.ReferenceCloudsEnabled = true;
            profile.ReferenceCloudMap = null;
            profile.ReferenceBackgroundClouds = false;
            profile.ReferencePresetIndex = -1;
            profile.Coverage = profile.Density = 1f;
            profile.ReferenceSettings = new CloudSkyReferenceSettings {
                Coverage = Vector4.zero, HeightVariation = new Vector4(.25f, .6f, .7f, .5f),
                StructureStrength = .45f, StructureScale = 1800f,
                FineStrength = .4f, FineScale = 180f
            };
            var s = profile.ReferenceSettings;
            if (index == 1)
            {
                s.Coverage = new Vector4(0f, .65f, 1.25f, 0f);
                s.MapOffset = new Vector2(.12f, .07f);
                s.DensityHeight = new Vector3(.001f, .025f, .055f);
                s.VolumeStrength = .42f; s.BaseRelief = .18f; s.LobeScale = 2600f;
                s.StructureStrength = .25f; s.FineStrength = .5f;
                profile.CloudBase = 1600f; profile.CloudThickness = 4200f;
                profile.BaseScale = 6500f; profile.DetailScale = 500f;
            }
            else if (index == 2)
            {
                s.Coverage = new Vector4(0f, 0f, 0f, 1f);
                s.Anvil = 1f; s.StormBodyStrength = 2f;
                s.StormCrownBase = .5f;
                s.StormLocalization = 1f;
                s.FairWeatherLayer = fairWeather;
                s.FairWeatherScales = fairScales;
                s.StructureStrength = .2f; s.FineStrength = .25f;
                profile.CloudBase = 2000f; profile.CloudThickness = 8000f;
                profile.BaseScale = 6000f; profile.DetailScale = 750f;
                profile.VerticalStretch = .9f;
            }
            else
            {
                s.Coverage = new Vector4(1.5f, 1.05f, .1f, 0f);
                s.CoverageVariation = new Vector4(.2f, .35f, .5f, 0f);
                s.MapOffset = new Vector2(.37f, .21f);
                s.HeightVariation = new Vector4(.22f, .35f, .4f, .5f);
                s.DensityHeight = new Vector3(.0015f, .018f, .035f);
                s.StructureStrength = .3f; s.StructureScale = 3200f;
                s.FineStrength = .15f;
                s.VolumeStrength = .18f; s.BaseRelief = .16f; s.LobeScale = 4200f;
                s.FairWeatherLayer = new Vector4(.3f, 650f, 1100f, .65f);
                s.FairWeatherScales = new Vector3(4200f, 500f, 18000f);
                profile.CloudBase = 1100f; profile.CloudThickness = 2800f;
                profile.BaseScale = 9500f; profile.DetailScale = 900f;
            }
        }

        private static void RestoreFairWeatherShape(CloudSkyProfile profile)
        {
            var source = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(FairWeatherSource);
            if (source == null)
                throw new InvalidOperationException("The preserved clear-day profile is required.");
            profile.ApplyCloudPreset(CloudSkyCloudShape.FairWeatherCumulus);
            // Copy cloud art only; retain the selected sky's clocks, lighting, seed and wind.
            profile.Coverage = source.Coverage;
            profile.CloudBase = source.CloudBase; profile.CloudThickness = source.CloudThickness;
            profile.Density = source.Density; profile.CloudType = source.CloudType;
            profile.BaseScale = source.BaseScale; profile.DetailScale = source.DetailScale;
            profile.DetailStrength = source.DetailStrength; profile.ShapeErosion = source.ShapeErosion;
            profile.HeightShear = source.HeightShear; profile.WeatherWorldSize = source.WeatherWorldSize;
            profile.CloudDevelopment = source.CloudDevelopment;
            profile.BottomFlattening = source.BottomFlattening;
            profile.BaseSoftness = source.BaseSoftness; profile.TopSoftness = source.TopSoftness;
            profile.VerticalStretch = source.VerticalStretch; profile.BillowStrength = source.BillowStrength;
            profile.BillowScale = source.BillowScale; profile.CloudEdgeWidth = source.CloudEdgeWidth;
            profile.WispyStrength = source.WispyStrength; profile.Turbulence = source.Turbulence;
            profile.WeatherVariation = source.WeatherVariation;
            profile.FairWeatherRefinement = source.FairWeatherRefinement;
        }

        public static List<Texture> FreezeTextures(Material material)
        {
            var result = new List<Texture>();
            bool lowClouds = IsEnabled(material);
            if (!lowClouds && !HasBackground(material)) return result;
            try
            {
                foreach (string name in TextureProperties)
                {
                    if (!lowClouds && name != "_ReferenceBackgroundTex") continue;
                    Texture source = material.GetTexture(name);
                    if (source == null)
                    {
                        if (name == "_ReferenceBackgroundTex") continue;
                        throw new InvalidOperationException("Missing reference input: " + name);
                    }
                    Texture copy = Instantiate(source);
                    copy.hideFlags = HideFlags.HideAndDontSave;
                    result.Add(copy);
                    material.SetTexture(name, copy);
                }
                return result;
            }
            catch
            {
                foreach (Texture texture in result) DestroyImmediate(texture);
                throw;
            }
        }

        public static readonly string[] TextureProperties = {
            "_ReferenceCloudMap", "_ReferenceVariationMap", "_ReferenceTurbulenceMap",
            "_ReferenceHeightLayers", "_ReferenceHeightParameters", "_ReferenceShapeTex", "_ReferenceDetailTex",
            "_ReferenceBackgroundTex"
        };

        private static Vector4 Clamp(Vector4 value, float min, float max)
        {
            for (int i = 0; i < 4; ++i) value[i] = Mathf.Clamp(value[i], min, max);
            return value;
        }
    }
}
