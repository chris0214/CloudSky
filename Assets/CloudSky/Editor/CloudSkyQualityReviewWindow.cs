using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace CloudSky.Editor
{
    internal sealed class CloudSkyQualityReviewWindow : EditorWindow
    {
        private const int FrameWidth = 960;
        private const int FrameHeight = 540;

        private readonly CloudSkyPreviewCompilation compilation = new CloudSkyPreviewCompilation();
        private CloudSkyPreviewRenderer renderer;
        private CloudSkyProfile profile;
        private Vector3 observer;
        private Quaternion viewRotation;
        private float verticalFov;
        private double nextCompilationCheck;
        private GameObject cameraObject;
        private RenderTexture frame;
        private Texture2D image;
        private CloudSkyCloudFamilyProfile cloudFamily;
        private bool rendering;
        private bool awaitingReadback;
        private bool ready;
        private string error;

        internal static void Open(CloudSkyProfile frozenProfile, Vector3 observationPosition,
            Quaternion rotation, float fieldOfView)
        {
            if (frozenProfile == null || EditorUtility.IsPersistent(frozenProfile) || !frozenProfile.HasMaterialSnapshot)
                throw new ArgumentException("Quality review requires a temporary profile snapshot.", nameof(frozenProfile));

            var window = GetWindow<CloudSkyQualityReviewWindow>(true, "完整画质快照");
            if (window.rendering)
            {
                DestroyImmediate(frozenProfile);
                return;
            }
            window.minSize = new Vector2(480, 270);
            window.BeginCapture(frozenProfile, observationPosition, rotation, fieldOfView);
        }

        private void BeginCapture(CloudSkyProfile frozenProfile, Vector3 observationPosition,
            Quaternion rotation, float fieldOfView)
        {
            ReleaseCapture();
            profile = frozenProfile;
            if (profile.CloudFamilyProfile != null)
            {
                cloudFamily = Instantiate(profile.CloudFamilyProfile);
                cloudFamily.hideFlags = HideFlags.HideAndDontSave;
                profile.CloudFamilyProfile = cloudFamily;
            }
            observer = observationPosition;
            viewRotation = rotation;
            verticalFov = Mathf.Clamp(fieldOfView, 1f, 179f);
            nextCompilationCheck = 0d;
            error = null;
            EditorApplication.update += UpdateCapture;
            Repaint();
        }

        private void UpdateCapture()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            try
            {
                if (rendering)
                {
                    if (awaitingReadback)
                        return;
                }
                else
                {
                    double now = EditorApplication.timeSinceStartup;
                    if (now < nextCompilationCheck)
                        return;
                    nextCompilationCheck = now + 0.1d;
                    if (!compilation.Prepare(profile))
                        return;
                    RenderFrame();
                    rendering = true;
#if UNITY_2023_2_OR_NEWER
                    bool supportsReadback = SystemInfo.IsFormatSupported(frame.graphicsFormat, GraphicsFormatUsage.ReadPixels);
#else
                    bool supportsReadback = SystemInfo.IsFormatSupported(frame.graphicsFormat, FormatUsage.ReadPixels);
#endif
                    if (SystemInfo.supportsAsyncGPUReadback && supportsReadback)
                        WaitForFrame();
                    else
                        ReadFrame();
                    Repaint();
                    return;
                }

                ReleaseInputs();
                ReleaseFrame(frame);
                frame = null;
                rendering = false;
                ready = image != null;
                Repaint();
            }
            catch (Exception exception)
            {
                ReleaseCapture();
                error = exception.Message;
                Debug.LogException(exception);
                Repaint();
            }
        }

        private void WaitForFrame()
        {
            RenderTexture submittedFrame = frame;
            awaitingReadback = true;
            try
            {
                AsyncGPUReadback.Request(submittedFrame, 0, GraphicsFormat.R16G16B16A16_SFloat, request =>
                {
                    if (submittedFrame != frame)
                    {
                        ReleaseFrame(submittedFrame);
                        return;
                    }
                    awaitingReadback = false;
                    try
                    {
                        if (request.hasError)
                            throw new InvalidOperationException("无法读取完整画质评图。");
                        image = CreateImage();
                        image.LoadRawTextureData(request.GetData<byte>());
                        image.Apply(false, false);
                    }
                    catch (Exception exception)
                    {
                        ReleaseCapture();
                        error = exception.Message;
                        Debug.LogException(exception);
                        Repaint();
                    }
                });
            }
            catch
            {
                awaitingReadback = false;
                throw;
            }
        }

        private static Texture2D CreateImage()
        {
            return new Texture2D(FrameWidth, FrameHeight, TextureFormat.RGBAHalf, false, true)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private void ReadFrame()
        {
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = frame;
                image = CreateImage();
                image.ReadPixels(new Rect(0f, 0f, FrameWidth, FrameHeight), 0, 0, false);
                image.Apply(false, false);
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private void RenderFrame()
        {
            cameraObject = new GameObject("CloudSky Quality Review Camera") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture previous = RenderTexture.active;
            try
            {
                renderer = new CloudSkyPreviewRenderer();
                Material sky = renderer.Update(profile, false, observer, profile.EffectiveAtmosphereSamples);
                frame = new RenderTexture(FrameWidth, FrameHeight, 24, RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Linear)
                {
                    name = "CloudSky Quality Review",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (!frame.Create())
                    throw new InvalidOperationException("无法创建完整画质评图。");

                Camera camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.cullingMask = 0;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 200000f;
                camera.allowHDR = true;
                camera.allowMSAA = false;
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                camera.aspect = (float)FrameWidth / FrameHeight;
                camera.fieldOfView = verticalFov;
                camera.transform.SetPositionAndRotation(observer, viewRotation);
                camera.targetTexture = frame;
                cameraObject.AddComponent<Skybox>().material = sky;
                camera.Render();
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private void OnGUI()
        {
            if (ready && image != null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, position.width, position.height), image, ScaleMode.ScaleToFit, false);
                return;
            }

            if (!string.IsNullOrEmpty(error))
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                return;
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(rendering ? "正在渲染完整画质评图…" : profile != null ? "正在准备完整画质评图…" : "暂无评图",
                EditorStyles.centeredGreyMiniLabel);
            GUILayout.FlexibleSpace();
        }

        private void OnDisable()
        {
            ReleaseCapture();
        }

        private void ReleaseInputs()
        {
            EditorApplication.update -= UpdateCapture;
            if (cameraObject != null)
                DestroyImmediate(cameraObject);
            cameraObject = null;
            compilation.Dispose();
            renderer?.Dispose();
            renderer = null;
            if (profile != null)
                DestroyImmediate(profile);
            if (cloudFamily != null)
                DestroyImmediate(cloudFamily);
            profile = null;
            cloudFamily = null;
        }

        private void ReleaseCapture()
        {
            ReleaseInputs();
            // A pending GPU readback releases its frame in the callback.
            if (!awaitingReadback && frame != null)
                ReleaseFrame(frame);
            frame = null;
            if (image != null)
                DestroyImmediate(image);
            image = null;
            awaitingReadback = false;
            rendering = false;
            ready = false;
        }

        private static void ReleaseFrame(RenderTexture texture)
        {
            texture.Release();
            DestroyImmediate(texture);
        }
    }
}
