using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    [CustomPropertyDrawer(typeof(CloudSkyCumulusGroup.Cloud))]
    internal sealed class CloudSkyCumulusPlacementDrawer : PropertyDrawer
    {
        private static readonly string[] Properties = { "Position", "WidthDepth", "Height", "BaseOffset", "Crowns", "Density" };
        private static readonly GUIContent[] Labels =
        {
            new GUIContent("位置 X / Z（米）"), new GUIContent("宽度 / 纵深（米）"),
            new GUIContent("高度（米）"), new GUIContent("云底偏移（米）"),
            new GUIContent("主要云瓣"), new GUIContent("浓淡")
        };

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (property.isExpanded)
                foreach (string name in Properties)
                    height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(name))
                        + EditorGUIUtility.standardVerticalSpacing;
            return height;
        }

        public override void OnGUI(Rect rect, SerializedProperty property, GUIContent label)
        {
            using (new EditorGUI.PropertyScope(rect, label, property))
            {
                rect.height = EditorGUIUtility.singleLineHeight;
                Vector2 position = property.FindPropertyRelative("Position").vector2Value;
                property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded,
                    $"{label.text}  ({position.x:0}, {position.y:0})", true);
                if (!property.isExpanded) return;
                using (new EditorGUI.IndentLevelScope())
                {
                    for (int i = 0; i < Properties.Length; ++i)
                    {
                        var field = property.FindPropertyRelative(Properties[i]);
                        rect.y += rect.height + EditorGUIUtility.standardVerticalSpacing;
                        rect.height = EditorGUI.GetPropertyHeight(field);
                        EditorGUI.PropertyField(rect, field, Labels[i]);
                    }
                }
            }
        }
    }

    [CustomEditor(typeof(CloudSkyCumulusGroup))]
    internal sealed class CloudSkyCumulusGroupEditor : UnityEditor.Editor
    {
        internal const string PresetFolder = "Assets/CloudSky/Profiles/OriginalCumulus";
        internal const string StarterPath = PresetFolder + "/FairWeatherCumulusRecipe.asset";
        internal const string StarterSkyPath = PresetFolder + "/FairWeatherCumulusSky.asset";
        internal static readonly Vector3 Observer = new Vector3(0f, 1.7f, 0f);
        internal static readonly Quaternion ReviewRotation = Quaternion.Euler(-18f, 0f, 0f);
        private int selectedCloud = -1;

        private static void OpenRecipe()
        {
            var recipe = EnsureStarterRecipe();
            Selection.activeObject = recipe;
            EditorGUIUtility.PingObject(recipe);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            Draw("Seed", "形态种子");
            Draw("CloudBase", "云底高度（米）");
            Draw("Footprint", "云团宽深倍率");
            Draw("Thickness", "厚度倍率");
            Draw("Billows", "云瓣起伏");
            Draw("Erosion", "薄边侵蚀");
            Draw("BaseSoftness", "云底过渡（米）");
            Draw("OpticalDensity", "整体浓淡");
            Draw("Resolution", "体积纹理分辨率");
            DrawLayout((CloudSkyCumulusGroup)target);
            Draw("Clouds", "云团布局（世界坐标，米）", true);
            if (selectedCloud >= 0)
            {
                var clouds = serializedObject.FindProperty("Clouds");
                if (selectedCloud < clouds.arraySize)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.PropertyField(clouds.GetArrayElementAtIndex(selectedCloud),
                        new GUIContent($"云团 {selectedCloud + 1}"), true);
                }
            }
            serializedObject.ApplyModifiedProperties();
            if (AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(StarterSkyPath) != null
                && GUILayout.Button("打开内置评图样板"))
                CloudSkyAuthoringWindow.OpenCloudReview(StarterSkyPath, Observer, ReviewRotation);
            if (!GUILayout.Button("生成新样板并打开 Sky Studio")) return;
            var recipe = (CloudSkyCumulusGroup)target;
            try
            {
                string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(recipe))?.Replace('\\', '/');
                if (string.IsNullOrEmpty(folder) || !folder.StartsWith("Assets", StringComparison.Ordinal))
                    folder = PresetFolder;
                AssetDatabase.SaveAssetIfDirty(recipe);
                string profilePath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{recipe.name}-Sky.asset");
                GenerateProfile(recipe, profilePath, progress =>
                    EditorUtility.DisplayCancelableProgressBar("原创晴天积云", "生成三维密度", progress));
                CloudSkyAuthoringWindow.OpenCloudReview(profilePath, Observer, ReviewRotation);
            }
            catch (OperationCanceledException)
            {
                Debug.Log("CloudSky: 已取消原创积云生成。");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorUtility.DisplayDialog("原创积云生成失败", error.Message, "关闭");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        private void DrawLayout(CloudSkyCumulusGroup recipe)
        {
            EditorGUILayout.LabelField("云团俯视布局", EditorStyles.boldLabel);
            Rect panel = GUILayoutUtility.GetRect(100f, 145f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(panel, new Color(0.12f, 0.17f, 0.22f));
            if (recipe.Clouds == null || recipe.Clouds.Length == 0) return;

            Vector2 minimum = Vector2.zero, maximum = Vector2.zero;
            foreach (var cloud in recipe.Clouds)
            {
                if (cloud == null) continue;
                Vector2 radius = cloud.WidthDepth * (recipe.Footprint * 0.5f);
                minimum = Vector2.Min(minimum, cloud.Position - radius);
                maximum = Vector2.Max(maximum, cloud.Position + radius);
            }
            Vector2 span = maximum - minimum;
            float scale = Mathf.Min((panel.width - 24f) / Mathf.Max(span.x, 100f),
                (panel.height - 24f) / Mathf.Max(span.y, 100f));
            if (scale <= 0f) return;
            Vector2 center = (minimum + maximum) * 0.5f;
            Vector2 Plot(Vector2 world) => panel.center + new Vector2(world.x - center.x, center.y - world.y) * scale;
            Vector2 observer = Plot(Vector2.zero);
            EditorGUI.DrawRect(new Rect(observer.x - 2f, observer.y - 2f, 4f, 4f), new Color(1f, 0.76f, 0.36f));
            var entries = serializedObject.FindProperty("Clouds");
            for (int i = 0; i < recipe.Clouds.Length; ++i)
            {
                var cloud = recipe.Clouds[i];
                if (cloud == null) continue;
                Vector2 p = Plot(cloud.Position);
                Vector2 size = Vector2.Max(cloud.WidthDepth * (scale * recipe.Footprint), new Vector2(19f, 17f));
                Rect cell = new Rect(p - size * 0.5f, size);
                EditorGUI.DrawRect(cell, i == selectedCloud ? new Color(0.21f, 0.47f, 0.64f)
                    : new Color(0.28f, 0.37f, 0.45f));
                if (GUI.Button(cell, (i + 1).ToString(), EditorStyles.centeredGreyMiniLabel))
                {
                    selectedCloud = i;
                    entries.GetArrayElementAtIndex(i).isExpanded = true;
                }
            }
        }

        private void Draw(string name, string label, bool children = false)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(name), new GUIContent(label), children);
        }

        internal static CloudSkyCumulusGroup EnsureStarterRecipe()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<CloudSkyCumulusGroup>(StarterPath);
            if (recipe != null) return recipe;
            CloudSkyBuilder.EnsureFolder(PresetFolder);
            recipe = CreateInstance<CloudSkyCumulusGroup>();
            AssetDatabase.CreateAsset(recipe, StarterPath);
            AssetDatabase.SaveAssetIfDirty(recipe);
            return recipe;
        }

        internal static CloudSkyProfile GenerateProfile(CloudSkyCumulusGroup recipe, string profilePath,
            Func<float, bool> cancel = null)
        {
            if (AssetDatabase.LoadMainAssetAtPath(profilePath) != null || File.Exists(profilePath))
                throw new IOException("The target CloudSky profile already exists.");

            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/CloudSky/Presets/Day.mat");
            if (source == null) throw new InvalidOperationException("Missing CloudSky Day material.");
            Vector3 center = recipe.GetBounds().center;
            if (float.IsNaN(recipe.OpticalDensity) || float.IsInfinity(recipe.OpticalDensity))
                throw new ArgumentException("Cloud density must be finite.");
            string bodyPath = AssetDatabase.GenerateUniqueAssetPath(
                profilePath.Substring(0, profilePath.Length - ".asset".Length) + "-Density.asset");
            CloudSkyCloudBody body = recipe.Generate(cancel);
            try
            {
                body.name = Path.GetFileNameWithoutExtension(bodyPath);
                AssetDatabase.CreateAsset(body, bodyPath);
                AssetDatabase.AddObjectToAsset(body.DensityTexture, body);
                EditorUtility.SetDirty(body);
                AssetDatabase.SaveAssetIfDirty(body);
                var profile = CloudSkyProfile.CreateFromMaterial(source, profilePath);
                profile.CloudBody = body;
                profile.CloudBodyEnabled = true;
                profile.CloudBodyCenter = center;
                profile.CloudBodyRotation = 0f;
                profile.CloudBodyDensity = Mathf.Clamp(recipe.OpticalDensity, 0f, 4f);
                profile.CloudShapeMask = 0;
                profile.ReferenceCloudsEnabled = false;
                profile.ReferenceBackgroundClouds = false;
                profile.HighClouds = false;
                profile.HighCloudShapeMask = 0;
                profile.AnvilEnabled = false;
                profile.MoonEnabled = false;
                profile.StarsEnabled = false;
                profile.GalaxyEnabled = false;
                profile.SunMode = CloudSkySunMode.Manual;
                profile.ManualSunAzimuthDegrees = 315f;
                profile.ManualSunElevationDegrees = 40f;
                profile.AtmosphereModel = CloudSkyAtmosphereModel.SpectralMultipleScattering;
                profile.ToneMap = true;
                profile.Exposure = 0.73f;
                profile.Density = 1f;
                profile.InternalDiffusion = true;
                profile.DiffusionModel = CloudSkyDiffusionModel.SourceIntegral;
                profile.DiffuseIntensity = 0.03f;
                profile.DiffusionReferenceLength = 100f;
                profile.DiffusionHigherOrders = 0.25f;
                profile.ViewSamples = 256;
                profile.SunSamples = 24;
                profile.AnimationTimeSeconds = 0d;
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(profile);
                return profile;
            }
            catch
            {
                if (File.Exists(profilePath)) AssetDatabase.DeleteAsset(profilePath);
                if (AssetDatabase.Contains(body))
                {
                    if (!AssetDatabase.Contains(body.DensityTexture)) Object.DestroyImmediate(body.DensityTexture);
                    AssetDatabase.DeleteAsset(bodyPath);
                }
                else
                {
                    Object.DestroyImmediate(body.DensityTexture);
                    Object.DestroyImmediate(body);
                }
                throw;
            }
        }
    }
}
