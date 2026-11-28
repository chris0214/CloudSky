using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    internal sealed class CloudSkyLiveShadows : IDisposable
    {
        private const int MapSize = 256;
        private const CameraEvent VolumeEvent = CameraEvent.BeforeForwardAlpha;
        private static readonly int FlareVisibility = Shader.PropertyToID("_CloudSkyFlareVisibility");
        private readonly MeshRenderer ground;
        private readonly MaterialPropertyBlock original = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly CloudSkyPreviewCompilation compilation = new CloudSkyPreviewCompilation();
        private readonly Dictionary<Camera, CommandBuffer> cameras = new Dictionary<Camera, CommandBuffer>();
        private readonly HashSet<Camera> addedDepth = new HashSet<Camera>();
        private Material shadow;
        private RenderTexture map;
        private Texture2D heights;
        private RenderTexture cookie;
        private Light cookieLight;
        private float originalCookieSize;
        private Material volumeSky;
        private bool volumeActive;
        private bool flareActive;

        public bool Pending { get; private set; }

        public CloudSkyLiveShadows(MeshRenderer ground)
        {
            this.ground = ground;
            if (ground == null) return;
            ground.GetPropertyBlock(original);
            ground.GetPropertyBlock(properties);
        }

        public bool OwnsCookie(Light light) => light != null && cookieLight == light
            && cookie != null && light.cookie == cookie;

        public void Update(Material sky, Vector3 observer, float strength, bool volume,
            float sceneStrength = 0f, float sceneWidth = 20000f, float haze = 0.35f)
        {
            Pending = false;
            Vector4 flare = sky.GetVector("_LensFlare");
            Vector3 sunDirection = ((Vector3)sky.GetVector("_SunDirection")).normalized;
            bool wantsVolume = volume && haze > 0f && sunDirection.y > 0f
                && sky.GetFloat("_AtmosphereModel") > 0.5f
                && (sky.IsKeywordEnabled(CloudSkyUdsClouds.Keyword)
                    || sky.IsKeywordEnabled(CloudSkyProfile.AnvilKeyword));
            bool wantsFlare = flare.z > 0.5f && flare.x > 0f && sunDirection.y > 0f;
            Light sun = RenderSettings.sun;
            bool wantsCookie = ground == null && sceneStrength > 0f && sun != null
                && sun.type == LightType.Directional && sunDirection.y > 0f
                && Vector3.Dot(sunDirection, -sun.transform.forward) >= 0.9999f
                && (sun.cookie == null || OwnsCookie(sun));
            if (!wantsCookie || sun != cookieLight) RestoreCookie();
            bool wantsMap = ground != null && strength > 0f;
            bool drawVolume = false;
            bool drawFlare = false;
            if (wantsMap || wantsVolume || wantsCookie || wantsFlare)
            {
                if (shadow == null)
                    shadow = new Material(CloudSkyGroundShadowReview.RequireShader(CloudSkyGroundShadowReview.ShadowShader))
                        { hideFlags = HideFlags.HideAndDontSave };
                CloudSkyGroundShadowReview.ConfigureShadowMaterial(shadow, sky, observer);
                if (wantsMap)
                {
                    Pending = !compilation.PassReady(shadow, 0);
                    if (!Pending) RenderMap();
                }
                if (wantsVolume && !Pending)
                {
                    drawVolume = compilation.PassReady(shadow, 1);
                    Pending = !drawVolume;
                }
                if (wantsCookie && !Pending)
                {
                    Pending = !compilation.PassReady(shadow, 2);
                    if (!Pending) RenderCookie(sun, sceneStrength, sceneWidth);
                }
                if (wantsFlare && !Pending)
                {
                    drawFlare = compilation.PassReady(shadow, 3) && compilation.PassReady(shadow, 4);
                    Pending = !drawFlare;
                }
            }
            SetVolumeSky(drawVolume ? sky : null, Mathf.Clamp(haze, 0f, 2f));
            SetCameraEffects(drawVolume, drawFlare);
            if (ground != null)
            {
                properties.SetTexture("_GroundShadowMap", map != null ? (Texture)map : Texture2D.whiteTexture);
                properties.SetFloat(CloudSkyGroundShadowReview.Strength, strength);
                ground.SetPropertyBlock(properties);
            }
        }

        private void SetVolumeSky(Material sky, float haze)
        {
            if (volumeSky != null && volumeSky != sky) volumeSky.SetFloat("_CloudSkyShaftHaze", 0f);
            volumeSky = sky;
            if (sky == null) return;
            sky.SetFloat("_CloudSkyShaftHaze", haze);
            shadow.SetFloat("_CloudSkyShaftHaze", haze);
        }

        private void RenderMap()
        {
            if (map == null)
            {
                heights = CloudSkyGroundShadowReview.BuildHeightMap(MapSize);
                map = new RenderTexture(MapSize, MapSize, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "CloudSky Live Ground Transmittance",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
            }
            shadow.SetFloat("_ShadowSteps", 64);
            shadow.SetTexture("_GroundHeight", heights);
            shadow.SetVector("_GroundShadowBounds", CloudSkyGroundShadowReview.BoundsXZ);
            BlitLinear(map, 0);
        }

        private void RenderCookie(Light sun, float strength, float width)
        {
            if (cookie == null)
            {
                cookie = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "CloudSky Directional Shadow",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
            }
            if (cookieLight != sun)
            {
                originalCookieSize = sun.cookieSize;
                cookieLight = sun;
            }
            width = Mathf.Clamp(width, 1000f, 100000f);
            shadow.SetVector("_CloudSkyCookieCenter", sun.transform.position);
            shadow.SetVector("_CloudSkyCookieRight", sun.transform.right * width);
            shadow.SetVector("_CloudSkyCookieUp", sun.transform.up * width);
            shadow.SetFloat("_CloudSkyCookieStrength", Mathf.Clamp01(strength));
            BlitLinear(cookie, 2);
            sun.cookie = cookie;
            sun.cookieSize = width;
        }

        private void RestoreCookie()
        {
            if (cookieLight != null && OwnsCookie(cookieLight))
            {
                cookieLight.cookie = null;
                cookieLight.cookieSize = originalCookieSize;
            }
            cookieLight = null;
        }

        private void BlitLinear(RenderTexture target, int pass)
        {
            bool srgb = GL.sRGBWrite;
            RenderTexture previous = RenderTexture.active;
            try
            {
                GL.sRGBWrite = false;
                Graphics.Blit(null, target, shadow, pass);
            }
            finally
            {
                GL.sRGBWrite = srgb;
                RenderTexture.active = previous;
            }
        }

        private void SetCameraEffects(bool volume, bool flare)
        {
            if (volumeActive == volume && flareActive == flare) return;
            bool wasActive = volumeActive || flareActive;
            volumeActive = volume;
            flareActive = flare;
            if (volume || flare)
            {
                if (!wasActive) Camera.onPreCull += PrepareCamera;
                return;
            }
            Camera.onPreCull -= PrepareCamera;
            foreach (var item in cameras)
            {
                if (item.Key != null)
                {
                    item.Key.RemoveCommandBuffer(VolumeEvent, item.Value);
                    if (addedDepth.Contains(item.Key)) item.Key.depthTextureMode &= ~DepthTextureMode.Depth;
                }
                item.Value.Release();
            }
            cameras.Clear();
            addedDepth.Clear();
        }

        private void PrepareCamera(Camera camera)
        {
            if (camera.cameraType != CameraType.SceneView && camera.cameraType != CameraType.Game) return;
            if (camera.cameraType == CameraType.Game
                && (camera.cullingMask == 0 || (camera.gameObject.hideFlags & HideFlags.HideAndDontSave) != 0))
                return;
            if (!cameras.TryGetValue(camera, out CommandBuffer buffer))
            {
                buffer = new CommandBuffer { name = "CloudSky Camera Effects" };
                cameras.Add(camera, buffer);
                camera.AddCommandBuffer(VolumeEvent, buffer);
            }
            if ((camera.depthTextureMode & DepthTextureMode.Depth) == 0)
            {
                addedDepth.Add(camera);
                camera.depthTextureMode |= DepthTextureMode.Depth;
            }
            buffer.Clear();
            if (volumeActive) PrepareVolume(camera, buffer);
            if (flareActive) PrepareFlare(camera, buffer);
        }

        private void PrepareVolume(Camera camera, CommandBuffer buffer)
        {
            Vector3 bottomLeft = camera.ViewportToWorldPoint(new Vector3(0f, 0f, 1f));
            Vector3 bottomRight = camera.ViewportToWorldPoint(new Vector3(1f, 0f, 1f));
            Vector3 topLeft = camera.ViewportToWorldPoint(new Vector3(0f, 1f, 1f));
            buffer.SetGlobalVector("_CloudSkyViewBottomLeft", bottomLeft);
            buffer.SetGlobalVector("_CloudSkyViewRight", bottomRight - bottomLeft);
            buffer.SetGlobalVector("_CloudSkyViewUp", topLeft - bottomLeft);
            Vector3 position = camera.transform.position;
            Vector3 forward = camera.transform.forward;
            buffer.SetGlobalVector("_CloudSkyViewOrigin",
                new Vector4(position.x, position.y, position.z, camera.orthographic ? 1f : 0f));
            buffer.SetGlobalVector("_CloudSkyViewForward", forward);
            buffer.SetGlobalVector("_CloudSkyViewClips", new Vector4(camera.nearClipPlane, camera.farClipPlane, 0f, 0f));
            buffer.Blit(Texture2D.blackTexture, BuiltinRenderTextureType.CameraTarget, shadow, 1);
        }

        private void PrepareFlare(Camera camera, CommandBuffer buffer)
        {
            if (camera.orthographic || (camera.cameraType == CameraType.Game && camera.clearFlags != CameraClearFlags.Skybox))
                return;
            Vector3 eye = camera.transform.position;
            Vector3 sun = camera.WorldToViewportPoint(eye + (Vector3)shadow.GetVector("_SunDirection") * 1000f);
            if (sun.z <= 0f || sun.x <= 0f || sun.x >= 1f || sun.y <= 0f || sun.y >= 1f)
                return;
            buffer.SetGlobalVector("_CloudSkyFlareSun", new Vector4(sun.x, sun.y, camera.aspect, 0f));
            buffer.SetGlobalVector("_CloudSkyFlareEye", eye);
            buffer.GetTemporaryRT(FlareVisibility, 1, 1, 0, FilterMode.Point, RenderTextureFormat.ARGB32);
            buffer.Blit(Texture2D.blackTexture, FlareVisibility, shadow, 3);
            buffer.Blit(Texture2D.blackTexture, BuiltinRenderTextureType.CameraTarget, shadow, 4);
            buffer.ReleaseTemporaryRT(FlareVisibility);
        }

        public void Dispose()
        {
            SetCameraEffects(false, false);
            SetVolumeSky(null, 0f);
            RestoreCookie();
            if (ground != null) ground.SetPropertyBlock(original.isEmpty ? null : original);
            compilation.Dispose();
            if (map != null) { map.Release(); Object.DestroyImmediate(map); }
            if (heights != null) Object.DestroyImmediate(heights);
            if (cookie != null) { cookie.Release(); Object.DestroyImmediate(cookie); }
            if (shadow != null) Object.DestroyImmediate(shadow);
        }
    }
}
