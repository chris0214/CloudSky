using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    [Serializable]
    public sealed class CloudSkyBakeSettings
    {
        public int FaceSize = 1024;
        public int ViewSamples = 192;
        public int SunSamples = 64;
        public int AtmosphereSamples = 24;
        public Vector3 ObservationPosition = new Vector3(0f, 2f, 0f);
        public bool GenerateMipmaps = true;
        public bool ShowProgress = true;
        public float Exposure = -1f;
        public bool? ToneMap;
        public string ProfilePath;
        public string ConfigurationJson;
        public CloudSkyLightingSnapshot Lighting;
    }

    public sealed class CloudSkyBakeResult
    {
        public bool Cancelled;
        public string Folder;
        public string CubemapPath;
        public string MaterialPath;
        public string LightingMaterialPath;
        public string LightingPath;
        public string ManifestPath;
        public Cubemap Cubemap;
        public Material Material;
        public Material LightingMaterial;
        public CloudSkyLightingSnapshot Lighting;
    }

    [Serializable]
    public sealed class CloudSkyLightingSnapshot
    {
        public int Version = 2;
        public Vector3 SunDirection;
        public Color SunColor;
        public float SunIntensity;
        public bool MoonEnabled;
        public Vector3 MoonDirection;
        public Color MoonColor;
        public float MoonIntensity;
        public bool MainLightIsMoon;
        public Vector3 MainLightDirection;
        public Color MainLightColor;
        public float MainLightIntensity;
        public AmbientMode AmbientMode;
        public Color AmbientSkyColor;
        public Color AmbientEquatorColor;
        public Color AmbientGroundColor;
        public float AmbientIntensity;
        public float ReflectionIntensity;
        public int ReflectionBounces;
        public bool Fog;
        public FogMode FogMode;
        public Color FogColor;
        public float FogDensity;
        public float FogStartDistance;
        public float FogEndDistance;
        public string[] Pending = {
            "Scene reflection probes must be updated separately.",
            "Scene lightmaps must be rebaked after lighting changes.",
            "This sky capture does not contain scene geometry, object fog or ground cloud shadows."
        };

        public static CloudSkyLightingSnapshot Capture(Material sky)
        {
            Vector4 storedDirection = sky.GetVector("_SunDirection");
            Vector3 sunDirection = new Vector3(storedDirection.x, storedDirection.y, storedDirection.z);
            Light sun = RenderSettings.sun;
            CloudSkyLightingSnapshot snapshot = CaptureEnvironment();
            snapshot.SunDirection = sunDirection.sqrMagnitude > 0.000001f ? sunDirection.normalized : Vector3.up;
            snapshot.SunColor = sun != null ? sun.color : sky.GetColor("_SunColor");
            snapshot.SunIntensity = sun != null ? sun.intensity : 1f;
            snapshot.MoonEnabled = sky.HasProperty("_MoonEnabled") && sky.GetFloat("_MoonEnabled") > 0.5f;
            if (snapshot.MoonEnabled)
            {
                snapshot.SunColor = sky.GetColor("_SunColor");
                snapshot.SunIntensity = sky.GetFloat("_SunIntensity") / 14f * HorizonVisibility(snapshot.SunDirection.y);
                snapshot.MoonDirection = ((Vector3)sky.GetVector("_MoonDirection")).normalized;
                snapshot.MoonColor = sky.GetColor("_MoonColor");
                snapshot.MoonIntensity = sky.GetFloat("_MoonIntensity") * sky.GetFloat("_MoonPhaseBrightness")
                    / 14f * HorizonVisibility(snapshot.MoonDirection.y);
            }
            snapshot.SelectMainLight();
            return snapshot;
        }

        public static CloudSkyLightingSnapshot FromProfile(CloudSkyProfile profile)
        {
            if (profile == null)
                throw new ArgumentNullException(nameof(profile));

            Vector3 sunDirection = profile.GetSunDirection();
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.06f, 0.3f, sunDirection.y));
            float warm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.45f, sunDirection.y));
            float twilightBand = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, -0.01f, sunDirection.y))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.01f, 0.14f, sunDirection.y)));
            CloudSkyLightingSnapshot snapshot = CaptureEnvironment();
            snapshot.SunDirection = sunDirection;
            snapshot.SunColor = Color.Lerp(new Color(1f, 0.48f, 0.23f),
                new Color(1f, 0.97f, 0.91f), warm) * profile.SunColor;
            snapshot.SunIntensity = day * profile.SunIntensity / 14f;
            snapshot.MoonEnabled = profile.MoonEnabled;
            snapshot.MoonDirection = profile.GetMoonDirection();
            snapshot.MoonColor = profile.MoonColor;
            snapshot.MoonIntensity = profile.MoonEnabled
                ? profile.MoonIntensity * profile.GetMoonPhaseBrightness()
                    / 14f * HorizonVisibility(snapshot.MoonDirection.y) : 0f;
            snapshot.AmbientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            Color baseSkyAmb = Color.Lerp(new Color(0.05f, 0.07f, 0.12f),
                Color.Lerp(new Color(0.34f, 0.27f, 0.25f), new Color(0.48f, 0.60f, 0.75f), warm), day);
            Color cobaltTwilightSky = new Color(0.11f, 0.20f, 0.40f);
            Color warmTwilightEquator = new Color(0.28f, 0.18f, 0.17f);
            snapshot.AmbientSkyColor = Color.Lerp(baseSkyAmb, cobaltTwilightSky, twilightBand * 0.72f);
            snapshot.AmbientEquatorColor = Color.Lerp(snapshot.AmbientSkyColor * 0.6f, warmTwilightEquator, twilightBand * 0.65f);
            snapshot.AmbientGroundColor = new Color(0.12f, 0.13f, 0.15f) * Mathf.Lerp(0.18f, 1f, Mathf.Max(day, twilightBand * 0.35f));
            snapshot.AmbientIntensity = 1f;
            if (profile.MoonEnabled)
            {
                float solarWeight = day * Mathf.Clamp01(profile.SunIntensity / 14f);
                Color solarAmbient = Color.Lerp(new Color(0.34f, 0.27f, 0.25f),
                    new Color(0.48f, 0.60f, 0.75f), warm) * solarWeight;
                Color lunarAmbient = profile.MoonColor * snapshot.MoonIntensity * 0.35f;
                snapshot.AmbientSkyColor = solarAmbient + lunarAmbient;
                snapshot.AmbientEquatorColor = snapshot.AmbientSkyColor * 0.6f;
                snapshot.AmbientGroundColor = new Color(0.12f, 0.13f, 0.15f) * solarWeight
                    + lunarAmbient * 0.15f;
            }
            snapshot.SelectMainLight();
            return snapshot;
        }

        private static float HorizonVisibility(float elevationCosine)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.015f, 0.02f, elevationCosine));
        }

        private void SelectMainLight()
        {
            float sunEnergy = SunIntensity * SunColor.grayscale;
            float moonEnergy = MoonEnabled ? MoonIntensity * MoonColor.grayscale : 0f;
            MainLightIsMoon = moonEnergy > sunEnergy;
            MainLightDirection = MainLightIsMoon ? MoonDirection : SunDirection;
            MainLightColor = MainLightIsMoon ? MoonColor : SunColor;
            MainLightIntensity = MainLightIsMoon ? MoonIntensity : SunIntensity;
        }

        private static CloudSkyLightingSnapshot CaptureEnvironment()
        {
            return new CloudSkyLightingSnapshot
            {
                AmbientMode = RenderSettings.ambientMode,
                AmbientSkyColor = RenderSettings.ambientSkyColor,
                AmbientEquatorColor = RenderSettings.ambientEquatorColor,
                AmbientGroundColor = RenderSettings.ambientGroundColor,
                AmbientIntensity = RenderSettings.ambientIntensity,
                ReflectionIntensity = RenderSettings.reflectionIntensity,
                ReflectionBounces = RenderSettings.reflectionBounces,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogDensity = RenderSettings.fogDensity,
                FogStartDistance = RenderSettings.fogStartDistance,
                FogEndDistance = RenderSettings.fogEndDistance
            };
        }

        public void Apply(Light sun, bool applyFog = false)
        {
            if (RenderSettings.ambientMode != AmbientMode)
                RenderSettings.ambientMode = AmbientMode;
            if (RenderSettings.ambientSkyColor != AmbientSkyColor)
                RenderSettings.ambientSkyColor = AmbientSkyColor;
            if (RenderSettings.ambientEquatorColor != AmbientEquatorColor)
                RenderSettings.ambientEquatorColor = AmbientEquatorColor;
            if (RenderSettings.ambientGroundColor != AmbientGroundColor)
                RenderSettings.ambientGroundColor = AmbientGroundColor;
            if (!Mathf.Approximately(RenderSettings.ambientIntensity, AmbientIntensity))
                RenderSettings.ambientIntensity = AmbientIntensity;
            if (!Mathf.Approximately(RenderSettings.reflectionIntensity, ReflectionIntensity))
                RenderSettings.reflectionIntensity = ReflectionIntensity;
            if (RenderSettings.reflectionBounces != ReflectionBounces)
                RenderSettings.reflectionBounces = ReflectionBounces;
            if (sun != null)
            {
                // Version 1 stores only a solar light; never reinterpret its fields as lunar.
                bool hasMainLight = Version >= 2 && MainLightDirection.sqrMagnitude > 0.000001f;
                Vector3 direction = hasMainLight ? MainLightDirection : SunDirection;
                Quaternion rotation = Quaternion.LookRotation(-direction);
                Color color = hasMainLight ? MainLightColor : SunColor;
                float intensity = hasMainLight ? MainLightIntensity : SunIntensity;
                if (sun.transform.rotation != rotation) sun.transform.rotation = rotation;
                if (sun.color != color) sun.color = color;
                if (!Mathf.Approximately(sun.intensity, intensity)) sun.intensity = intensity;
                if (RenderSettings.sun != sun) RenderSettings.sun = sun;
            }
            if (!applyFog)
                return;
            RenderSettings.fog = Fog;
            RenderSettings.fogMode = FogMode;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.fogStartDistance = FogStartDistance;
            RenderSettings.fogEndDistance = FogEndDistance;
        }
    }

    public static class CloudSkyCubemapBaker
    {
        public const string DisplayShaderName = "CloudSky/BIRP/Baked Sky";

        [Serializable]
        private sealed class MaterialPropertyRecord
        {
            public string Name;
            public string Type;
            public float Number;
            public Vector4 Vector;
            public Color Color;
            public string TexturePath;
            public string TextureGuid;
            public string TextureName;
            public Vector2 TextureScale;
            public Vector2 TextureOffset;
        }

        [Serializable]
        private sealed class FaceRecord
        {
            public string Face;
            public float MaximumRadiance;
            public float AverageLuminance;
        }

        [Serializable]
        private sealed class BakeManifest
        {
            public int Version = 1;
            public string GeneratedUtc;
            public string UnityVersion;
            public string GraphicsDevice;
            public string GraphicsApi;
            public string ColorSpace;
            public string SourceMaterialPath;
            public string SourceMaterialGuid;
            public string SourceShader;
            public string ProfilePath;
            public string ProfileGuid;
            public string ConfigurationJson;
            public string CloudFamilyProfileData;
            public string CloudFamilyProfileSourceGuid;
            public CloudSkyCloudBodyMaterial.FrozenRecord CloudBody;
            public string[] SourceKeywords;
            public MaterialPropertyRecord[] SourceProperties;
            public int FaceSize;
            public bool Mipmaps;
            public int ViewSamples;
            public int SunSamples;
            public int AtmosphereSamples;
            public Vector3 ObservationPosition;
            public float FrozenAnimationSeconds;
            public float DisplayExposure;
            public bool DisplayToneMap;
            public string TextureFormat;
            public long EstimatedTextureBytes;
            public string Cubemap;
            public string DisplayMaterial;
            public string LinearLightingMaterial;
            public string LightingSettings;
            public FaceRecord[] Faces;
            public string[] Boundaries = {
                "Linear HDR radiance, without display exposure or tone mapping.",
                "The display material restores the source exposure and tone curve.",
                "The linear lighting material does not apply the display tone curve.",
                "Static sky: cloud motion and observer translation parallax are not retained.",
                "Scene geometry is excluded; scene reflection captures and lightmaps are separate.",
                "Unity export evidence does not constitute VRChat client or HMD acceptance."
            };
        }

        public static CloudSkyBakeResult Bake(Material snapshot, CloudSkyBakeSettings settings,
            string folder, string name, Func<int, int, bool> progress = null)
        {
            Validate(snapshot, settings);
            settings = FreezeSettings(settings);
            folder = ValidateFolder(folder);
            name = SanitizeName(name);
            float exposure = settings.Exposure >= 0f ? settings.Exposure : snapshot.GetFloat("_Exposure");
            bool toneMap = settings.ToneMap ?? snapshot.GetFloat("_ToneMap") > 0.5f;
            if (!IsFinite(exposure) || exposure < 0f)
                throw new ArgumentException("Display exposure must be a finite non-negative number.");

            var result = new CloudSkyBakeResult
            {
                Lighting = settings.Lighting ?? CloudSkyLightingSnapshot.Capture(snapshot)
            };
            Material frozen = null;
            Cubemap cubemap = null;
            GameObject cameraObject = null;
            RenderTexture target = null;
            Texture2D readback = null;
            Texture2D frozenFamilyProfile = null;
            Texture3D frozenCloudBody = null;
            List<Texture> frozenReferenceClouds = null;
            List<Texture> frozenUdsClouds = null;
            Texture2D frozenAuroraRamp = null;
            RenderTexture temporarySpectralTransmittance = null;
            RenderTexture temporarySpectralMultiScattering = null;
            CloudSkyNightCloudLighting nightCloudLighting = null;
            RenderTexture previousActive = RenderTexture.active;
            float previousMirror = Shader.GetGlobalFloat("_VRChatMirrorMode");
            float previousCamera = Shader.GetGlobalFloat("_VRChatCameraMode");
            bool previousSrgbWrite = GL.sRGBWrite;
            bool ownsProgress = progress == null && settings.ShowProgress && !Application.isBatchMode;
            BakeManifest manifest = CreateManifest(snapshot, settings, exposure, toneMap, null);

            try
            {
                frozen = new Material(snapshot) { name = "CloudSky HDR Capture", hideFlags = HideFlags.HideAndDontSave };
                frozenFamilyProfile = CloudSkyCloudFamilyProfile.FreezeTexture(frozen);
                frozenCloudBody = CloudSkyCloudBodyMaterial.FreezeTexture(frozen);
                frozenReferenceClouds = CloudSkyReferenceClouds.FreezeTextures(frozen);
                frozenUdsClouds = CloudSkyUdsClouds.FreezeTextures(frozen);
                if (frozen.HasProperty("_AuroraRampTex")
                    && frozen.GetTexture("_AuroraRampTex") is Texture2D auroraRamp
                    && !AssetDatabase.Contains(auroraRamp))
                {
                    frozenAuroraRamp = Object.Instantiate(auroraRamp);
                    frozenAuroraRamp.hideFlags = HideFlags.HideAndDontSave;
                    frozen.SetTexture("_AuroraRampTex", frozenAuroraRamp);
                }
                if (frozen.GetFloat("_AtmosphereModel") > 0.5f)
                {
                    Texture spectral = frozen.GetTexture("_SpectralTransmittanceLUT");
                    if (spectral == null || spectral.width <= 4)
                    {
                        temporarySpectralTransmittance = CloudSkyPreviewRenderer.CreateSpectralTransmittance(frozen);
                        spectral = temporarySpectralTransmittance;
                        frozen.SetTexture("_SpectralTransmittanceLUT", spectral);
                    }
                    if (frozen.HasProperty("_SpectralMultiScatteringLUT"))
                    {
                        Texture multi = frozen.GetTexture("_SpectralMultiScatteringLUT");
                        if (multi == null || multi.width <= 4)
                        {
                            temporarySpectralMultiScattering = CloudSkyPreviewRenderer.CreateSpectralMultiScattering(frozen, spectral);
                            frozen.SetTexture("_SpectralMultiScatteringLUT", temporarySpectralMultiScattering);
                        }
                    }
                }
                manifest.CloudBody = CloudSkyCloudBodyMaterial.Describe(frozen);
                if (IsCancelled(0, settings, progress, ownsProgress))
                    return Cancelled(result);

                frozen.SetFloat("_Exposure", 1f);
                frozen.SetFloat("_DebugView", 0f);
                CloudSkyBuilder.SetFeature(frozen, "_ToneMap", "_CLOUDSKY_TONEMAP", false);
                frozen.SetFloat("_ViewSteps", settings.ViewSamples);
                frozen.SetFloat("_LightSteps", settings.SunSamples);
                frozen.SetFloat("_SkySteps", settings.AtmosphereSamples);
                // Bake owns a fresh cache; never depend on a preview RT's lifetime or animation frame.
                nightCloudLighting = new CloudSkyNightCloudLighting();
                nightCloudLighting.Update(frozen);
                ShaderUtil.CompilePass(frozen, 0, true);

                Shader.SetGlobalFloat("_VRChatMirrorMode", 0f);
                Shader.SetGlobalFloat("_VRChatCameraMode", 0f);
                GL.sRGBWrite = false;

                cubemap = new Cubemap(settings.FaceSize, TextureFormat.RGBAHalf, settings.GenerateMipmaps)
                {
                    name = name + " HDR",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = settings.GenerateMipmaps ? FilterMode.Trilinear : FilterMode.Bilinear
                };
                target = new RenderTexture(settings.FaceSize, settings.FaceSize, 24,
                    RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "CloudSky HDR Capture",
                    hideFlags = HideFlags.HideAndDontSave,
                    dimension = TextureDimension.Cube,
                    useMipMap = false,
                    autoGenerateMips = false,
                    antiAliasing = 1
                };
                if (!target.Create())
                    throw new InvalidOperationException("Could not allocate the HDR cubemap render target.");

                readback = new Texture2D(settings.FaceSize, settings.FaceSize, TextureFormat.RGBAHalf, false, true)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                cameraObject = new GameObject("CloudSky Sky-Only HDR Capture") { hideFlags = HideFlags.HideAndDontSave };
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.cullingMask = 0;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 200000f;
                camera.allowHDR = true;
                camera.allowMSAA = false;
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                camera.transform.position = settings.ObservationPosition;
                cameraObject.AddComponent<Skybox>().material = frozen;

                var faces = new FaceRecord[6];
                float maximum = 0f;
                for (int faceIndex = 0; faceIndex < 6; faceIndex++)
                {
                    if (!camera.RenderToCubemap(target, 1 << faceIndex))
                        throw new InvalidOperationException("Unity could not render cubemap face " + faceIndex + ".");

                    CubemapFace face = (CubemapFace)faceIndex;
                    Graphics.SetRenderTarget(target, 0, face);
                    readback.ReadPixels(new Rect(0, 0, settings.FaceSize, settings.FaceSize), 0, 0, false);
                    readback.Apply(false, false);
                    Color[] pixels = readback.GetPixels();
                    faces[faceIndex] = AnalyzeFace(face, pixels);
                    maximum = Mathf.Max(maximum, faces[faceIndex].MaximumRadiance);
                    cubemap.SetPixels(pixels, face, 0);

                    if (IsCancelled(faceIndex + 1, settings, progress, ownsProgress))
                        return Cancelled(result);
                }
                if (maximum < 0.00001f)
                    throw new InvalidOperationException("The captured sky is black; no output was saved.");
                cubemap.Apply(settings.GenerateMipmaps, false);

                manifest.Faces = faces;
                result = SaveOutput(cubemap, result.Lighting, manifest, folder, name, exposure, toneMap);
                cubemap = null;
                return result;
            }
            finally
            {
                RenderTexture.active = previousActive;
                GL.sRGBWrite = previousSrgbWrite;
                Shader.SetGlobalFloat("_VRChatMirrorMode", previousMirror);
                Shader.SetGlobalFloat("_VRChatCameraMode", previousCamera);
                if (cameraObject != null)
                    Object.DestroyImmediate(cameraObject);
                if (target != null)
                {
                    target.Release();
                    Object.DestroyImmediate(target);
                }
                if (readback != null)
                    Object.DestroyImmediate(readback);
                if (nightCloudLighting != null)
                    nightCloudLighting.Dispose();
                if (frozenFamilyProfile != null)
                    Object.DestroyImmediate(frozenFamilyProfile);
                if (frozenCloudBody != null)
                    Object.DestroyImmediate(frozenCloudBody);
                if (frozenReferenceClouds != null)
                    foreach (Texture texture in frozenReferenceClouds) Object.DestroyImmediate(texture);
                if (frozenUdsClouds != null)
                    foreach (Texture texture in frozenUdsClouds) Object.DestroyImmediate(texture);
                if (frozenAuroraRamp != null)
                    Object.DestroyImmediate(frozenAuroraRamp);
                if (temporarySpectralTransmittance != null)
                {
                    temporarySpectralTransmittance.Release();
                    Object.DestroyImmediate(temporarySpectralTransmittance);
                }
                if (temporarySpectralMultiScattering != null)
                {
                    temporarySpectralMultiScattering.Release();
                    Object.DestroyImmediate(temporarySpectralMultiScattering);
                }
                if (frozen != null)
                    Object.DestroyImmediate(frozen);
                if (cubemap != null && !AssetDatabase.Contains(cubemap))
                    Object.DestroyImmediate(cubemap);
                if (ownsProgress)
                    EditorUtility.ClearProgressBar();
            }
        }

        private static CloudSkyBakeResult SaveOutput(Cubemap cubemap, CloudSkyLightingSnapshot lighting,
            BakeManifest manifest, string folder, string name, float exposure, bool toneMap)
        {
            Shader displayShader = Shader.Find(DisplayShaderName);
            Shader lightingShader = Shader.Find("Skybox/Cubemap");
            if (displayShader == null || lightingShader == null)
                throw new InvalidOperationException("CloudSky baked display shader or Unity Skybox/Cubemap shader is missing.");

            CloudSkyBuilder.EnsureFolder(folder);
            string finalFolder = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name);
            string stagingName = "CloudSky_Staging_" + Guid.NewGuid().ToString("N");
            string stagingFolder = folder + "/" + stagingName;
            string createdGuid = AssetDatabase.CreateFolder(folder, stagingName);
            if (string.IsNullOrEmpty(createdGuid))
                throw new IOException("Could not create the temporary bake folder.");

            Material display = null;
            Material linearLighting = null;
            bool committed = false;
            try
            {
                string cubeName = "SkyHDR.asset";
                string materialName = "Sky.mat";
                string lightingMaterialName = "SkyLinearLighting.mat";
                string lightingName = "Lighting.json";
                string manifestName = "Bake.json";
                AssetDatabase.CreateAsset(cubemap, stagingFolder + "/" + cubeName);

                display = new Material(displayShader) { name = name + " Sky" };
                display.SetTexture("_Tex", cubemap);
                display.SetFloat("_Exposure", exposure);
                CloudSkyBuilder.SetFeature(display, "_ToneMap", "_CLOUDSKY_TONEMAP", toneMap);
                AssetDatabase.CreateAsset(display, stagingFolder + "/" + materialName);

                linearLighting = new Material(lightingShader) { name = name + " Linear Lighting" };
                linearLighting.SetTexture("_Tex", cubemap);
                linearLighting.SetColor("_Tint", Color.gray);
                linearLighting.SetFloat("_Exposure", 1f);
                linearLighting.SetFloat("_Rotation", 0f);
                AssetDatabase.CreateAsset(linearLighting, stagingFolder + "/" + lightingMaterialName);

                manifest.Cubemap = cubeName;
                manifest.DisplayMaterial = materialName;
                manifest.LinearLightingMaterial = lightingMaterialName;
                manifest.LightingSettings = lightingName;
                File.WriteAllText(stagingFolder + "/" + lightingName, JsonUtility.ToJson(lighting, true));
                File.WriteAllText(stagingFolder + "/" + manifestName, JsonUtility.ToJson(manifest, true));
                AssetDatabase.ImportAsset(stagingFolder + "/" + lightingName, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(stagingFolder + "/" + manifestName, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.SaveAssets();

                string moveError = AssetDatabase.MoveAsset(stagingFolder, finalFolder);
                if (!string.IsNullOrEmpty(moveError))
                    throw new IOException("Could not commit the baked sky: " + moveError);
                committed = true;
                return new CloudSkyBakeResult
                {
                    Folder = finalFolder,
                    CubemapPath = finalFolder + "/" + cubeName,
                    MaterialPath = finalFolder + "/" + materialName,
                    LightingMaterialPath = finalFolder + "/" + lightingMaterialName,
                    LightingPath = finalFolder + "/" + lightingName,
                    ManifestPath = finalFolder + "/" + manifestName,
                    Cubemap = cubemap,
                    Material = display,
                    LightingMaterial = linearLighting,
                    Lighting = lighting
                };
            }
            finally
            {
                // Only this invocation's newly created staging folder can be removed.
                if (!committed && AssetDatabase.AssetPathToGUID(stagingFolder) == createdGuid)
                    AssetDatabase.DeleteAsset(stagingFolder);
                if (!committed && display != null && !AssetDatabase.Contains(display))
                    Object.DestroyImmediate(display);
                if (!committed && linearLighting != null && !AssetDatabase.Contains(linearLighting))
                    Object.DestroyImmediate(linearLighting);
            }
        }

        private static BakeManifest CreateManifest(Material source, CloudSkyBakeSettings settings,
            float exposure, bool toneMap, FaceRecord[] faces)
        {
            string materialPath = AssetDatabase.GetAssetPath(source);
            string profilePath = settings.ProfilePath ?? string.Empty;
            return new BakeManifest
            {
                GeneratedUtc = DateTime.UtcNow.ToString("O"),
                UnityVersion = Application.unityVersion,
                GraphicsDevice = SystemInfo.graphicsDeviceName,
                GraphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                ColorSpace = QualitySettings.activeColorSpace.ToString(),
                SourceMaterialPath = materialPath,
                SourceMaterialGuid = AssetDatabase.AssetPathToGUID(materialPath),
                SourceShader = source.shader.name,
                ProfilePath = profilePath,
                ProfileGuid = AssetDatabase.AssetPathToGUID(profilePath),
                ConfigurationJson = settings.ConfigurationJson ?? string.Empty,
                CloudFamilyProfileData = source.GetTag(CloudSkyCloudFamilyProfile.DataTag, false, ""),
                CloudFamilyProfileSourceGuid = source.GetTag(CloudSkyCloudFamilyProfile.AssetTag, false, ""),
                SourceKeywords = source.shaderKeywords,
                SourceProperties = RecordProperties(source),
                FaceSize = settings.FaceSize,
                Mipmaps = settings.GenerateMipmaps,
                ViewSamples = settings.ViewSamples,
                SunSamples = settings.SunSamples,
                AtmosphereSamples = settings.AtmosphereSamples,
                ObservationPosition = settings.ObservationPosition,
                FrozenAnimationSeconds = source.GetFloat("_CloudTime"),
                DisplayExposure = exposure,
                DisplayToneMap = toneMap,
                TextureFormat = TextureFormat.RGBAHalf.ToString(),
                EstimatedTextureBytes = EstimateBytes(settings.FaceSize, settings.GenerateMipmaps),
                Faces = faces
            };
        }

        private static MaterialPropertyRecord[] RecordProperties(Material source)
        {
            var records = new List<MaterialPropertyRecord>();
            for (int index = 0; index < ShaderUtil.GetPropertyCount(source.shader); index++)
            {
                string name = ShaderUtil.GetPropertyName(source.shader, index);
                ShaderUtil.ShaderPropertyType type = ShaderUtil.GetPropertyType(source.shader, index);
                var record = new MaterialPropertyRecord { Name = name, Type = type.ToString() };
                switch (type)
                {
                    case ShaderUtil.ShaderPropertyType.Color:
                        record.Color = source.GetColor(name);
                        break;
                    case ShaderUtil.ShaderPropertyType.Vector:
                        record.Vector = source.GetVector(name);
                        break;
                    case ShaderUtil.ShaderPropertyType.TexEnv:
                        Texture texture = source.GetTexture(name);
                        record.TexturePath = texture != null ? AssetDatabase.GetAssetPath(texture) : string.Empty;
                        record.TextureGuid = AssetDatabase.AssetPathToGUID(record.TexturePath);
                        record.TextureName = texture != null ? texture.name : string.Empty;
                        record.TextureScale = source.GetTextureScale(name);
                        record.TextureOffset = source.GetTextureOffset(name);
                        break;
                    default:
                        record.Number = source.GetFloat(name);
                        break;
                }
                records.Add(record);
            }
            return records.ToArray();
        }

        private static FaceRecord AnalyzeFace(CubemapFace face, Color[] pixels)
        {
            double luminance = 0;
            float maximum = 0;
            foreach (Color pixel in pixels)
            {
                if (!IsFinite(pixel.r) || !IsFinite(pixel.g) || !IsFinite(pixel.b)
                    || pixel.r < -0.0001f || pixel.g < -0.0001f || pixel.b < -0.0001f)
                    throw new InvalidOperationException("Cubemap face " + face + " contains invalid HDR values.");
                maximum = Mathf.Max(maximum, Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b)));
                luminance += pixel.r * 0.2126 + pixel.g * 0.7152 + pixel.b * 0.0722;
            }
            return new FaceRecord
            {
                Face = face.ToString(),
                MaximumRadiance = maximum,
                AverageLuminance = (float)(luminance / pixels.Length)
            };
        }

        private static bool IsCancelled(int completedFaces, CloudSkyBakeSettings settings,
            Func<int, int, bool> progress, bool ownsProgress)
        {
            if (progress != null)
                return progress(completedFaces, 6);
            return ownsProgress && EditorUtility.DisplayCancelableProgressBar("CloudSky HDR Bake",
                "Capturing sky only: face " + completedFaces + " / 6",
                completedFaces / 6f);
        }

        private static CloudSkyBakeResult Cancelled(CloudSkyBakeResult result)
        {
            result.Cancelled = true;
            return result;
        }

        private static void Validate(Material source, CloudSkyBakeSettings settings)
        {
            if (source == null || source.shader == null || source.shader.name != CloudSkyBuilder.ShaderName)
                throw new ArgumentException("Select a CloudSky physical sky snapshot.");
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            if (QualitySettings.activeColorSpace != ColorSpace.Linear)
                throw new InvalidOperationException("HDR sky export requires the project's Linear color space.");
            if (!source.shader.isSupported || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                throw new InvalidOperationException("The active graphics device does not support this HDR sky capture.");
            if (settings.FaceSize < 16 || settings.FaceSize > 4096 || !Mathf.IsPowerOfTwo(settings.FaceSize))
                throw new ArgumentException("Cubemap face size must be a power of two from 16 through 4096.");
            if (settings.ViewSamples < 16 || settings.ViewSamples > 512
                || settings.SunSamples < 2 || settings.SunSamples > 64
                || settings.AtmosphereSamples < 4 || settings.AtmosphereSamples > 64)
                throw new ArgumentException("Capture quality settings are outside the supported shader ranges.");
            if (!IsFinite(source.GetFloat("_CloudTime")) || source.GetFloat("_CloudTime") < 0f)
                throw new ArgumentException("Freeze the animation clock before baking (_CloudTime must be non-negative).");
            CloudSkyCloudBodyMaterial.Validate(source);
            if (!IsFinite(settings.ObservationPosition.x) || !IsFinite(settings.ObservationPosition.y)
                || !IsFinite(settings.ObservationPosition.z))
                throw new ArgumentException("The observation position must contain finite coordinates.");
            bool usesLegacyProceduralClouds = !source.IsKeywordEnabled("_CLOUDSKY_UDS_NATIVE")
                && !source.IsKeywordEnabled("_CLOUDSKY_CLOUD_BODY")
                && !source.IsKeywordEnabled("_CLOUDSKY_REFERENCE_CLOUDS")
                && source.GetFloat("_CloudShape") >= -0.5f;
            if (usesLegacyProceduralClouds)
            {
                foreach (string property in new[] { "_ShapeTex", "_DetailTex", "_WeatherTex", "_CloudProfileTex" })
                    if (source.GetTexture(property) == null)
                        throw new ArgumentException("The sky snapshot is missing " + property + ".");
            }
            if (source.GetFloat("_AtmosphereModel") < 0.5f)
            {
                foreach (string property in new[] { "_AtmosphereTransmittanceLUT", "_AtmosphereMultipleScatteringLUT" })
                    if (source.GetTexture(property) == null)
                        throw new ArgumentException("The sky snapshot is missing " + property + ".");
            }
            if (!source.IsKeywordEnabled("_CLOUDSKY_DYNAMIC_SKY") && source.GetTexture("_SkyViewLUT") == null)
                throw new ArgumentException("The sky snapshot has no sky-view LUT.");
        }

        private static string ValidateFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
                throw new ArgumentException("Choose an output folder beneath Assets.");
            folder = folder.Replace('\\', '/').TrimEnd('/');
            if (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException("The output folder must be beneath this project's Assets folder.");
            foreach (string part in folder.Split('/'))
                if (part == "." || part == ".." || string.IsNullOrWhiteSpace(part))
                    throw new ArgumentException("The output folder contains an invalid path component.");
            return folder;
        }

        private static string SanitizeName(string name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "CloudSky" : name.Trim();
            foreach (char invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');
            name = name.TrimEnd('.', ' ');
            return string.IsNullOrEmpty(name) ? "CloudSky" : name;
        }

        private static CloudSkyBakeSettings FreezeSettings(CloudSkyBakeSettings settings)
        {
            return new CloudSkyBakeSettings
            {
                FaceSize = settings.FaceSize,
                ViewSamples = settings.ViewSamples,
                SunSamples = settings.SunSamples,
                AtmosphereSamples = settings.AtmosphereSamples,
                ObservationPosition = settings.ObservationPosition,
                GenerateMipmaps = settings.GenerateMipmaps,
                ShowProgress = settings.ShowProgress,
                Exposure = settings.Exposure,
                ToneMap = settings.ToneMap,
                ProfilePath = settings.ProfilePath,
                ConfigurationJson = settings.ConfigurationJson,
                Lighting = settings.Lighting == null ? null
                    : JsonUtility.FromJson<CloudSkyLightingSnapshot>(JsonUtility.ToJson(settings.Lighting))
            };
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static long EstimateBytes(int faceSize, bool mipmaps)
        {
            long pixels = 0;
            int size = faceSize;
            do
            {
                pixels += (long)size * size * 6;
                size /= 2;
            } while (mipmaps && size > 0);
            return pixels * 8;
        }
    }
}
