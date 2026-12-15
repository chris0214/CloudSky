using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    // Editor-only, usable with any subset of the packages. The optional Udon
    // proxies are inspected through their serialized fields, with no SDK reference.
    public static class CloudSkyWeatherCheck
    {
        internal const string RainType = "VRCRain.VRCRainWeatherController";
        internal const string SnowType = "VRCSnow.VRCSnowWeatherController";
        internal const string GlassKey = "_LinkVRCRainWeather";
        internal const string WaterKey = "_LinkVRCWeather";

        internal static bool IsFull(Material sky) =>
            sky && sky.HasProperty("_WeatherPrecip") && sky.HasProperty("_StormLightning");
        internal static bool IsLite(Material sky) =>
            sky && sky.HasProperty("_Cloud25DFormTex") && sky.HasProperty("_CloudCoverage");
        internal static bool IsLegacy(Material sky) => IsLite(sky) &&
            (!sky.HasProperty("_CloudSkyExplicitPrecip") || sky.GetFloat("_CloudSkyExplicitPrecip") <= 0.5f);

        internal static string LinkProperty(Material mat)
        {
            if (!mat || !mat.shader) return null;
            string shader = mat.shader.name;
            if (shader.StartsWith("VRChat/RainWindow/", StringComparison.Ordinal)) return GlassKey;
            return shader == "VRCWater/Surface" ? WaterKey : null;
        }

        [MenuItem("Tools/CloudSky/检查雨雪与水体联动", priority = 23)]
        public static void CheckScene()
        {
            int issues = Validate();
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("天气联动", issues == 0
                    ? "没有发现联动配置冲突。请进入播放模式检查实际天气。"
                    : $"有 {issues} 项配置需要检查。点击 Console 中的提示可以定位相关物体。", "确定");
        }

        public static int Validate()
        {
            int warnings = 0, rain = 0, snow = 0, panes = 0, surfaces = 0;
            var writers = new HashSet<Material>();
            var followers = new HashSet<Material>();
            var cameras = new List<Camera>();
            void Warn(string message, Object target)
            {
                warnings++;
                Debug.LogWarning("[CloudSky] " + message, target);
            }
            foreach (var behaviour in Object.FindObjectsOfType<MonoBehaviour>())
            {
                if (!behaviour || !behaviour.gameObject.activeInHierarchy) continue;
                string type = behaviour.GetType().FullName;
                bool isRain = type == RainType;
                if (!isRain && type != SnowType) continue;
                if (isRain) rain++; else snow++;
                if ((isRain ? rain : snow) > 1)
                    Warn("同类控制器有多个实例，会争用同一组全局天气参数。", behaviour);
                var fields = new SerializedObject(behaviour);
                var camera = fields.FindProperty("occlusionDepthCamera")?.objectReferenceValue as Camera;
                if (camera && fields.FindProperty("useOverheadOcclusion")?.boolValue == true)
                    cameras.Add(camera);
                int mode = fields.FindProperty("cloudSkySyncMode")?.intValue ?? 0;
                if (mode == 0) continue;
                var sky = fields.FindProperty("linkedSkyMaterial")?.objectReferenceValue as Material;
                if (!sky) sky = RenderSettings.skybox;
                if (!IsFull(sky) && !IsLite(sky))
                {
                    Warn("请指定实时 CloudSky 或 CloudSkyLite 天空材质。静态烘焙天空无法提供雨雪量。", behaviour);
                    continue;
                }
                if (mode == 1 && !writers.Add(sky))
                    Warn("两个控制器同时改写同一片天空。建议把雨雪都设为跟随天空（模式 2）。", behaviour);
                if (mode == 2)
                {
                    if (followers.Add(sky) && IsLegacy(sky))
                        Warn("Lite 正按云量推算降水。雨雪同时使用时请开启「独立设置雨雪量」。", sky);
                    if (followers.Count > 1)
                        Warn("雨和雪跟随不同的天空材质。需要一起切换时请清空各自的 Linked Sky Material。", behaviour);
                }
            }
            foreach (var renderer in Object.FindObjectsOfType<Renderer>())
            {
                if (!renderer.enabled) continue;
                foreach (var mat in renderer.sharedMaterials)
                {
                    string key = LinkProperty(mat);
                    if (key == null) continue;
                    bool pane = key == GlassKey;
                    int layer = renderer.gameObject.layer;
                    if (cameras.Exists(cam => (cam.cullingMask & (1 << layer)) != 0))
                        Warn(pane ? "屋顶相机会拍到透明雨窗。请将玻璃移到 TransparentFX 层，玻璃顶另配遮挡网格。"
                            : "屋顶相机会拍到水面。请将水面移到 Water 层并检查相机遮罩。", renderer);
                    if (!mat.HasProperty(key))
                    {
                        Warn("材质缺少天气联动开关，请检查插件版本。", mat);
                        continue;
                    }
                    if (mat.GetFloat(key) <= 0.5f) continue;
                    if (pane) panes++; else surfaces++;
                    if (rain == 0 && (pane || snow == 0))
                        Warn(pane ? "场景中没有心雨控制器，雨窗会使用手动雨量。"
                            : "场景中没有雨雪控制器，水面会使用原有波纹。", renderer);
                }
            }
            Debug.Log($"[CloudSky] 心雨 {rain}，凛冬 {snow}，已联动雨窗 {panes}，已联动水面 {surfaces}，配置提示 {warnings}。");
            return warnings;
        }
    }
}
