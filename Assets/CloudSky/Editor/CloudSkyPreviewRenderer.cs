using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    // Keep the displayed material intact while a newly selected variant compiles.
    internal sealed class CloudSkyPreviewCompilation : IDisposable
    {
        internal const string NightEffectsKeyword = "_CLOUDSKY_NIGHT_EFFECTS";

        private Material candidate;
        private CloudSkyProfile candidateProfile;
        private CloudSkyProfile owner;
        private Material skyViewPass;
        private Material spectralPass;
        private Material spectralMultiPass;
        private Material nightLightPass;
        private string requestedVariant;
        private double started;
        public bool Pending { get; private set; }
        public bool NightEffectsPending { get; private set; }
        public bool NightLightingPending { get; private set; }
        public int Requests { get; private set; }
        public double LastWaitSeconds { get; private set; }

        public bool Prepare(CloudSkyProfile profile, bool allowPartialNight = false)
        {
            if (profile == null || !profile.HasMaterialSnapshot)
                throw new ArgumentException("Select a saved CloudSky profile.");
            if (candidate == null || owner != profile)
            {
                Dispose();
                candidateProfile = Object.Instantiate(profile);
                candidateProfile.hideFlags = HideFlags.HideAndDontSave;
                candidate = candidateProfile.CreateSnapshotMaterial();
                owner = profile;
            }
            else
            {
                // Preparing a variant must not replace textures on the displayed profile.
                EditorUtility.CopySerialized(profile, candidateProfile);
                candidateProfile.hideFlags = HideFlags.HideAndDontSave;
                candidateProfile.ApplyTo(candidate);
            }
            // PreviewRenderer supplies a SkyView LUT before displaying this material.
            CloudSkyBuilder.SetFeature(candidate, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", false);
            // The texture builders are also used by synchronous baking. Warm their passes
            // before calling them from an interactive preview.
            bool atmosphereReady = PassReady(CacheMaterial(ref skyViewPass, CloudSkyPreviewRenderer.SkyViewShaderName), 0)
                && (candidate.GetFloat("_AtmosphereModel") <= 0.5f
                    || (PassReady(CacheMaterial(ref spectralPass, CloudSkyPreviewRenderer.SpectralShaderName), 0)
                        && PassReady(CacheMaterial(ref spectralMultiPass, CloudSkyPreviewRenderer.SpectralMultiScatteringShaderName), 0)));
            bool skyReady = atmosphereReady && PassReady(candidate, 0);
            NightEffectsPending = allowPartialNight && atmosphereReady && !skyReady && HasCompiledSkyWithoutNightEffects();
            NightLightingPending = skyReady && CloudSkyNightCloudLighting.HasSources(candidate) && !NightLightReady();
            if (skyReady && !NightLightingPending)
            {
                if (Pending) LastWaitSeconds = EditorApplication.timeSinceStartup - started;
                Pending = false;
                requestedVariant = null;
            }
            return allowPartialNight ? skyReady || NightEffectsPending : skyReady && !NightLightingPending;
        }

        private bool HasCompiledSkyWithoutNightEffects()
        {
            if (!candidate.IsKeywordEnabled(NightEffectsKeyword))
                return false;
            // Only use the same variant without night effects. Do not queue another pass.
            candidate.DisableKeyword(NightEffectsKeyword);
            try { return ShaderUtil.IsPassCompiled(candidate, 0); }
            finally { candidate.EnableKeyword(NightEffectsKeyword); }
        }

        private bool NightLightReady()
        {
            Material material = CacheMaterial(ref nightLightPass, CloudSkyNightCloudLighting.ShaderName);
            CloudSkyNightCloudLighting.ConfigureIncidentVariant(material, candidate);
            return PassReady(material, 0) && PassReady(material, 1);
        }

        internal bool PassReady(Material material, int pass)
        {
            if (ShaderUtil.IsPassCompiled(material, pass))
                return true;
            string[] keywords = material.shaderKeywords;
            Array.Sort(keywords, StringComparer.Ordinal);
            string variant = material.shader.GetInstanceID() + ":" + pass + ":" + string.Join(",", keywords);
            if (requestedVariant != variant)
            {
                requestedVariant = variant;
                if (!Pending) started = EditorApplication.timeSinceStartup;
                bool previousAsync = ShaderUtil.allowAsyncCompilation;
                try
                {
                    ShaderUtil.allowAsyncCompilation = true;
                    ShaderUtil.CompilePass(material, pass, false);
                    Requests++;
                }
                finally { ShaderUtil.allowAsyncCompilation = previousAsync; }
                Pending = true;
            }
            if (ShaderUtil.ShaderHasError(material.shader))
                throw new InvalidOperationException("Could not compile " + material.shader.name + ". See the Unity Console.");
            return false;
        }

        private static Material CacheMaterial(ref Material material, string shaderName)
        {
            if (material != null)
                return material;
            Shader shader = Shader.Find(shaderName);
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("The preview shader is unavailable: " + shaderName + ".");
            return material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        public void Dispose()
        {
            if (candidate != null) Object.DestroyImmediate(candidate);
            if (candidateProfile != null) Object.DestroyImmediate(candidateProfile);
            if (skyViewPass != null) Object.DestroyImmediate(skyViewPass);
            if (spectralPass != null) Object.DestroyImmediate(spectralPass);
            if (spectralMultiPass != null) Object.DestroyImmediate(spectralMultiPass);
            if (nightLightPass != null) Object.DestroyImmediate(nightLightPass);
            candidate = null;
            candidateProfile = null;
            skyViewPass = null;
            spectralPass = null;
            spectralMultiPass = null;
            nightLightPass = null;
            owner = null;
            requestedVariant = null;
            Pending = false;
            NightEffectsPending = false;
            NightLightingPending = false;
        }
    }

    public sealed class CloudSkyPreviewRenderer : IDisposable
    {
        internal const string SkyViewShaderName = "Hidden/CloudSky/SkyView";
        internal const string SpectralShaderName = "Hidden/CloudSky/SpectralTransmittance";
        internal const string SpectralMultiScatteringShaderName = "Hidden/CloudSky/SpectralMultiScattering";

        private Material material;
        private RenderTexture skyView;
        private RenderTexture moonSkyView;
        private RenderTexture spectralTransmittance;
        private RenderTexture spectralMultiScattering;
        private CloudSkyProfile owner;
        private float cachedElevation = float.NaN;
        private float cachedMoonElevation = float.NaN;
        private float cachedAltitude;
        private Color cachedGround;
        private Texture cachedTransmittance;
        private Texture cachedMultiple;
        private int cachedSamples;
        private int cachedModel = -1;
        private Vector3 cachedDensities;
        private Vector2 cachedAeroOptics;
        private Vector3 transmittanceDensities;
        private Vector2 transmittanceAeroOptics;
        private Vector3 multiDensities;
        private Vector2 multiAeroOptics;
        private Color multiGround;
        private readonly CloudSkyNightCloudLighting nightCloudLighting = new CloudSkyNightCloudLighting();

        public Material Material { get { return material; } }
        public int SkyViewUpdates { get; private set; }
        public int MoonSkyViewUpdates { get; private set; }
        public int NightCloudLightUpdates { get { return nightCloudLighting.Updates; } }

        public Material Update(CloudSkyProfile profile, bool interactive,
            Vector3 observationPosition, int atmosphereSamples = 40)
        {
            return Update(profile, interactive, observationPosition, atmosphereSamples, true);
        }

        internal Material Update(CloudSkyProfile profile, bool interactive,
            Vector3 observationPosition, int atmosphereSamples, bool includeNightLighting, bool includeNightEffects = true)
        {
            if (profile == null || !profile.HasMaterialSnapshot)
                throw new ArgumentException("Select a saved CloudSky profile.");
            if (owner != profile || material == null)
            {
                Dispose();
                owner = profile;
                material = profile.CreateSnapshotMaterial();
            }
            profile.ApplyTo(material);
            if (!includeNightEffects)
                material.DisableKeyword(CloudSkyPreviewCompilation.NightEffectsKeyword);
            int model = Mathf.RoundToInt(material.GetFloat("_AtmosphereModel"));
            Vector3 densities = GetDensities(material);
            Vector2 aeroOptics = GetAerosolOptics(material);
            if (model > 0 && (spectralTransmittance == null || !spectralTransmittance.IsCreated()
                || densities != transmittanceDensities || aeroOptics != transmittanceAeroOptics))
            {
                RenderTexture next = CreateSpectralTransmittance(material);
                ReleaseTexture(ref spectralTransmittance);
                spectralTransmittance = next;
                transmittanceDensities = densities;
                transmittanceAeroOptics = aeroOptics;
            }
            if (model > 0)
            {
                material.SetTexture("_SpectralTransmittanceLUT", spectralTransmittance);
                if (spectralMultiScattering == null || !spectralMultiScattering.IsCreated()
                    || densities != multiDensities || aeroOptics != multiAeroOptics || profile.GroundColor != multiGround)
                {
                    RenderTexture nextMulti = CreateSpectralMultiScattering(material, spectralTransmittance);
                    ReleaseTexture(ref spectralMultiScattering);
                    spectralMultiScattering = nextMulti;
                    multiDensities = densities;
                    multiAeroOptics = aeroOptics;
                    multiGround = profile.GroundColor;
                }
                if (material.HasProperty("_SpectralMultiScatteringLUT"))
                    material.SetTexture("_SpectralMultiScatteringLUT", spectralMultiScattering);
            }
            // Interaction changes update timing, never the density field or integration quality.
            int samples = Mathf.Clamp(atmosphereSamples, 4, 64);
            Vector3 sun = profile.GetSunDirection();
            float altitude = Mathf.Clamp(material.GetFloat("_AtmosphereAltitude") + observationPosition.y, 3f, 99000f);
            Texture transmittance = material.GetTexture("_AtmosphereTransmittanceLUT");
            Texture multiple = material.GetTexture("_AtmosphereMultipleScatteringLUT");
            bool atmosphereChanged = Mathf.Abs(altitude - cachedAltitude) > 0.001f
                || profile.GroundColor != cachedGround || samples != cachedSamples
                || transmittance != cachedTransmittance || multiple != cachedMultiple
                || model != cachedModel || densities != cachedDensities || aeroOptics != cachedAeroOptics;
            if (skyView == null || !skyView.IsCreated()
                || Mathf.Abs(sun.y - cachedElevation) > 0.000001f || atmosphereChanged)
            {
                RenderTexture next = CreateSkyView(material, observationPosition.y, samples);
                ReleaseTexture(ref skyView);
                skyView = next;
                cachedElevation = sun.y;
                cachedAltitude = altitude;
                cachedGround = profile.GroundColor;
                cachedSamples = samples;
                cachedTransmittance = transmittance;
                cachedMultiple = multiple;
                cachedModel = model;
                cachedDensities = densities;
                cachedAeroOptics = aeroOptics;
                SkyViewUpdates++;
            }
            if (profile.MoonEnabled)
            {
                Vector3 moon = profile.GetMoonDirection();
                if (moonSkyView == null || !moonSkyView.IsCreated()
                    || Mathf.Abs(moon.y - cachedMoonElevation) > 0.000001f || atmosphereChanged)
                {
                    RenderTexture next = CreateSkyView(material, observationPosition.y, samples, moon);
                    ReleaseTexture(ref moonSkyView);
                    moonSkyView = next;
                    cachedMoonElevation = moon.y;
                    MoonSkyViewUpdates++;
                }
                material.SetTexture("_MoonSkyViewLUT", moonSkyView);
                material.SetFloat("_MoonSkyViewValid", 1f);
            }
            else
            {
                ReleaseTexture(ref moonSkyView);
                cachedMoonElevation = float.NaN;
                material.SetTexture("_MoonSkyViewLUT", null);
                material.SetFloat("_MoonSkyViewValid", 0f);
            }
            material.SetTexture("_SkyViewLUT", skyView);
            material.SetFloat("_BakedAtmosphereAltitude", altitude);
            material.SetFloat("_BakedSunElevation", sun.y);
            material.SetColor("_BakedGroundColor", profile.GroundColor);
            material.SetFloat("_BakedAtmosphereModel", model);
            material.SetFloat("_BakedAtmosphereRevision", CloudSkyBuilder.AtmosphereRevision);
            material.SetVector("_BakedAtmosphereDensities", new Vector4(densities.x, densities.y, densities.z, 0f));
            CloudSkyBuilder.SetFeature(material, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", false);
            nightCloudLighting.Update(material, includeNightEffects && includeNightLighting);
            return material;
        }

        public static RenderTexture CreateSkyView(Material source, float observerWorldY = 0f, int samples = 40,
            Vector3? lightDirection = null)
        {
            Shader shader = Shader.Find(SkyViewShaderName);
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("The CloudSky editor sky-view shader is unavailable.");
            if (source.GetFloat("_AtmosphereModel") < 0.5f
                && (source.GetTexture("_AtmosphereTransmittanceLUT") == null
                    || source.GetTexture("_AtmosphereMultipleScatteringLUT") == null))
                throw new InvalidOperationException("The profile is missing its atmosphere textures.");
            Material generator = null;
            RenderTexture result = null;
            RenderTexture temporaryTransmittance = null;
            RenderTexture temporaryMultiScattering = null;
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                generator = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                generator.SetTexture("_AtmosphereTransmittanceLUT", source.GetTexture("_AtmosphereTransmittanceLUT"));
                generator.SetTexture("_AtmosphereMultipleScatteringLUT", source.GetTexture("_AtmosphereMultipleScatteringLUT"));
                CopyAtmosphereSettings(source, generator);
                if (source.GetFloat("_AtmosphereModel") > 0.5f)
                {
                    Texture spectral = source.GetTexture("_SpectralTransmittanceLUT");
                    if (spectral == null || spectral.width <= 4)
                        spectral = temporaryTransmittance = CreateSpectralTransmittance(source);
                    generator.SetTexture("_SpectralTransmittanceLUT", spectral);
                    Texture spectralMulti = source.HasProperty("_SpectralMultiScatteringLUT")
                        ? source.GetTexture("_SpectralMultiScatteringLUT") : null;
                    if (spectralMulti == null || spectralMulti.width <= 4)
                        spectralMulti = temporaryMultiScattering = CreateSpectralMultiScattering(source, spectral);
                    if (generator.HasProperty("_SpectralMultiScatteringLUT"))
                        generator.SetTexture("_SpectralMultiScatteringLUT", spectralMulti);
                }
                generator.SetVector("_SunDirection", lightDirection.HasValue
                    ? (Vector4)lightDirection.Value : source.GetVector("_SunDirection"));
                generator.SetColor("_GroundColor", source.GetColor("_GroundColor"));
                generator.SetFloat("_ObserverHeightKm",
                    Mathf.Clamp(source.GetFloat("_AtmosphereAltitude") + observerWorldY, 3f, 99000f) * 0.001f);
                generator.SetFloat("_Samples", Mathf.Clamp(samples, 4, 64));
                result = new RenderTexture(256, 128, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "CloudSky Preview SkyView",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (!result.Create())
                    throw new InvalidOperationException("Could not create the sky-view preview texture.");
                ShaderUtil.CompilePass(generator, 0, true);
                GL.sRGBWrite = false;
                Graphics.Blit(null, result, generator);
                return result;
            }
            catch
            {
                if (result != null)
                {
                    result.Release();
                    Object.DestroyImmediate(result);
                }
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = previousSrgb;
                if (generator != null)
                    Object.DestroyImmediate(generator);
                ReleaseTexture(ref temporaryTransmittance);
                ReleaseTexture(ref temporaryMultiScattering);
            }
        }

        public static RenderTexture CreateSpectralMultiScattering(Material source, Texture spectralTransmittance)
        {
            Shader shader = Shader.Find(SpectralMultiScatteringShaderName);
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("The spectral multi-scattering shader is unavailable.");
            Material generator = null;
            RenderTexture result = null;
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                generator = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                CopyAtmosphereSettings(source, generator);
                generator.SetTexture("_SpectralTransmittanceLUT", spectralTransmittance);
                if (source.HasProperty("_GroundColor"))
                    generator.SetColor("_GroundColor", source.GetColor("_GroundColor"));
                result = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "CloudSky Spectral MultiScattering",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (!result.Create())
                    throw new InvalidOperationException("Could not create the spectral multi-scattering texture.");
                ShaderUtil.CompilePass(generator, 0, true);
                GL.sRGBWrite = false;
                Graphics.Blit(null, result, generator);
                return result;
            }
            catch
            {
                ReleaseTexture(ref result);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = previousSrgb;
                if (generator != null)
                    Object.DestroyImmediate(generator);
            }
        }

        public static RenderTexture CreateSpectralTransmittance(Material source)
        {
            Shader shader = Shader.Find(SpectralShaderName);
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("The spectral atmosphere shader is unavailable.");
            Material generator = null;
            RenderTexture result = null;
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                generator = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                CopyAtmosphereSettings(source, generator);
                result = new RenderTexture(256, 128, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "CloudSky Spectral Transmittance",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (!result.Create())
                    throw new InvalidOperationException("Could not create the spectral transmittance texture.");
                ShaderUtil.CompilePass(generator, 0, true);
                GL.sRGBWrite = false;
                Graphics.Blit(null, result, generator);
                return result;
            }
            catch
            {
                ReleaseTexture(ref result);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = previousSrgb;
                if (generator != null)
                    Object.DestroyImmediate(generator);
            }
        }

        private static Vector3 GetDensities(Material source)
        {
            return new Vector3(source.GetFloat("_AirDensity"), source.GetFloat("_AerosolDensity"),
                source.GetFloat("_OzoneDensity"));
        }

        private static Vector2 GetAerosolOptics(Material source)
        {
            if (!source.HasProperty("_AtmosphereParams"))
                return new Vector2(0.80f, 0.972f);
            Vector4 ap = source.GetVector("_AtmosphereParams");
            return new Vector2(ap.x, ap.y);
        }

        private static void CopyAtmosphereSettings(Material source, Material target)
        {
            foreach (string property in new[] { "_AtmosphereModel", "_AirDensity", "_AerosolDensity", "_OzoneDensity" })
                if (target.HasProperty(property))
                    target.SetFloat(property, source.GetFloat(property));
            if (target.HasProperty("_AtmosphereParams") && source.HasProperty("_AtmosphereParams"))
                target.SetVector("_AtmosphereParams", source.GetVector("_AtmosphereParams"));
        }

        private static void ReleaseTexture(ref RenderTexture texture)
        {
            if (texture == null)
                return;
            texture.Release();
            Object.DestroyImmediate(texture);
            texture = null;
        }

        public void Dispose()
        {
            nightCloudLighting.Dispose();
            ReleaseTexture(ref skyView);
            ReleaseTexture(ref moonSkyView);
            ReleaseTexture(ref spectralTransmittance);
            ReleaseTexture(ref spectralMultiScattering);
            if (material != null)
                Object.DestroyImmediate(material);
            material = null;
            owner = null;
            cachedElevation = float.NaN;
            cachedMoonElevation = float.NaN;
            cachedModel = -1;
        }
    }
}
