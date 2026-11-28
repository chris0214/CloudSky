using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CloudSky.Editor
{
    /// <summary>
    /// CloudSky 天空材质检视面板（圆角深色主题 + 中/日/英三语 + 常用/底层双视图）。
    /// 不修改底层 Shader 属性名，确保 ShaderCache 与既有材质资产 100% 兼容。
    /// </summary>
    public sealed class CloudSkyMaterialEditor : ShaderGUI
    {
        private bool foldAtmosphere = true;
        private bool foldClouds = true;
        private bool foldCloudLighting = true;
        private bool foldCelestial = false;
        private bool foldRawProperties = false;

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material material = materialEditor.target as Material;
            if (material == null)
                return;

            bool volumetricMain = Mathf.RoundToInt(material.GetFloat("_CloudShape")) == 13
                || (material.HasProperty("_CloudShapeMask")
                    && material.GetFloat("_CloudShapeMask") >= 0f
                    && (Mathf.RoundToInt(material.GetFloat("_CloudShapeMask")) & CloudSkyProfile.UdsCloudMask) != 0);
            bool background = material.HasProperty("_ReferenceBackgroundEnabled")
                && material.GetFloat("_ReferenceBackgroundEnabled") > 0.5f;

            NNKCloudGuiStyle.DrawBrandHeader(
                CloudSkyLoc.Tr("物理光谱大气与三维体积云材质", "物理スペクトル大気・3D雲マテリアル", "Spectral Sky & 3D Volumetric Cloud Material"),
                volumetricMain ? CloudSkyLoc.Tr("三维立体云", "3D立体雲", "3D Clouds") : CloudSkyLoc.Tr("程序天空", "プロシージャル", "Procedural"),
                volumetricMain ? NNKCloudGuiStyle.AccentPrimary : NNKCloudGuiStyle.AccentGold,
                "Skybox");

            if (GraphicsSettings.currentRenderPipeline != null)
            {
                EditorGUILayout.HelpBox(
                    CloudSkyLoc.Tr("CloudSky 需要 Built-in Render Pipeline (BIRP)。",
                        "CloudSky には Built-in Render Pipeline (BIRP) が必要です。",
                        "CloudSky requires the Built-in Render Pipeline (BIRP)."),
                    MessageType.Error);
            }

            bool generated = !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material.GetTexture("_ShapeTex")));
            if (!generated)
            {
                EditorGUILayout.HelpBox(
                    CloudSkyLoc.Tr("缺少内置云噪声贴图，请点击下方按钮一键初始化。",
                        "内蔵ノイズテクスチャが未設定です。下のボタンで生成してください。",
                        "Built-in cloud noise textures are missing. Click below to initialize."),
                    MessageType.Warning);
                if (NNKCloudGuiStyle.DrawAccentButton(
                    CloudSkyLoc.Tr("生成内置贴图与默认预设", "内蔵テクスチャと標準プリセットを生成", "Generate Built-in Textures & Presets"),
                    NNKCloudGuiStyle.AccentGold, 26f))
                    CloudSkyBuilder.BuildAssets();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (NNKCloudGuiStyle.DrawAccentButton(
                    CloudSkyLoc.Tr("打开 CloudSky Studio 工作台", "CloudSky Studio を開く", "Open CloudSky Studio"),
                    NNKCloudGuiStyle.AccentPrimary, 28f))
                    CloudSkyAuthoringWindow.Open();
                if (NNKCloudGuiStyle.DrawSecondaryButton(
                    CloudSkyLoc.Content("3D 噪声工坊", "3Dノイズ工房", "3D Noise Lab"), 28f, 96f))
                    NNKCloudTextureBakerWindow.OpenStandaloneWindow();
            }
            GUILayout.Space(4f);

            EditorGUI.BeginChangeCheck();

            // 1. 核心大气、太阳与曝光
            if (NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("核心太阳、物理大气与曝光", "太陽・物理大気・露出", "Sun, Atmosphere & Exposure"),
                NNKCloudGuiStyle.AccentGold, ref foldAtmosphere))
            {
                DrawProp(materialEditor, properties, "_SunDirection", CloudSkyLoc.Tr("太阳方向向量", "太陽方向ベクトル", "Sun Direction"));
                DrawProp(materialEditor, properties, "_SunColor", CloudSkyLoc.Tr("太阳颜色", "太陽カラー", "Sun Color"));
                DrawProp(materialEditor, properties, "_SunIntensity", CloudSkyLoc.Tr("太阳能量", "太陽強度", "Sun Intensity"));
                DrawProp(materialEditor, properties, "_Exposure", CloudSkyLoc.Tr("显示曝光", "ベース露出", "Exposure"));
                DrawProp(materialEditor, properties, "_AirDensity", CloudSkyLoc.Tr("空气分子密度 (瑞利)", "空気分子密度", "Rayleigh Air Density"));
                DrawProp(materialEditor, properties, "_AerosolDensity", CloudSkyLoc.Tr("气溶胶雾霾浓度", "エアロゾル濃度", "Aerosol Haze"));
                DrawProp(materialEditor, properties, "_OzoneDensity", CloudSkyLoc.Tr("臭氧带吸收 (蓝调)", "オゾン吸収 (薄明)", "Ozone Absorption"));
                DrawProp(materialEditor, properties, "_DynamicAtmosphere", CloudSkyLoc.Tr("逐像素动态大气 (24h动画)", "ピクセル毎動的大気", "Per-Pixel Dynamic Sky"));
                NNKCloudGuiStyle.EndFoldoutCard();
            }

            // 2. 主云层与高空薄云
            if (NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("主云层与高空薄云", "メイン雲層・高層雲", "Primary & High Clouds"),
                NNKCloudGuiStyle.AccentSky, ref foldClouds))
            {
                DrawProp(materialEditor, properties, "_CloudBase", CloudSkyLoc.Tr("云底高度 (m)", "雲底高度 (m)", "Cloud Base (m)"));
                DrawProp(materialEditor, properties, "_CloudThickness", CloudSkyLoc.Tr("云层厚度 (m)", "雲層の厚さ (m)", "Cloud Thickness (m)"));
                DrawProp(materialEditor, properties, "_CloudTint", CloudSkyLoc.Tr("云体染色", "雲のカラー", "Cloud Tint"));
                DrawProp(materialEditor, properties, "_Wind", CloudSkyLoc.Tr("风场 (X/Z/速度/细节)", "風ベクトル", "Wind Vector"));
                DrawProp(materialEditor, properties, "_HighClouds", CloudSkyLoc.Tr("启用高空薄云", "高層雲を有効化", "Enable High Clouds"));
                DrawProp(materialEditor, properties, "_HighCloudCoverage", CloudSkyLoc.Tr("高云覆盖率", "高層雲カバー率", "High Cloud Coverage"));
                DrawProp(materialEditor, properties, "_HighCloudOpacity", CloudSkyLoc.Tr("高云不透明度", "高層雲の濃さ", "High Cloud Opacity"));
                DrawProp(materialEditor, properties, "_HighCloudLightResponse", CloudSkyLoc.Tr("高云受光响应", "高層雲の受光感度", "High Cloud Light Response"));
                DrawProp(materialEditor, properties, "_ViewSamples", CloudSkyLoc.Tr("视线采样步数", "視線サンプル数", "View Ray Samples"));
                DrawProp(materialEditor, properties, "_SunSamples", CloudSkyLoc.Tr("太阳采样步数", "太陽サンプル数", "Sun Light Samples"));
                NNKCloudGuiStyle.EndFoldoutCard();
            }

            // 3. 云层日夜受光
            if (NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("云层日夜受光", "雲の昼夜ライティング", "Day & Night Cloud Lighting"),
                NNKCloudGuiStyle.AccentNight, ref foldCloudLighting))
            {
                DrawProp(materialEditor, properties, "_SunCloudIntensity", CloudSkyLoc.Tr("太阳照云倍率", "太陽の雲照射", "Sun Cloud Intensity"));
                DrawProp(materialEditor, properties, "_AmbientIntensity", CloudSkyLoc.Tr("天空环境补光", "環境ライト強度", "Ambient Intensity"));
                DrawProp(materialEditor, properties, "_MoonCloudIntensity", CloudSkyLoc.Tr("月光照云倍率", "月光の雲照射", "Moon Cloud Intensity"));
                DrawProp(materialEditor, properties, "_NightCloudAmbient", CloudSkyLoc.Tr("上方夜空补光", "夜空アンビエント", "Night Top Ambient"));
                DrawProp(materialEditor, properties, "_NightCloudTopColor", CloudSkyLoc.Tr("夜空补光颜色", "夜空ライト色", "Night Top Color"));
                DrawProp(materialEditor, properties, "_CloudLightPollution", CloudSkyLoc.Tr("地面城市补光", "地上ライト強度", "Ground Light Pollution"));
                DrawProp(materialEditor, properties, "_NightCloudBottomColor", CloudSkyLoc.Tr("地面补光颜色", "地上ライト色", "Ground Light Color"));
                DrawProp(materialEditor, properties, "_AuroraCloudIntensity", CloudSkyLoc.Tr("极光照云倍率", "オーロラ照射", "Aurora Cloud Intensity"));
                DrawProp(materialEditor, properties, "_AirglowCloudIntensity", CloudSkyLoc.Tr("气辉照云倍率", "大気光照射", "Airglow Cloud Intensity"));
                NNKCloudGuiStyle.EndFoldoutCard();
            }

            // 4. 月亮、星空与极光
            if (NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("月亮、星空、银河与极光", "月・星空・天の川・オーロラ", "Moon, Stars, Galaxy & Aurora"),
                NNKCloudGuiStyle.AccentStorm, ref foldCelestial))
            {
                DrawProp(materialEditor, properties, "_MoonEnabled", CloudSkyLoc.Tr("启用月亮", "月を表示", "Enable Moon"));
                DrawProp(materialEditor, properties, "_MoonDiskIntensity", CloudSkyLoc.Tr("月面亮度", "月面の明るさ", "Moon Disk Brightness"));
                DrawProp(materialEditor, properties, "_StarsEnabled", CloudSkyLoc.Tr("启用星空", "星空を表示", "Enable Stars"));
                DrawProp(materialEditor, properties, "_StarIntensity", CloudSkyLoc.Tr("星光亮度", "星の明るさ", "Star Intensity"));
                DrawProp(materialEditor, properties, "_GalaxyEnabled", CloudSkyLoc.Tr("启用银河", "天の川を表示", "Enable Milky Way"));
                DrawProp(materialEditor, properties, "_GalaxyIntensity", CloudSkyLoc.Tr("银河亮度", "天の川の明るさ", "Galaxy Intensity"));
                DrawProp(materialEditor, properties, "_AuroraEnabled", CloudSkyLoc.Tr("启用极光", "オーロラを表示", "Enable Aurora"));
                DrawProp(materialEditor, properties, "_AuroraIntensity", CloudSkyLoc.Tr("极光亮度", "オーロラの明るさ", "Aurora Intensity"));
                NNKCloudGuiStyle.EndFoldoutCard();
            }

            // 5. 专家底层完整属性列表
            if (NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("底层全部 Shader 属性与贴图槽", "全シェーダープロパティ・テクスチャ枠", "All Raw Shader Properties"),
                NNKCloudGuiStyle.AccentTeal, ref foldRawProperties, "Advanced"))
            {
                base.OnGUI(materialEditor, System.Array.FindAll(properties,
                    property => !InactiveCloudControl(property.name, volumetricMain, background)));
                NNKCloudGuiStyle.EndFoldoutCard();
            }

            bool changed = EditorGUI.EndChangeCheck();
            bool stale = false;
            foreach (Object target in materialEditor.targets)
            {
                Material selected = (Material)target;
                SyncResolution(selected, "_ShapeTex", "_ShapeResolution");
                SyncResolution(selected, "_DetailTex", "_DetailResolution");
                bool warpEnabled = selected.IsKeywordEnabled("_CLOUDSKY_DETAIL_WARP");
                bool recessEnabled = selected.IsKeywordEnabled("_CLOUDSKY_MEDIUM_RECESS");
                bool defaultCloudsEnabled = selected.IsKeywordEnabled("_CLOUDSKY_DEFAULT_CLOUDS");
                CloudSkyBuilder.SyncCloudShapeSettings(selected);
                if (warpEnabled != selected.IsKeywordEnabled("_CLOUDSKY_DETAIL_WARP")
                    || recessEnabled != selected.IsKeywordEnabled("_CLOUDSKY_MEDIUM_RECESS")
                    || defaultCloudsEnabled != selected.IsKeywordEnabled("_CLOUDSKY_DEFAULT_CLOUDS"))
                    EditorUtility.SetDirty(selected);
                if (changed)
                {
                    CloudSkyBuilder.SyncMoonSettings(selected);
                    CloudSkyBuilder.SyncStarSettings(selected);
                }
                if (!CloudSkyBuilder.IsSkyLookupCurrent(selected))
                {
                    stale = true;
                    if (changed)
                    {
                        CloudSkyBuilder.SetFeature(selected, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", true);
                        if (selected.GetFloat("_AtmosphereModel") > 0.5f
                            && !CloudSkyBuilder.IsSpectralTransmittanceCurrent(selected))
                        {
                            selected.SetTexture("_SpectralTransmittanceLUT", null);
                            if (selected.HasProperty("_SpectralMultiScatteringLUT"))
                                selected.SetTexture("_SpectralMultiScatteringLUT", null);
                        }
                        EditorUtility.SetDirty(selected);
                    }
                }
            }

            if (stale)
            {
                EditorGUILayout.HelpBox(
                    CloudSkyLoc.Tr("当前大气参数与已保存的天空查表不一致；可点击下方「重建大气查表」固化保存。",
                        "大気パラメータと保存済みLUTが異なります。「大気LUTを再構築」で保存できます。",
                        "Atmosphere parameters differ from saved LUTs. Click 'Rebuild Sky LUTs' below to save."),
                    MessageType.Warning);
            }

            // 6. 场景快捷操作卡
            NNKCloudGuiStyle.BeginCard(
                CloudSkyLoc.Tr("场景快捷操作", "シーンクイック操作", "Scene Quick Actions"),
                NNKCloudGuiStyle.AccentEmerald, "Skybox");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (NNKCloudGuiStyle.DrawAccentButton(
                    CloudSkyLoc.Tr("重建大气查表", "大気LUTを再構築", "Rebuild Sky LUTs"),
                    NNKCloudGuiStyle.AccentPrimary, 26f))
                {
                    foreach (Object target in materialEditor.targets)
                        CloudSkyBuilder.RebuildSky((Material)target);
                }
                if (NNKCloudGuiStyle.DrawAccentButton(
                    CloudSkyLoc.Tr("设为当前场景 Skybox", "シーンのSkyboxに設定", "Set as Scene Skybox"),
                    NNKCloudGuiStyle.AccentEmerald, 26f))
                {
                    RenderSettings.skybox = material;
                    EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                }
            }
            GUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (RenderSettings.sun != null && NNKCloudGuiStyle.DrawSecondaryButton(
                    CloudSkyLoc.Content("同步场景太阳方向", "シーン太陽方向と同期", "Sync Scene Sun Dir"), 22f))
                {
                    foreach (Object target in materialEditor.targets)
                    {
                        Material selected = (Material)target;
                        Undo.RecordObject(selected, "Set CloudSky Sun");
                        selected.SetVector("_SunDirection", -RenderSettings.sun.transform.forward);
                        CloudSkyBuilder.RebuildSky(selected);
                    }
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(
                    CloudSkyLoc.Content("装配 3D 深度遮挡体", "3D深度オクルーダー配置", "Install Depth Occluder"), 22f))
                {
                    CloudSkyDepthVolumeSync.EnsureDepthVolumeInScene(material, markDirty: true);
                    CloudSkyDepthVolumeSync.SyncSceneDepthVolume(material);
                    SceneView.RepaintAll();
                }
            }
            NNKCloudGuiStyle.EndCard();
        }

        private static void DrawProp(MaterialEditor editor, MaterialProperty[] props, string name, string label)
        {
            MaterialProperty p = FindProperty(name, props, false);
            if (p != null)
                editor.ShaderProperty(p, label);
        }

        private static bool InactiveCloudControl(string name, bool volumetricMain, bool background)
        {
            if (volumetricMain && (name == "_Coverage" || name == "_Density" || name == "_Extinction"
                || name == "_BaseScale" || name == "_DetailScale" || name == "_DetailStrength"
                || name == "_CloudDevelopment" || name == "_BottomFlattening"
                || name == "_ShapeErosion" || name == "_HeightShear" || name == "_WeatherWorldSize"))
                return true;
            return background && name.StartsWith("_HighCloud", System.StringComparison.Ordinal)
                && name != "_HighCloudTint" && name != "_HighCloudLightResponse";
        }

        private static void SyncResolution(Material material, string textureProperty, string resolutionProperty)
        {
            Texture texture = material.GetTexture(textureProperty);
            if (texture == null || Mathf.Approximately(material.GetFloat(resolutionProperty), texture.width))
                return;
            Undo.RecordObject(material, "Update cloud noise resolution");
            material.SetFloat(resolutionProperty, texture.width);
            EditorUtility.SetDirty(material);
        }
    }
}
