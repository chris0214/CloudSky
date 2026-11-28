using System;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    public sealed class CloudSkyNightCloudLighting : IDisposable
    {
        internal const string ShaderName = "Hidden/CloudSky/NightCloudLight";
        internal const string AuroraIncidentKeyword = "_CLOUDSKY_NIGHT_AURORA_INCIDENT";

        private RenderTexture moments;
        private string signature;
        public int Updates { get; private set; }

        public static bool HasSources(Material source)
        {
            if (!source.HasProperty("_NightCloudLightValid"))
                return false;
            Vector3 sun = source.GetVector("_SunDirection");
            sun.y += 1e-6f;
            // Match the consumer's normalized direction, including its vertical bias.
            return sun.y < 0.02f * Mathf.Sqrt(Vector3.Dot(sun, sun))
                && ((CloudSkyUdsClouds.IsEnabled(source) && CloudSkyUdsClouds.HasActiveClouds(source))
                    || ((CloudSkyCloudBodyMaterial.IsEnabled(source)
                            ? source.GetFloat("_CloudBodyDensity") > 0f
                            : CloudSkyReferenceClouds.HasLowClouds(source))
                        && source.GetFloat("_Density") > 0f)
                    || CloudSkyReferenceClouds.HasBackground(source)
                    || (source.GetFloat("_HighClouds") > 0.5f
                        && source.GetFloat("_HighCloudCoverage") > 0f
                        && source.GetFloat("_HighCloudOpacity") > 0f))
                && ((source.GetFloat("_NightAtmosphere") > 0.5f
                     && source.GetFloat("_AirglowIntensity") > 0f
                     && source.GetFloat("_AirglowCloudIntensity") > 0f)
                    || HasAuroraSource(source));
        }

        private static bool HasAuroraSource(Material source)
        {
            return source.GetFloat("_AuroraEnabled") > 0.5f
                && source.GetFloat("_AuroraDensity") > 0f
                && source.GetFloat("_AuroraIntensity") > 0f
                && source.GetFloat("_AuroraCloudIntensity") > 0f;
        }

        internal static void ConfigureIncidentVariant(Material generator, Material source)
        {
            if (HasAuroraSource(source)) generator.EnableKeyword(AuroraIncidentKeyword);
            else generator.DisableKeyword(AuroraIncidentKeyword);
        }

        public void Update(Material source) { Update(source, true); }

        internal void Update(Material source, bool includeNightLighting)
        {
            if (!includeNightLighting || !HasSources(source))
            {
                source.SetFloat("_NightCloudLightValid", 0f);
                source.SetTexture("_NightCloudLightLUT", null);
                Dispose();
                return;
            }

            string nextSignature = GetSignature(source);
            // Negative time means Unity's scene clock: never freeze that fallback in a cache.
            if (moments == null || !moments.IsCreated() || signature != nextSignature
                || (HasAuroraSource(source) && source.GetFloat("_CloudTime") < 0f))
            {
                RenderTexture next = Create(source);
                Release(ref moments);
                moments = next;
                signature = nextSignature;
                Updates++;
            }
            source.SetTexture("_NightCloudLightLUT", moments);
            source.SetFloat("_NightCloudLightValid", 1f);
        }

        private static bool IsInput(string name)
        {
            return name.StartsWith("_Aurora", StringComparison.Ordinal)
                || name.StartsWith("_Airglow", StringComparison.Ordinal)
                || name == "_NightAtmosphere" || name == "_CloudTime"
                || name == "_CloudBase" || name == "_CloudThickness" || name == "_HighCloudAltitude"
                || name == "_HighCloudThickness" || name == "_NnkCbParams1" || name == "_UdsCoverageParams"
                || name == "_AtmosphereAltitude" || name == "_AtmosphereModel"
                || name == "_AirDensity" || name == "_AerosolDensity" || name == "_OzoneDensity"
                || name == "_SpectralTransmittanceLUT" || name == "_AtmosphereTransmittanceLUT";
        }

        private static string GetSignature(Material source)
        {
            var key = new StringBuilder(3072);
            bool animatedSource = HasAuroraSource(source);
            for (int index = 0; index < ShaderUtil.GetPropertyCount(source.shader); index++)
            {
                string name = ShaderUtil.GetPropertyName(source.shader, index);
                if (!IsInput(name) || (name == "_CloudTime" && !animatedSource))
                    continue;
                key.Append(name).Append(':');
                ShaderUtil.ShaderPropertyType type = ShaderUtil.GetPropertyType(source.shader, index);
                if (type == ShaderUtil.ShaderPropertyType.TexEnv)
                {
                    Texture texture = source.GetTexture(name);
                    key.Append(texture != null ? texture.GetInstanceID() : 0);
                    if (texture != null && !(texture is RenderTexture))
                        key.Append(texture.imageContentsHash);
                }
                else if (type == ShaderUtil.ShaderPropertyType.Color
                    || type == ShaderUtil.ShaderPropertyType.Vector)
                {
                    Vector4 value = type == ShaderUtil.ShaderPropertyType.Color
                        ? (Vector4)source.GetColor(name) : source.GetVector(name);
                    for (int component = 0; component < 4; component++)
                        key.Append(value[component].ToString("R", CultureInfo.InvariantCulture)).Append(',');
                }
                else
                    key.Append(source.GetFloat(name).ToString("R", CultureInfo.InvariantCulture));
                key.Append(';');
            }
            if (CloudSkyCloudBodyMaterial.IsEnabled(source))
            {
                foreach (string name in new[] { "_CloudBodyCenter", "_CloudBodySize", "_CloudBodyYaw" })
                {
                    key.Append(name).Append(':');
                    Vector4 value = source.GetVector(name);
                    for (int component = 0; component < 4; component++)
                        key.Append(value[component].ToString("R", CultureInfo.InvariantCulture)).Append(',');
                }
            }
            return key.ToString();
        }

        public static RenderTexture Create(Material source)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("The night-cloud incident-light shader is unavailable.");
            Material generator = null;
            RenderTexture incident = null;
            RenderTexture result = null;
            RenderTexture temporarySpectral = null;
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                generator = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                ConfigureIncidentVariant(generator, source);
                for (int index = 0; index < ShaderUtil.GetPropertyCount(source.shader); index++)
                {
                    string name = ShaderUtil.GetPropertyName(source.shader, index);
                    if (!IsInput(name))
                        continue;
                    switch (ShaderUtil.GetPropertyType(source.shader, index))
                    {
                        case ShaderUtil.ShaderPropertyType.Color:
                            generator.SetColor(name, source.GetColor(name));
                            break;
                        case ShaderUtil.ShaderPropertyType.Vector:
                            generator.SetVector(name, source.GetVector(name));
                            break;
                        case ShaderUtil.ShaderPropertyType.TexEnv:
                            generator.SetTexture(name, source.GetTexture(name));
                            break;
                        default:
                            generator.SetFloat(name, source.GetFloat(name));
                            break;
                    }
                }
                if (source.GetFloat("_AtmosphereModel") > 0.5f)
                {
                    Texture spectral = source.GetTexture("_SpectralTransmittanceLUT");
                    if (spectral == null || spectral.width <= 4)
                        spectral = temporarySpectral = CloudSkyPreviewRenderer.CreateSpectralTransmittance(source);
                    generator.SetTexture("_SpectralTransmittanceLUT", spectral);
                }
                float atmosphere = source.GetFloat("_AtmosphereAltitude");
                float effectiveCoverage = CloudSkyUdsClouds.IsEnabled(source)
                    ? (CloudSkyUdsClouds.HasActiveClouds(source) ? 1f : 0f)
                    : source.GetFloat("_Coverage");
                float highCloudBase = CloudSkyProfile.GetEffectiveHighCloudAltitude(
                    source.GetFloat("_HighCloudAltitude"), source.GetFloat("_CloudBase"),
                    source.GetFloat("_CloudThickness"), effectiveCoverage);
                if (CloudSkyUdsClouds.IsEnabled(source) && source.HasProperty("_NnkCbParams1")
                    && source.GetVector("_NnkCbParams1").x > 0.002f)
                {
                    float cbTop = Mathf.Max(0f, source.GetFloat("_CloudBase"))
                        + Mathf.Max(2000f, source.GetVector("_NnkCbParams1").y);
                    highCloudBase = Mathf.Max(highCloudBase, cbTop + 100f);
                }
                float lowCloudMiddle = source.GetFloat("_CloudBase") + source.GetFloat("_CloudThickness") * 0.5f;
                if (CloudSkyCloudBodyMaterial.IsEnabled(source))
                {
                    Vector3 center = source.GetVector("_CloudBodyCenter");
                    const double earth = 6360000d;
                    double y = earth + center.y;
                    lowCloudMiddle = (float)(Math.Sqrt(y * y + (double)center.x * center.x
                        + (double)center.z * center.z) - earth);
                    highCloudBase = Mathf.Max(source.GetFloat("_HighCloudAltitude"),
                        source.GetFloat("_CloudBodyTopAltitude") + 100f);
                }
                generator.SetVector("_CloudLightHeights", new Vector4(
                    Mathf.Clamp(atmosphere + lowCloudMiddle, 3f, 99000f) * 0.001f,
                    Mathf.Clamp(atmosphere + highCloudBase
                        + Mathf.Max(source.GetFloat("_HighCloudThickness"), 1f) * 0.5f,
                        3f, 99000f) * 0.001f, 0f, 0f));
                incident = Allocate(64, 64, "CloudSky Night Incident Radiance");
                result = Allocate(4, 2, "CloudSky Night Incident Moments");
                GL.sRGBWrite = false;
                ShaderUtil.CompilePass(generator, 0, true);
                Graphics.Blit(null, incident, generator, 0);
                ShaderUtil.CompilePass(generator, 1, true);
                generator.SetTexture("_MainTex", incident);
                Graphics.Blit(incident, result, generator, 1);
                return result;
            }
            catch
            {
                Release(ref result);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = previousSrgb;
                Release(ref incident);
                Release(ref temporarySpectral);
                if (generator != null)
                    Object.DestroyImmediate(generator);
            }
        }

        private static RenderTexture Allocate(int width, int height, string name)
        {
            var texture = new RenderTexture(width, height, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false
            };
            if (!texture.Create())
            {
                Object.DestroyImmediate(texture);
                throw new InvalidOperationException("Could not allocate the night-cloud light cache.");
            }
            return texture;
        }

        private static void Release(ref RenderTexture texture)
        {
            if (texture == null)
                return;
            texture.Release();
            Object.DestroyImmediate(texture);
            texture = null;
        }

        public void Dispose()
        {
            Release(ref moments);
            signature = null;
        }
    }
}
