using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CloudSky.Editor
{
    /// <summary>
    /// NNK-Cloud V11 独立净室 GPU 程序化云贴图烘焙配置。
    /// </summary>
    [Serializable]
    public sealed class NNKCloudTextureBakerConfig
    {
        public const string DefaultFolder = "Assets/CloudSky/Generated/NNKCloud";
        public const string DefaultSourcesPath = DefaultFolder + "/NNKCloudSources.asset";

        public string outputFolder = DefaultFolder;
        public string prefix3D = "T3D_NNK_";
        public string prefix2D = "T2D_NNK_";
        public string profileAssetName = "DA_NNK_CloudProfile.asset";
        public string paintAssetName = "T2D_NNK_CloudPaintTarget.asset";

        public int seed = 1337;

        // 1. FormationVolume (3D)
        public int formationResIndex = 1; // 0: 128x128x64 (~4.6MB), 1: 256x256x128 (~38MB 推荐), 2: 512x512x128 (~154MB 超清)
        public int formPeriodXY = 4;
        public int formPeriodZ = 2;
        public float flowWarpStrength = 0.50f;
        public float formContrast = 1.00f;
        public float maxFormationR = 0.844f;

        // 2. 3D_Cells (3D, V15 高清极性: 0=实心云肉, 1=内凹缝隙)
        public int cellsResIndex = 2; // 0: 64^3 (~1.2MB), 1: 128^3 (~9.6MB), 2: 256^3 (~77MB 高清默认), 3: 512^3 (~614MB 超级高清)
        public int cellsPeriod = 2;
        public float cellsMipSharpen = 0.12f;

        // 2.5 ScShape (3D, Sky Creator 净室 6km 造型体积: R=Perlin-Worley, GBA=3倍频反相Worley)
        public int scShapeResIndex = 1; // 0: 64^3 (~1.2 MB 轻量), 1: 128^3 (~9.6 MB 高清默认), 2: 256^3 (~77 MB 超级高清)
        public int scShapePeriod = 2;

        // 3. 辅助 2D 贴图分辨率
        public int tex2DResIndex = 1; // 0: 256x256, 1: 512x512 (推荐)

        public int FormationXY => formationResIndex <= 0 ? 128 : (formationResIndex == 1 ? 256 : 512);
        public int FormationZ => formationResIndex <= 0 ? 64 : 128;
        public int CellsSize => cellsResIndex <= 0 ? 64 : (cellsResIndex == 1 ? 128 : (cellsResIndex == 2 ? 256 : 512));
        public int ScShapeSize => scShapeResIndex <= 0 ? 64 : (scShapeResIndex == 1 ? 128 : 256);
        public int Tex2DSize => tex2DResIndex == 0 ? 256 : 512;

        public string FormationPath => CombineAssetPath(outputFolder, prefix3D + "FormationVolume.asset");
        public string CellsPath => CombineAssetPath(outputFolder, prefix3D + "3DCells.asset");
        public string ScShapePath => CombineAssetPath(outputFolder, prefix3D + "ScShape.asset");
        public string ProfileDataPath => CombineAssetPath(outputFolder, profileAssetName);
        public string ProfileTexPath => CombineAssetPath(outputFolder, prefix2D + "CloudProfileLUT.asset");
        public string OvercastTurbPath => CombineAssetPath(outputFolder, prefix2D + "OvercastTurbulence.asset");
        public string SupercellCurlPath => CombineAssetPath(outputFolder, prefix2D + "SupercellCurl.asset");
        public string HighCloudsPath => CombineAssetPath(outputFolder, prefix2D + "HighClouds.asset");
        public string CloudPaintPath => CombineAssetPath(outputFolder, paintAssetName);

        public static string CombineAssetPath(string folder, string fileName)
        {
            string clean = string.IsNullOrEmpty(folder) ? "Assets" : folder.Replace('\\', '/').TrimEnd('/');
            return clean + "/" + fileName;
        }
    }

    public struct NNKCloudBakedTextureSet
    {
        public Texture3D formationVolume;
        public Texture3D cellsVolume;
        public Texture3D scShapeVolume;
        public NNKCloudProfileAsset profileData;
        public Texture2D profileLUT;
        public Texture2D overcastTurbulence;
        public Texture2D supercellCurl;
        public Texture2D highClouds;
        public Texture2D cloudPaint;
    }

    /// <summary>
    /// NNK-Cloud 独立 GPU 程序化云贴图工坊：
    /// - 可从菜单 Tools/NNK-Cloud/贴图生成工坊 独立打开，也无缝内嵌于 NNK-Cloud 主工作台的「贴图工坊」页签；
    /// - 100% 净室纯数学 GPU 分片烘焙（每批 16 层 Z 切片防 TDR），支持单张/全套生成、PNG 图包导出与 4 通道切片检视；
    /// - 同时内置 5 档 Cloud_Profile 曲线编辑台与俯视手绘云图画板（R 挖晴空洞 / G 铺积云 / B 造局部风暴）。
    /// </summary>
    public sealed class NNKCloudTextureBakerWindow : EditorWindow
    {
        private static Texture3D s_cachedPreviewVol;
        private static Color32[] s_cachedPreviewVolPixels;
        private static Hash128 s_cachedPreviewVolHash;

        private readonly NNKCloudTextureBakerConfig _config = new NNKCloudTextureBakerConfig();
        private ComputeShader _computeShader;
        private Vector2 _scrollPos;
        private int _previewTarget = 0;
        private int _previewChannel = 0;
        private float _previewSlice01 = 0.25f;
        private Texture2D _previewTex;

        [MenuItem("Tools/CloudSky/3D Cloud Noise Workshop", priority = -20)]
        public static void OpenStandaloneWindow()
        {
            var win = GetWindow<NNKCloudTextureBakerWindow>("CloudSky Noise Lab");
            win.minSize = new Vector2(468f, 640f);
            win.Show();
        }

        private void OnEnable()
        {
            if (_computeShader == null)
                _computeShader = FindDefaultComputeShader();
            RefreshPreview(_config, _previewTarget, _previewChannel, _previewSlice01, ref _previewTex);
        }

        private void OnDisable()
        {
            if (_previewTex != null)
            {
                DestroyImmediate(_previewTex);
                _previewTex = null;
            }
        }

        private void OnGUI()
        {
            NNKCloudGuiStyle.DrawBrandHeader(
                CloudSkyLoc.Tr("GPU 程序化三维/二维云噪声工坊", "GPU プロシージャル3D/2D雲ノイズ工房", "GPU Procedural 3D/2D Cloud Noise Lab"),
                _computeShader != null ? CloudSkyLoc.Tr("GPU 就绪", "GPU 準備完了", "GPU Ready") : CloudSkyLoc.Tr("缺少 ComputeShader", "ComputeShader 未設定", "Missing Compute"),
                _computeShader != null ? NNKCloudGuiStyle.AccentEmerald : NNKCloudGuiStyle.AccentWarn,
                "Noise Lab");

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            DrawEmbeddedBakerUI(
                _config,
                ref _computeShader,
                ref _previewTarget,
                ref _previewChannel,
                ref _previewSlice01,
                ref _previewTex,
                onTexturesBaked: set => SyncToDefaultSourcesAsset(set, _config),
                showStandaloneHeader: false);
            EditorGUILayout.EndScrollView();
        }

        public static void DrawEmbeddedBakerUI(
            NNKCloudTextureBakerConfig cfg,
            ref ComputeShader computeShader,
            ref int previewTarget,
            ref int previewChannel,
            ref float previewSlice01,
            ref Texture2D previewTex,
            Action<NNKCloudBakedTextureSet> onTexturesBaked,
            bool showStandaloneHeader = false)
        {
            if (computeShader == null)
                computeShader = FindDefaultComputeShader();

            if (showStandaloneHeader)
            {
                NNKCloudGuiStyle.DrawMutedNote(CloudSkyLoc.Tr(
                    "纯数学 GPU 分片烘焙（零外部版权资产，每批 16 层切片防超时），烘焙后自动热更新至当前 CloudSky 配置。",
                    "純数式GPU分割ベイク（外部アセット不使用）。完了後、現在の CloudSky 設定へ即時反映されます。",
                    "Pure procedural GPU sliced baking (zero external assets). Auto-binds to the active CloudSky profile."));
            }

            // --- A. 输出目标与源 ComputeShader ---
            NNKCloudGuiStyle.BeginCard("输出目录与生成器配置", NNKCloudGuiStyle.AccentTeal, "SM 5.0 GPU");
            computeShader = (ComputeShader)EditorGUILayout.ObjectField("Compute Shader", computeShader, typeof(ComputeShader), false);
            if (computeShader == null)
            {
                EditorGUILayout.HelpBox("未找到 NNKCloudNoiseGen.compute，请确认 Assets/CloudSky/Shaders/NNKCloudNoiseGen.compute 存在。", MessageType.Error);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                cfg.outputFolder = EditorGUILayout.TextField("输出目录 (Assets/...)", cfg.outputFolder);
                if (GUILayout.Button("选择", GUILayout.Width(48f)))
                {
                    string absStart = ToAbsoluteProjectPath(cfg.outputFolder);
                    string picked = EditorUtility.OpenFolderPanel("选择 CloudSky 贴图导出目录（需位于 Assets 内）", absStart, "");
                    if (!string.IsNullOrEmpty(picked))
                    {
                        string rel = ToRelativeAssetPath(picked);
                        if (!string.IsNullOrEmpty(rel))
                            cfg.outputFolder = rel;
                        else
                            EditorUtility.DisplayDialog("目录提示", "请选择当前 Unity 工程 Assets 目录内部的文件夹。", "确定");
                    }
                }
                if (GUILayout.Button("默认", GUILayout.Width(44f)))
                    cfg.outputFolder = NNKCloudTextureBakerConfig.DefaultFolder;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                cfg.prefix3D = EditorGUILayout.TextField("3D 前缀", cfg.prefix3D);
                cfg.prefix2D = EditorGUILayout.TextField("2D 前缀", cfg.prefix2D);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                cfg.seed = EditorGUILayout.IntField("全局随机种子 (Seed)", cfg.seed);
                if (GUILayout.Button("随机种子", GUILayout.Width(72f)))
                    cfg.seed = UnityEngine.Random.Range(1, 99999);
                if (GUILayout.Button("恢复 V11", GUILayout.Width(68f)))
                {
                    cfg.seed = 1337;
                    cfg.formPeriodXY = 4;
                    cfg.formPeriodZ = 2;
                    cfg.flowWarpStrength = 0.50f;
                    cfg.formContrast = 1.00f;
                    cfg.maxFormationR = 0.844f;
                    cfg.cellsPeriod = 2;
                    cfg.cellsMipSharpen = 0.12f;
                }
            }
            NNKCloudGuiStyle.EndCard();

            // --- B. FormationVolume ---
            NNKCloudGuiStyle.BeginCard("1 · FormationVolume（宏观连片云场 3D 体积）", NNKCloudGuiStyle.AccentSky,
                $"{cfg.FormationXY}×{cfg.FormationXY}×{cfg.FormationZ}");
            NNKCloudGuiStyle.DrawMutedNote("R = 7频段零裂缝流场 Perlin（峰值 ≤ 0.844 保 0 云清零） | G = 柔和高度微调 | B = 云底起伏");
            cfg.formationResIndex = EditorGUILayout.Popup("体积分辨率", cfg.formationResIndex,
                new[] { "128 × 128 × 64 (VR 轻量 ~4.6 MB)", "256 × 256 × 128 (标准推荐 ~38 MB)", "512 × 512 × 128 (超级高清 ~154 MB)" });
            cfg.formPeriodXY = EditorGUILayout.IntSlider("基础频段缩放 (4=标准连片)", cfg.formPeriodXY, 2, 6);
            cfg.formPeriodZ = EditorGUILayout.IntSlider("W 演化轴周期", cfg.formPeriodZ, 1, 6);
            cfg.flowWarpStrength = EditorGUILayout.Slider("流场弯折拉丝强度", cfg.flowWarpStrength, 0.10f, 1.00f);
            cfg.formContrast = EditorGUILayout.Slider("云峰对比度", cfg.formContrast, 0.70f, 1.60f);
            cfg.maxFormationR = EditorGUILayout.Slider("R 峰值上限 (≤0.844)", cfg.maxFormationR, 0.65f, 0.90f);
            using (new EditorGUI.DisabledScope(computeShader == null))
            {
                if (NNKCloudGuiStyle.DrawAccentButton("单独烘焙 FormationVolume", NNKCloudGuiStyle.AccentSky, 24f))
                {
                    var tex = BakeFormationVolume(computeShader, cfg);
                    AssetDatabase.SaveAssets();
                    onTexturesBaked?.Invoke(new NNKCloudBakedTextureSet { formationVolume = tex });
                    previewTarget = 0;
                    RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);
                }
            }
            NNKCloudGuiStyle.EndCard();

            // --- C. 3D_Cells ---
            NNKCloudGuiStyle.BeginCard("2 · 3D_Cells（宽带粉红 Worley FBM + 云砧 Curl 3D）", NNKCloudGuiStyle.AccentSky,
                $"{cfg.CellsSize}³");
            NNKCloudGuiStyle.DrawMutedNote("极性 0=实心云肉 1=内凹暗缝 | R=宽带粉红 Worley | G/B=域扭曲与 HF 遮罩 | A=云砧丝滑 3D Curl");
            cfg.cellsResIndex = EditorGUILayout.Popup("体积分辨率", cfg.cellsResIndex,
                new[] { "64 × 64 × 64 (VR 极轻 ~1.2 MB)", "128 × 128 × 128 (标准 ~9.6 MB)", "256 × 256 × 256 (高清默认 ~77 MB)", "512 × 512 × 512 (超级高清 ~614 MB)" });
            cfg.cellsPeriod = EditorGUILayout.IntSlider("宽带 Worley 基础周期", cfg.cellsPeriod, 2, 5);
            cfg.cellsMipSharpen = EditorGUILayout.Slider("Mip 温和防糊锐化", cfg.cellsMipSharpen, 0.0f, 0.30f);
            using (new EditorGUI.DisabledScope(computeShader == null))
            {
                if (NNKCloudGuiStyle.DrawAccentButton("单独烘焙 3D_Cells", NNKCloudGuiStyle.AccentSky, 24f))
                {
                    var tex = BakeCellsVolume(computeShader, cfg);
                    AssetDatabase.SaveAssets();
                    onTexturesBaked?.Invoke(new NNKCloudBakedTextureSet { cellsVolume = tex });
                    previewTarget = 1;
                    RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);
                }
            }
            NNKCloudGuiStyle.EndCard();

            // --- C.5 AirMassShape (6km 气团造型体积) ---
            NNKCloudGuiStyle.BeginCard("2.5 · AirMass_Shape3D（6km 多层气团造型体积）", NNKCloudGuiStyle.AccentSky,
                $"{cfg.ScShapeSize}³");
            NNKCloudGuiStyle.DrawMutedNote("R=Perlin-Worley 主云骨肉 | GBA=1x/2x/3x 反相 Worley FBM（专供多层气团云与砧状积雨云）");
            cfg.scShapeResIndex = EditorGUILayout.Popup("体积分辨率", cfg.scShapeResIndex,
                new[] { "64 × 64 × 64 (轻量 ~1.2 MB)", "128 × 128 × 128 (高清默认 ~9.6 MB)", "256 × 256 × 256 (超级高清 ~77 MB)" });
            cfg.scShapePeriod = EditorGUILayout.IntSlider("基础周期", cfg.scShapePeriod, 2, 4);
            using (new EditorGUI.DisabledScope(computeShader == null))
            {
                if (NNKCloudGuiStyle.DrawAccentButton("单独烘焙 AirMass_Shape3D", NNKCloudGuiStyle.AccentSky, 24f))
                {
                    var tex = BakeScShapeVolume(computeShader, cfg);
                    AssetDatabase.SaveAssets();
                    onTexturesBaked?.Invoke(new NNKCloudBakedTextureSet { scShapeVolume = tex });
                    previewTarget = 2;
                    RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);
                }
            }
            NNKCloudGuiStyle.EndCard();

            // --- D. 辅助 2D 贴图 ---
            NNKCloudGuiStyle.BeginCard("3 · 辅助 2D 贴图（Profile LUT / 阴天与4km湍流 / 50km四层气象图）", NNKCloudGuiStyle.AccentStorm,
                $"{cfg.Tex2DSize}²");
            cfg.tex2DResIndex = EditorGUILayout.Popup("2D 噪波分辨率", cfg.tex2DResIndex,
                new[] { "256 × 256 (轻量)", "512 × 512 (推荐)" });
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("烘焙 Profile LUT", GUILayout.Height(24f)))
                {
                    var pair = BakeCloudProfileLUT(cfg, resetCurvesToDefault: false);
                    AssetDatabase.SaveAssets();
                    onTexturesBaked?.Invoke(new NNKCloudBakedTextureSet { profileData = pair.data, profileLUT = pair.lut });
                    previewTarget = 3;
                    RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);
                }
                using (new EditorGUI.DisabledScope(computeShader == null))
                {
                    if (GUILayout.Button("烘焙 Turb2D", GUILayout.Height(24f)))
                    {
                        var tex = BakeOvercastTurbulence(computeShader, cfg);
                        AssetDatabase.SaveAssets();
                        onTexturesBaked?.Invoke(new NNKCloudBakedTextureSet { overcastTurbulence = tex });
                        previewTarget = 4;
                        RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);
                    }
                    if (GUILayout.Button("烘焙 ScWeather2D", GUILayout.Height(24f)))
                    {
                        var tex = BakeSupercellCurl(computeShader, cfg);
                        AssetDatabase.SaveAssets();
                        onTexturesBaked?.Invoke(new NNKCloudBakedTextureSet { supercellCurl = tex });
                        previewTarget = 5;
                        RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);
                    }
                    if (GUILayout.Button("烘焙 高云 2048²", GUILayout.Height(24f)))
                    {
                        var tex = BakeHighClouds2D(computeShader, cfg);
                        AssetDatabase.SaveAssets();
                        onTexturesBaked?.Invoke(new NNKCloudBakedTextureSet { highClouds = tex });
                    }
                }
            }
            NNKCloudGuiStyle.EndCard();

            // --- E. 一键全套烘焙与导出 ---
            NNKCloudGuiStyle.BeginCard("批量烘焙与 PNG 图包导出", NNKCloudGuiStyle.AccentEmerald);
            using (new EditorGUI.DisabledScope(computeShader == null))
            {
                if (NNKCloudGuiStyle.DrawAccentButton("一键在 GPU 上烘焙全套 6 张程序化云噪声贴图", NNKCloudGuiStyle.AccentSky, 32f))
                {
                    var set = BakeAllTextures(computeShader, cfg, resetProfileCurves: false);
                    onTexturesBaked?.Invoke(set);
                    RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);
                    EditorUtility.DisplayDialog(
                        "CloudSky 贴图烘焙完成",
                        $"全套净室程序化贴图已生成到：\n{cfg.outputFolder}\n\n" +
                        $"• {Path.GetFileName(cfg.FormationPath)} ({cfg.FormationXY}×{cfg.FormationXY}×{cfg.FormationZ})\n" +
                        $"• {Path.GetFileName(cfg.CellsPath)} ({cfg.CellsSize}³)\n" +
                        $"• {Path.GetFileName(cfg.ScShapePath)} ({cfg.ScShapeSize}³)\n" +
                        $"• {Path.GetFileName(cfg.ProfileTexPath)} (64×256)\n" +
                        $"• {Path.GetFileName(cfg.OvercastTurbPath)} ({cfg.Tex2DSize}²)\n" +
                        $"• {Path.GetFileName(cfg.SupercellCurlPath)} ({cfg.Tex2DSize}²)",
                        "确定");
                }
            }
            GUILayout.Space(3f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("导出 PNG 图包 (2D + 3D 8×8 切片)", GUILayout.Height(24f)))
                    ExportPngPackage(cfg);
                if (GUILayout.Button("在 Project 中定位", GUILayout.Height(24f), GUILayout.Width(130f)))
                {
                    CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
                    UnityEngine.Object folderObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(cfg.outputFolder);
                    if (folderObj != null) EditorGUIUtility.PingObject(folderObj);
                }
            }
            NNKCloudGuiStyle.EndCard();

            // --- F. 4 通道切片检视器 ---
            NNKCloudGuiStyle.BeginCard("四通道实时切片检查器", NNKCloudGuiStyle.AccentGold, "R / G / B / A");
            EditorGUI.BeginChangeCheck();
            previewTarget = GUILayout.Toolbar(previewTarget, new[] { "Form3D", "Cells3D", "ScShape", "Profile", "Turb2D", "ScMap2D" });
            previewChannel = GUILayout.Toolbar(previewChannel, new[] { "RGB", "R", "G", "B", "A" });
            if (previewTarget <= 2)
                previewSlice01 = EditorGUILayout.Slider("3D 切片深度 (Z / W)", previewSlice01, 0f, 1f);
            if (EditorGUI.EndChangeCheck())
                RefreshPreview(cfg, previewTarget, previewChannel, previewSlice01, ref previewTex);

            if (previewTex != null)
            {
                Rect r = GUILayoutUtility.GetAspectRect(previewTarget == 3 ? 2.4f : 1f, GUILayout.MaxWidth(280f));
                GUI.DrawTexture(r, previewTex, ScaleMode.ScaleToFit, false);
            }
            else
            {
                EditorGUILayout.HelpBox("目标目录尚未生成该贴图，请先点击上方按钮在 GPU 上烘焙。", MessageType.None);
            }
            NNKCloudGuiStyle.EndCard();
        }

        /// <summary>
        /// 绘制内嵌的 5 档 Cloud_Profile 剖面曲线编辑台。
        /// </summary>
        public static bool DrawProfileCurveEditor(CloudSkyUdsClouds sources, CloudSkyUdsSettings settings)
        {
            if (sources == null)
            {
                EditorGUILayout.HelpBox("当前配置尚未绑定 CloudSky 体积贴图源资产。", MessageType.Info);
                return false;
            }
            bool modified = false;
            NNKCloudProfileAsset profileData = sources.ProfileData;
            if (profileData == null)
            {
                var cfg = new NNKCloudTextureBakerConfig();
                profileData = EnsureProfileDataAsset(cfg);
                sources.ProfileData = profileData;
                EditorUtility.SetDirty(sources);
            }
            Texture2D profileTex = sources.Profile;
            if (profileData == null || profileTex == null)
            {
                EditorGUILayout.HelpBox("缺少 Profile 曲线资产或 64×256 LUT 贴图，请先在「贴图烘焙」中生成。", MessageType.Warning);
                return false;
            }

            NNKCloudGuiStyle.BeginCard("Cloud_Profile 五档纵向剖面查找表 (64×256)", NNKCloudGuiStyle.AccentSky, "实时烘焙");
            NNKCloudGuiStyle.DrawMutedNote("R 红 = 轮廓保留宽度 | G 绿 = 内部消光基底 (G³) | B 蓝 = 3D 雕刻允许权重（保护平底）");
            Rect lutRect = GUILayoutUtility.GetRect(240f, 88f);
            GUI.DrawTexture(lutRect, profileTex, ScaleMode.StretchToFill, false);
            if (settings != null)
            {
                float d = settings.GetEffectiveInternalDensity();
                float uNorm = Mathf.Clamp01(Mathf.Max(d, 0f) / 3.0f);
                float cursorX = Mathf.Lerp(lutRect.xMin, lutRect.xMax, uNorm);
                EditorGUI.DrawRect(new Rect(cursorX - 1f, lutRect.yMin, 2f, lutRect.height), NNKCloudGuiStyle.AccentGold);
            }
            NNKCloudGuiStyle.DrawMutedNote("↑ 金色竖线 = 当前云量正在采样的横轴列（左：稀云 → 右：满阴）");
            if (GUILayout.Button("恢复 V11 推荐五档曲线", GUILayout.Height(22f)))
            {
                Undo.RecordObject(profileData, "Reset NNK-Cloud Profile Curves");
                profileData.ResetToV11Default();
                profileData.BakeToTexture(profileTex, 64, 256);
                EditorUtility.SetDirty(profileData);
                EditorUtility.SetDirty(profileTex);
                modified = true;
            }
            NNKCloudGuiStyle.EndCard();

            for (int i = 0; i < profileData.coverageKeys.Count; i++)
            {
                var key = profileData.coverageKeys[i];
                NNKCloudGuiStyle.BeginCard($"档位 #{i + 1} · {key.label}", NNKCloudGuiStyle.AccentTeal, $"U={key.coveragePosition:0.00}");
                EditorGUI.BeginChangeCheck();
                string nextLabel = EditorGUILayout.TextField("档位名称", key.label);
                float nextPos = EditorGUILayout.Slider("云量横轴位置 U", key.coveragePosition, 0f, 1f);
                float nextHeightMul = EditorGUILayout.Slider("高度缩放倍率",
                    key.layerHeightMultiplier > 0.05f ? key.layerHeightMultiplier : 1f, 0.15f, 1f);
                AnimationCurve nextTaper = EditorGUILayout.CurveField("R · 轮廓保留宽度",
                    new AnimationCurve(key.taperCurve.keys), new Color(1f, 0.36f, 0.36f), new Rect(0f, 0f, 1f, 1f));
                AnimationCurve nextExt = EditorGUILayout.CurveField("G · 内部消光基底",
                    new AnimationCurve(key.extinctionCurve.keys), new Color(0.32f, 0.92f, 0.48f), new Rect(0f, 0f, 1f, 1f));
                AnimationCurve nextEro = EditorGUILayout.CurveField("B · 3D 雕刻遮罩",
                    new AnimationCurve(key.erosionNoiseCurve.keys), new Color(0.32f, 0.68f, 1f), new Rect(0f, 0f, 1f, 1f));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(profileData, "Edit NNK-Cloud Profile Curves");
                    key.label = nextLabel;
                    key.coveragePosition = nextPos;
                    key.layerHeightMultiplier = nextHeightMul;
                    key.taperCurve = nextTaper;
                    key.extinctionCurve = nextExt;
                    key.erosionNoiseCurve = nextEro;
                    profileData.BakeToTexture(profileTex, 64, 256);
                    EditorUtility.SetDirty(profileData);
                    EditorUtility.SetDirty(profileTex);
                    modified = true;
                }
                NNKCloudGuiStyle.EndCard();
            }
            return modified;
        }

        /// <summary>
        /// 绘制内嵌的局部手绘云图画板（R 挖晴空洞 / G 铺积云 / B 造局部风暴）。
        /// </summary>
        public static bool DrawCloudPainter(
            CloudSkyUdsClouds sources,
            CloudSkyUdsSettings settings,
            ref int brushMode,
            ref float brushRadius,
            ref float brushStrength,
            UnityEngine.Object settingsOwner = null)
        {
            if (sources == null || settings == null)
            {
                EditorGUILayout.HelpBox("请先在三维云层页启用立体体积主云。", MessageType.Info);
                return false;
            }
            if (sources.CloudPaint == null)
            {
                sources.CloudPaint = EnsureCloudPaintTexture(new NNKCloudTextureBakerConfig());
                EditorUtility.SetDirty(sources);
            }
            Texture2D paintTex = sources.CloudPaint;
            if (paintTex == null)
                return false;

            bool modified = false;
            NNKCloudGuiStyle.BeginCard("俯视局部手绘云图画板 (256×256 RGB)", NNKCloudGuiStyle.AccentGold, "R晴空 · G积云 · B风暴");
            NNKCloudGuiStyle.DrawMutedNote("R 红色：挖出晴空无云洞 | G 绿色：铺设中等积云带 | B 蓝色：堆积局部浓风暴");

            EditorGUI.BeginChangeCheck();
            bool nextUsePaint = EditorGUILayout.Toggle("启用手绘云图覆盖", settings.UseCloudPaint);
            float nextOpacity = EditorGUILayout.Slider("手绘干预权重", settings.CloudPaintOpacity, 0f, 1f);
            Vector2 nextCenter = EditorGUILayout.Vector2Field("画板世界中心 XZ（米）", settings.CloudPaintCenterXZ);
            float nextSize = EditorGUILayout.Slider("画板世界范围（米）", settings.CloudPaintWorldSize, 6000f, 80000f);
            if (EditorGUI.EndChangeCheck())
            {
                if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Edit NNK-Cloud Paint Settings");
                settings.UseCloudPaint = nextUsePaint;
                settings.CloudPaintOpacity = nextOpacity;
                settings.CloudPaintCenterXZ = nextCenter;
                settings.CloudPaintWorldSize = nextSize;
                modified = true;
            }

            GUILayout.Space(4f);
            brushMode = GUILayout.SelectionGrid(brushMode,
                new[] { "擦除干预", "R · 挖晴空洞", "G · 铺积云带", "B · 造局部风暴" }, 2);
            brushRadius = EditorGUILayout.Slider("画笔半径", brushRadius, 0.02f, 0.30f);
            brushStrength = EditorGUILayout.Slider("单笔浓度", brushStrength, 0.10f, 1.0f);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("清空画板", GUILayout.Height(22f)))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Clear NNK-Cloud Paint");
                    ClearPaintTexture(paintTex);
                    modified = true;
                }
                if (GUILayout.Button("示例：破云晴空洞", GUILayout.Height(22f)))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Preset NNK-Cloud Clear Hole");
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Preset NNK-Cloud Clear Hole");
                    ClearPaintTexture(paintTex);
                    StampRadialBrush(paintTex, new Vector2(0.5f, 0.54f), 0.22f, 1.0f, new Color(1f, 0f, 0f, 1f));
                    settings.UseV11CoverageSlider = true;
                    settings.CloudCoverage = 7.6f;
                    settings.CloudDensity = settings.GetEffectiveInternalDensity();
                    settings.UseCloudPaint = true;
                    modified = true;
                }
                if (GUILayout.Button("示例：独立局部风暴", GUILayout.Height(22f)))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Preset NNK-Cloud Local Storm");
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Preset NNK-Cloud Local Storm");
                    ClearPaintTexture(paintTex);
                    StampRadialBrush(paintTex, new Vector2(0.62f, 0.68f), 0.20f, 1.0f, new Color(0f, 0f, 1f, 1f));
                    settings.UseV11CoverageSlider = true;
                    settings.CloudCoverage = 1.6f;
                    settings.CloudDensity = settings.GetEffectiveInternalDensity();
                    settings.UseCloudPaint = true;
                    modified = true;
                }
            }

            GUILayout.Space(6f);
            Rect canvasRect = GUILayoutUtility.GetAspectRect(1f, GUILayout.MaxWidth(260f));
            GUI.DrawTexture(canvasRect, paintTex, ScaleMode.StretchToFill, false);
            EditorGUI.DrawRect(new Rect(canvasRect.center.x - 6f, canvasRect.center.y - 0.5f, 12f, 1f), new Color(1f, 1f, 1f, 0.5f));
            EditorGUI.DrawRect(new Rect(canvasRect.center.x - 0.5f, canvasRect.center.y - 6f, 1f, 12f), new Color(1f, 1f, 1f, 0.5f));

            Event e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && canvasRect.Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDown)
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Paint NNK-Cloud");
                    if (settingsOwner != null && !settings.UseCloudPaint)
                        Undo.RecordObject(settingsOwner, "Enable NNK-Cloud Paint");
                }
                Vector2 uv = new Vector2(
                    (e.mousePosition.x - canvasRect.xMin) / canvasRect.width,
                    1f - (e.mousePosition.y - canvasRect.yMin) / canvasRect.height);
                Color targetCol = Color.black;
                if (brushMode == 1) targetCol = new Color(1f, 0f, 0f, 1f);
                else if (brushMode == 2) targetCol = new Color(0f, 1f, 0f, 1f);
                else if (brushMode == 3) targetCol = new Color(0f, 0f, 1f, 1f);
                float str = e.type == EventType.MouseDrag ? brushStrength * 0.35f : brushStrength;
                StampRadialBrush(paintTex, uv, brushRadius, str, targetCol);
                settings.UseCloudPaint = true;
                e.Use();
                modified = true;
            }
            NNKCloudGuiStyle.EndCard();
            return modified;
        }

        // ====================================================================
        // 默认 NNK-Cloud V11 净室资产容器自动装配
        // ====================================================================
        public static CloudSkyUdsClouds EnsureDefaultSourcesAsset()
        {
            var cfg = new NNKCloudTextureBakerConfig();
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);

            CloudSkyUdsClouds sources = AssetDatabase.LoadAssetAtPath<CloudSkyUdsClouds>(NNKCloudTextureBakerConfig.DefaultSourcesPath);
            Texture3D formation = AssetDatabase.LoadAssetAtPath<Texture3D>(cfg.FormationPath);
            Texture3D cells = AssetDatabase.LoadAssetAtPath<Texture3D>(cfg.CellsPath);
            Texture3D scShape = AssetDatabase.LoadAssetAtPath<Texture3D>(cfg.ScShapePath);
            Texture2D profileLut = AssetDatabase.LoadAssetAtPath<Texture2D>(cfg.ProfileTexPath);
            Texture2D overcast = AssetDatabase.LoadAssetAtPath<Texture2D>(cfg.OvercastTurbPath);
            Texture2D supercell = AssetDatabase.LoadAssetAtPath<Texture2D>(cfg.SupercellCurlPath);
            Texture2D highClouds = AssetDatabase.LoadAssetAtPath<Texture2D>(cfg.HighCloudsPath);
            Texture2D paint = EnsureCloudPaintTexture(cfg);
            NNKCloudProfileAsset profileData = EnsureProfileDataAsset(cfg);

            bool upgradeNoise = sources != null && sources.BakedNoiseVersion < CloudSkyUdsClouds.CurrentCleanRoomNoiseVersion;
            bool upgradeHighClouds = sources == null || sources.BakedHighCloudVersion < CloudSkyUdsClouds.CurrentHighCloudAtlasVersion;
            if (formation == null || cells == null || scShape == null || profileLut == null
                || overcast == null || supercell == null || highClouds == null || upgradeNoise || upgradeHighClouds)
            {
                ComputeShader cs = FindDefaultComputeShader();
                if (cs != null)
                {
                    if (formation == null) formation = BakeFormationVolume(cs, cfg);
                    if (cells == null || upgradeNoise) cells = BakeCellsVolume(cs, cfg);
                    if (scShape == null || upgradeNoise) scShape = BakeScShapeVolume(cs, cfg);
                    if (overcast == null || upgradeNoise) overcast = BakeOvercastTurbulence(cs, cfg);
                    if (supercell == null || upgradeNoise) supercell = BakeSupercellCurl(cs, cfg);
                    if (highClouds == null || upgradeNoise || upgradeHighClouds) highClouds = BakeHighClouds2D(cs, cfg);
                }
                if (profileLut == null)
                    profileLut = BakeCloudProfileLUT(cfg, resetCurvesToDefault: false).lut;
                AssetDatabase.SaveAssets();
            }

            if (sources == null)
            {
                sources = ScriptableObject.CreateInstance<CloudSkyUdsClouds>();
                sources.name = "NNKCloudSources";
                AssignSet(sources, formation, cells, scShape, profileLut, overcast, supercell, highClouds, paint, profileData);
                AssetDatabase.CreateAsset(sources, NNKCloudTextureBakerConfig.DefaultSourcesPath);
                EditorUtility.SetDirty(sources);
                AssetDatabase.SaveAssets();
                return sources;
            }

            bool dirty = false;
            if (sources.Formation != formation && formation != null) { sources.Formation = formation; dirty = true; }
            if (sources.Cells != cells && cells != null) { sources.Cells = cells; dirty = true; }
            if (sources.ScShape != scShape && scShape != null) { sources.ScShape = scShape; dirty = true; }
            if (sources.Profile != profileLut && profileLut != null) { sources.Profile = profileLut; dirty = true; }
            if (sources.OvercastTurbulence != overcast && overcast != null) { sources.OvercastTurbulence = overcast; dirty = true; }
            if (sources.SupercellCurl != supercell && supercell != null) { sources.SupercellCurl = supercell; dirty = true; }
            if (sources.HighClouds != highClouds && highClouds != null) { sources.HighClouds = highClouds; dirty = true; }
            if (sources.CloudPaint != paint && paint != null) { sources.CloudPaint = paint; dirty = true; }
            if (sources.ProfileData != profileData && profileData != null) { sources.ProfileData = profileData; dirty = true; }
            FixAssetName(formation, cfg.FormationPath);
            FixAssetName(cells, cfg.CellsPath);
            FixAssetName(scShape, cfg.ScShapePath);
            FixAssetName(profileLut, cfg.ProfileTexPath);
            FixAssetName(overcast, cfg.OvercastTurbPath);
            FixAssetName(supercell, cfg.SupercellCurlPath);
            FixAssetName(highClouds, cfg.HighCloudsPath);
            FixAssetName(paint, cfg.CloudPaintPath);
            if (!sources.IsV11CleanRoom) { sources.IsV11CleanRoom = true; dirty = true; }
            if (sources.BakedNoiseVersion < CloudSkyUdsClouds.CurrentCleanRoomNoiseVersion && scShape != null && supercell != null)
            {
                sources.BakedNoiseVersion = CloudSkyUdsClouds.CurrentCleanRoomNoiseVersion;
                dirty = true;
            }
            if (sources.BakedHighCloudVersion < CloudSkyUdsClouds.CurrentHighCloudAtlasVersion && highClouds != null)
            {
                sources.BakedHighCloudVersion = CloudSkyUdsClouds.CurrentHighCloudAtlasVersion;
                dirty = true;
            }
            if (dirty)
            {
                sources.SourceReceipt = "NNK-Cloud V12 Clean-Room GPU Procedural Volume Set (NNKCloudNoiseGen.compute).";
                EditorUtility.SetDirty(sources);
                AssetDatabase.SaveAssetIfDirty(sources);
            }
            return sources;
        }

        private static void FixAssetName(UnityEngine.Object asset, string assetPath)
        {
            if (asset == null || string.IsNullOrEmpty(assetPath)) return;
            string expected = Path.GetFileNameWithoutExtension(assetPath);
            if (asset.name != expected)
            {
                asset.name = expected;
                EditorUtility.SetDirty(asset);
            }
        }

        private static void AssignSet(CloudSkyUdsClouds sources, Texture3D formation, Texture3D cells, Texture3D scShape,
            Texture2D profileLut, Texture2D overcast, Texture2D supercell, Texture2D highClouds, Texture2D paint, NNKCloudProfileAsset profileData)
        {
            sources.Formation = formation;
            sources.Cells = cells;
            sources.ScShape = scShape;
            sources.Profile = profileLut;
            sources.OvercastTurbulence = overcast;
            sources.SupercellCurl = supercell;
            sources.HighClouds = highClouds;
            sources.CloudPaint = paint;
            sources.ProfileData = profileData;
            sources.IsV11CleanRoom = true;
            sources.BakedNoiseVersion = CloudSkyUdsClouds.CurrentCleanRoomNoiseVersion;
            sources.SourceReceipt = "NNK-Cloud V12 Clean-Room GPU Procedural Volume Set (NNKCloudNoiseGen.compute).";
        }

        public static CloudSkyUdsClouds SyncToDefaultSourcesAsset(NNKCloudBakedTextureSet set, NNKCloudTextureBakerConfig cfg)
        {
            string cleanFolder = string.IsNullOrEmpty(cfg?.outputFolder)
                ? NNKCloudTextureBakerConfig.DefaultFolder
                : cfg.outputFolder.Replace('\\', '/').TrimEnd('/');
            bool isDefaultFolder = string.Equals(cleanFolder, NNKCloudTextureBakerConfig.DefaultFolder, StringComparison.OrdinalIgnoreCase);
            CloudSkyUdsClouds sources;
            if (isDefaultFolder)
            {
                sources = EnsureDefaultSourcesAsset();
            }
            else
            {
                CloudSkyBuilder.EnsureFolder(cleanFolder);
                string localPath = NNKCloudTextureBakerConfig.CombineAssetPath(cleanFolder, "NNKCloudSources.asset");
                sources = AssetDatabase.LoadAssetAtPath<CloudSkyUdsClouds>(localPath);
                if (sources == null)
                {
                    sources = CreateInstance<CloudSkyUdsClouds>();
                    sources.name = "NNKCloudSources";
                    AssetDatabase.CreateAsset(sources, localPath);
                }
            }
            if (sources == null) return null;
            if (set.formationVolume != null) sources.Formation = set.formationVolume;
            if (set.cellsVolume != null) sources.Cells = set.cellsVolume;
            if (set.scShapeVolume != null) sources.ScShape = set.scShapeVolume;
            if (set.profileLUT != null) sources.Profile = set.profileLUT;
            if (set.profileData != null) sources.ProfileData = set.profileData;
            if (set.overcastTurbulence != null) sources.OvercastTurbulence = set.overcastTurbulence;
            if (set.supercellCurl != null) sources.SupercellCurl = set.supercellCurl;
            if (set.highClouds != null) sources.HighClouds = set.highClouds;
            if (set.cloudPaint != null) sources.CloudPaint = set.cloudPaint;
            sources.IsV11CleanRoom = true;
            sources.BakedNoiseVersion = CloudSkyUdsClouds.CurrentCleanRoomNoiseVersion;
            EditorUtility.SetDirty(sources);
            AssetDatabase.SaveAssetIfDirty(sources);
            return sources;
        }

        // ====================================================================
        // 静态可编程烘焙 API
        // ====================================================================
        public static ComputeShader FindDefaultComputeShader()
        {
            ComputeShader direct = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/CloudSky/Shaders/NNKCloudNoiseGen.compute");
            if (direct != null) return direct;
            string[] guids = AssetDatabase.FindAssets("NNKCloudNoiseGen t:ComputeShader");
            if (guids != null && guids.Length > 0)
                return AssetDatabase.LoadAssetAtPath<ComputeShader>(AssetDatabase.GUIDToAssetPath(guids[0]));
            return null;
        }

        public static NNKCloudBakedTextureSet BakeAllTextures(ComputeShader cs, NNKCloudTextureBakerConfig cfg, bool resetProfileCurves)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            var result = new NNKCloudBakedTextureSet
            {
                formationVolume = BakeFormationVolume(cs, cfg),
                cellsVolume = BakeCellsVolume(cs, cfg),
                scShapeVolume = BakeScShapeVolume(cs, cfg),
                overcastTurbulence = BakeOvercastTurbulence(cs, cfg),
                supercellCurl = BakeSupercellCurl(cs, cfg),
                highClouds = BakeHighClouds2D(cs, cfg),
                cloudPaint = EnsureCloudPaintTexture(cfg)
            };
            var prof = BakeCloudProfileLUT(cfg, resetProfileCurves);
            result.profileData = prof.data;
            result.profileLUT = prof.lut;
            AssetDatabase.SaveAssets();
            return result;
        }

        public static Texture3D BakeFormationVolume(ComputeShader cs, NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            int w = cfg.FormationXY;
            int h = cfg.FormationXY;
            int d = cfg.FormationZ;
            int kernel = cs.FindKernel("CSGenerateFormationVolume");
            int total = w * h * d;
            var pixels = new Color32[total];
            const int sliceBatch = 16;
            int slicePixels = w * h;

            using (var buf = new ComputeBuffer(slicePixels * sliceBatch, sizeof(uint)))
            {
                cs.SetInt("_Width", w);
                cs.SetInt("_Height", h);
                cs.SetInt("_Depth", d);
                cs.SetInt("_Seed", cfg.seed);
                cs.SetInt("_FormPeriodXY", cfg.formPeriodXY);
                cs.SetInt("_FormPeriodZ", cfg.formPeriodZ);
                cs.SetFloat("_PerlinWorleyMix", cfg.flowWarpStrength);
                cs.SetFloat("_FormationContrast", cfg.formContrast);
                cs.SetFloat("_MaxFormationR", cfg.maxFormationR);
                cs.SetBuffer(kernel, "_OutPixels", buf);

                for (int zOff = 0; zOff < d; zOff += sliceBatch)
                {
                    int zCnt = Mathf.Min(sliceBatch, d - zOff);
                    cs.SetInt("_ZSliceOffset", zOff);
                    cs.SetInt("_ZSliceCount", zCnt);
                    cs.Dispatch(kernel, Mathf.CeilToInt(w / 8f), Mathf.CeilToInt(h / 8f), Mathf.CeilToInt(zCnt / 4f));
                    buf.GetData(pixels, zOff * slicePixels, 0, zCnt * slicePixels);
                }
            }

            string texName = Path.GetFileNameWithoutExtension(cfg.FormationPath);
            return SaveOrUpdateTexture3D(cfg.FormationPath, texName, w, h, d, pixels, mipChain: true, mipSharpenStrength: 0f);
        }

        public static Texture3D BakeCellsVolume(ComputeShader cs, NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            int size = cfg.CellsSize;
            int kernel = cs.FindKernel("CSGenerateCellsVolume");
            int total = size * size * size;
            var pixels = new Color32[total];
            const int sliceBatch = 16;
            int slicePixels = size * size;

            using (var buf = new ComputeBuffer(slicePixels * sliceBatch, sizeof(uint)))
            {
                cs.SetInt("_Width", size);
                cs.SetInt("_Height", size);
                cs.SetInt("_Depth", size);
                cs.SetInt("_Seed", cfg.seed);
                cs.SetInt("_CellsPeriod", cfg.cellsPeriod);
                cs.SetBuffer(kernel, "_OutPixels", buf);

                for (int zOff = 0; zOff < size; zOff += sliceBatch)
                {
                    int zCnt = Mathf.Min(sliceBatch, size - zOff);
                    cs.SetInt("_ZSliceOffset", zOff);
                    cs.SetInt("_ZSliceCount", zCnt);
                    cs.Dispatch(kernel, Mathf.CeilToInt(size / 4f), Mathf.CeilToInt(size / 4f), Mathf.CeilToInt(zCnt / 4f));
                    buf.GetData(pixels, zOff * slicePixels, 0, zCnt * slicePixels);
                }
            }

            string texName = Path.GetFileNameWithoutExtension(cfg.CellsPath);
            return SaveOrUpdateTexture3D(cfg.CellsPath, texName, size, size, size, pixels, mipChain: true, mipSharpenStrength: cfg.cellsMipSharpen);
        }

        public static Texture3D BakeScShapeVolume(ComputeShader cs, NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            int size = cfg.ScShapeSize;
            int kernel = cs.FindKernel("CSGenerateScShapeVolume");
            int total = size * size * size;
            var pixels = new Color32[total];
            const int sliceBatch = 16;
            int slicePixels = size * size;

            using (var buf = new ComputeBuffer(slicePixels * sliceBatch, sizeof(uint)))
            {
                cs.SetInt("_Width", size);
                cs.SetInt("_Height", size);
                cs.SetInt("_Depth", size);
                cs.SetInt("_Seed", cfg.seed);
                cs.SetInt("_ScShapePeriod", Mathf.Clamp(cfg.scShapePeriod, 2, 4));
                cs.SetBuffer(kernel, "_OutPixels", buf);

                for (int zOff = 0; zOff < size; zOff += sliceBatch)
                {
                    int zCnt = Mathf.Min(sliceBatch, size - zOff);
                    cs.SetInt("_ZSliceOffset", zOff);
                    cs.SetInt("_ZSliceCount", zCnt);
                    cs.Dispatch(kernel, Mathf.CeilToInt(size / 4f), Mathf.CeilToInt(size / 4f), Mathf.CeilToInt(zCnt / 4f));
                    buf.GetData(pixels, zOff * slicePixels, 0, zCnt * slicePixels);
                }
            }

            string texName = Path.GetFileNameWithoutExtension(cfg.ScShapePath);
            return SaveOrUpdateTexture3D(cfg.ScShapePath, texName, size, size, size, pixels, mipChain: true, mipSharpenStrength: 0.06f);
        }

        public static Texture2D BakeOvercastTurbulence(ComputeShader cs, NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            string texName = Path.GetFileNameWithoutExtension(cfg.OvercastTurbPath);
            return Dispatch2DTextureAsset(cs, "CSGenerateOvercastTurb2D", cfg.OvercastTurbPath, texName, cfg.Tex2DSize, cfg.seed);
        }

        public static Texture2D BakeSupercellCurl(ComputeShader cs, NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            string texName = Path.GetFileNameWithoutExtension(cfg.SupercellCurlPath);
            return Dispatch2DTextureAsset(cs, "CSGenerateSupercellAndCurl2D", cfg.SupercellCurlPath, texName, cfg.Tex2DSize, cfg.seed);
        }

        public static Texture2D BakeHighClouds2D(ComputeShader cs, NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            string texName = Path.GetFileNameWithoutExtension(cfg.HighCloudsPath);
            return Dispatch2DTextureAsset(cs, "CSGenerateHighClouds2D", cfg.HighCloudsPath, texName, 2048, cfg.seed + 503);
        }

        public static NNKCloudProfileAsset EnsureProfileDataAsset(NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            var profileData = AssetDatabase.LoadAssetAtPath<NNKCloudProfileAsset>(cfg.ProfileDataPath);
            if (profileData == null)
            {
                profileData = ScriptableObject.CreateInstance<NNKCloudProfileAsset>();
                profileData.ResetToV11Default();
                AssetDatabase.CreateAsset(profileData, cfg.ProfileDataPath);
                EditorUtility.SetDirty(profileData);
            }
            return profileData;
        }

        public static (NNKCloudProfileAsset data, Texture2D lut) BakeCloudProfileLUT(NNKCloudTextureBakerConfig cfg, bool resetCurvesToDefault)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            NNKCloudProfileAsset profileData = EnsureProfileDataAsset(cfg);
            if (resetCurvesToDefault || profileData.coverageKeys == null || profileData.coverageKeys.Count == 0
                || profileData.coverageKeys[0].layerHeightMultiplier < 0.05f)
            {
                profileData.ResetToV11Default();
                EditorUtility.SetDirty(profileData);
            }

            Texture2D profileTex = AssetDatabase.LoadAssetAtPath<Texture2D>(cfg.ProfileTexPath);
            if (profileTex == null)
            {
                profileTex = profileData.BakeToTexture(null, 64, 256);
                profileTex.name = Path.GetFileNameWithoutExtension(cfg.ProfileTexPath);
                AssetDatabase.CreateAsset(profileTex, cfg.ProfileTexPath);
            }
            else
            {
                profileData.BakeToTexture(profileTex, 64, 256);
                string expectedName = Path.GetFileNameWithoutExtension(cfg.ProfileTexPath);
                if (profileTex.name != expectedName)
                    profileTex.name = expectedName;
                EditorUtility.SetDirty(profileTex);
            }
            return (profileData, profileTex);
        }

        public static Texture2D EnsureCloudPaintTexture(NNKCloudTextureBakerConfig cfg)
        {
            CloudSkyBuilder.EnsureFolder(cfg.outputFolder);
            Texture2D paintTex = AssetDatabase.LoadAssetAtPath<Texture2D>(cfg.CloudPaintPath);
            if (paintTex != null) return paintTex;
            paintTex = new Texture2D(256, 256, TextureFormat.RGBA32, false, true)
            {
                name = Path.GetFileNameWithoutExtension(cfg.CloudPaintPath),
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            ClearPaintTexture(paintTex);
            AssetDatabase.CreateAsset(paintTex, cfg.CloudPaintPath);
            return paintTex;
        }

        public static void ClearPaintTexture(Texture2D tex)
        {
            if (tex == null) return;
            var pixels = new Color32[tex.width * tex.height];
            var clear = new Color32(0, 0, 0, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            EditorUtility.SetDirty(tex);
        }

        public static void StampRadialBrush(Texture2D tex, Vector2 centerUV, float radius, float strength, Color targetColor)
        {
            if (tex == null) return;
            int w = tex.width, h = tex.height;
            Color32[] pixels = tex.GetPixels32(0);
            int cx = Mathf.RoundToInt(centerUV.x * w);
            int cy = Mathf.RoundToInt(centerUV.y * h);
            int rPx = Mathf.Max(2, Mathf.RoundToInt(radius * Mathf.Min(w, h)));
            int minX = Mathf.Max(0, cx - rPx), maxX = Mathf.Min(w - 1, cx + rPx);
            int minY = Mathf.Max(0, cy - rPx), maxY = Mathf.Min(h - 1, cy + rPx);

            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / rPx;
                if (d >= 1f) continue;
                float falloff = (1f - d * d);
                float alpha = Mathf.Clamp01(falloff * falloff * strength);
                int idx = y * w + x;
                Color cur = pixels[idx];
                Color next = Color.Lerp(cur, targetColor, alpha);
                next.a = 1f;
                pixels[idx] = next;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            EditorUtility.SetDirty(tex);
        }

        public static void ExportPngPackage(NNKCloudTextureBakerConfig cfg)
        {
            string pngFolder = NNKCloudTextureBakerConfig.CombineAssetPath(cfg.outputFolder, "PNG_Export");
            CloudSkyBuilder.EnsureFolder(pngFolder);
            string absPngFolder = ToAbsoluteProjectPath(pngFolder);
            Directory.CreateDirectory(absPngFolder);

            int exported = 0;
            exported += ExportTex2DAssetAsPng(cfg.ProfileTexPath, Path.Combine(absPngFolder, Path.GetFileNameWithoutExtension(cfg.ProfileTexPath) + ".png")) ? 1 : 0;
            exported += ExportTex2DAssetAsPng(cfg.OvercastTurbPath, Path.Combine(absPngFolder, Path.GetFileNameWithoutExtension(cfg.OvercastTurbPath) + ".png")) ? 1 : 0;
            exported += ExportTex2DAssetAsPng(cfg.SupercellCurlPath, Path.Combine(absPngFolder, Path.GetFileNameWithoutExtension(cfg.SupercellCurlPath) + ".png")) ? 1 : 0;
            exported += ExportTex3DFlipbookPng(cfg.FormationPath, Path.Combine(absPngFolder, Path.GetFileNameWithoutExtension(cfg.FormationPath) + "_8x8Flipbook.png"), 8, 8) ? 1 : 0;
            exported += ExportTex3DFlipbookPng(cfg.CellsPath, Path.Combine(absPngFolder, Path.GetFileNameWithoutExtension(cfg.CellsPath) + "_8x8Flipbook.png"), 8, 8) ? 1 : 0;
            exported += ExportTex3DFlipbookPng(cfg.ScShapePath, Path.Combine(absPngFolder, Path.GetFileNameWithoutExtension(cfg.ScShapePath) + "_8x8Flipbook.png"), 8, 8) ? 1 : 0;

            AssetDatabase.Refresh();
            if (exported > 0)
                EditorUtility.DisplayDialog("PNG 导出完成", $"已成功导出 {exported} 张无损 PNG 到：\n{pngFolder}", "确定");
            else
                EditorUtility.DisplayDialog("PNG 导出提示", "目标目录中尚未找到已烘焙的贴图，请先点击「一键烘焙全套」。", "确定");
        }

        private static bool ExportTex2DAssetAsPng(string assetPath, string absOutPng)
        {
            Texture2D src = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (src == null) return false;
            Color32[] px = src.GetPixels32(0);
            var tmp = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true);
            tmp.SetPixels32(px);
            tmp.Apply(false, false);
            byte[] png = ImageConversion.EncodeToPNG(tmp);
            DestroyImmediate(tmp);
            File.WriteAllBytes(absOutPng, png);
            return true;
        }

        private static bool ExportTex3DFlipbookPng(string assetPath, string absOutPng, int cols, int rows)
        {
            Texture3D vol = AssetDatabase.LoadAssetAtPath<Texture3D>(assetPath);
            if (vol == null) return false;
            int w = vol.width, h = vol.height, d = vol.depth;
            int tileW = Mathf.Min(w, 128), tileH = Mathf.Min(h, 128);
            int outW = tileW * cols, outH = tileH * rows;
            Color32[] src = vol.GetPixels32(0);
            var dst = new Color32[outW * outH];
            int totalTiles = cols * rows;
            for (int t = 0; t < totalTiles; t++)
            {
                int z = Mathf.Clamp(Mathf.RoundToInt((t / (float)Mathf.Max(totalTiles - 1, 1)) * (d - 1)), 0, d - 1);
                int gx = t % cols;
                int gy = (rows - 1) - (t / cols);
                int sliceOff = z * w * h;
                for (int y = 0; y < tileH; y++)
                {
                    int sy = Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) * h / tileH), 0, h - 1);
                    for (int x = 0; x < tileW; x++)
                    {
                        int sx = Mathf.Clamp(Mathf.FloorToInt((x + 0.5f) * w / tileW), 0, w - 1);
                        dst[(gy * tileH + y) * outW + (gx * tileW + x)] = src[sliceOff + sy * w + sx];
                    }
                }
            }
            var sheet = new Texture2D(outW, outH, TextureFormat.RGBA32, false, true);
            sheet.SetPixels32(dst);
            sheet.Apply(false, false);
            byte[] png = ImageConversion.EncodeToPNG(sheet);
            DestroyImmediate(sheet);
            File.WriteAllBytes(absOutPng, png);
            return true;
        }

        private static Texture2D Dispatch2DTextureAsset(ComputeShader cs, string kernelName, string assetPath, string texName, int size, int seed)
        {
            int kernel = cs.FindKernel(kernelName);
            int total = size * size;
            var pixels = new Color32[total];
            using (var buf = new ComputeBuffer(total, sizeof(uint)))
            {
                cs.SetInt("_Width", size);
                cs.SetInt("_Height", size);
                cs.SetInt("_Depth", 1);
                cs.SetInt("_Seed", seed);
                cs.SetBuffer(kernel, "_OutPixels", buf);
                cs.Dispatch(kernel, Mathf.CeilToInt(size / 8f), Mathf.CeilToInt(size / 8f), 1);
                buf.GetData(pixels);
            }

            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing == null)
            {
                existing = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
                {
                    name = texName,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear
                };
                existing.SetPixels32(pixels);
                existing.Apply(true, false);
                AssetDatabase.CreateAsset(existing, assetPath);
            }
            else
            {
                if (existing.name != texName) existing.name = texName;
                if (existing.width != size || existing.height != size)
                    existing.Reinitialize(size, size);
                existing.wrapMode = TextureWrapMode.Repeat;
                existing.filterMode = FilterMode.Trilinear;
                existing.SetPixels32(pixels);
                existing.Apply(true, false);
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }

        private static void UploadTexture3DWithOptionalSharpenedMips(Texture3D tex, int w, int h, int d,
            Color32[] basePixels, bool mipChain, float mipSharpenStrength)
        {
            if (!mipChain || mipSharpenStrength <= 0.001f)
            {
                tex.SetPixels32(basePixels);
                tex.Apply(mipChain, false);
                return;
            }
            tex.SetPixels32(basePixels, 0);
            int mipCount = tex.mipmapCount;
            int cw = w, ch = h, cd = d;
            Color32[] cur = basePixels;
            for (int m = 1; m < mipCount; m++)
            {
                int nw = Mathf.Max(1, cw >> 1);
                int nh = Mathf.Max(1, ch >> 1);
                int nd = Mathf.Max(1, cd >> 1);
                var box = new Color32[nw * nh * nd];
                for (int z = 0; z < nd; z++)
                {
                    int z0 = Mathf.Min(z * 2, cd - 1), z1 = Mathf.Min(z * 2 + 1, cd - 1);
                    for (int y = 0; y < nh; y++)
                    {
                        int y0 = Mathf.Min(y * 2, ch - 1), y1 = Mathf.Min(y * 2 + 1, ch - 1);
                        for (int x = 0; x < nw; x++)
                        {
                            int x0 = Mathf.Min(x * 2, cw - 1), x1 = Mathf.Min(x * 2 + 1, cw - 1);
                            int r = 0, g = 0, b = 0, a = 0;
                            Color32 c0 = cur[x0 + y0 * cw + z0 * cw * ch]; r += c0.r; g += c0.g; b += c0.b; a += c0.a;
                            Color32 c1 = cur[x1 + y0 * cw + z0 * cw * ch]; r += c1.r; g += c1.g; b += c1.b; a += c1.a;
                            Color32 c2 = cur[x0 + y1 * cw + z0 * cw * ch]; r += c2.r; g += c2.g; b += c2.b; a += c2.a;
                            Color32 c3 = cur[x1 + y1 * cw + z0 * cw * ch]; r += c3.r; g += c3.g; b += c3.b; a += c3.a;
                            Color32 c4 = cur[x0 + y0 * cw + z1 * cw * ch]; r += c4.r; g += c4.g; b += c4.b; a += c4.a;
                            Color32 c5 = cur[x1 + y0 * cw + z1 * cw * ch]; r += c5.r; g += c5.g; b += c5.b; a += c5.a;
                            Color32 c6 = cur[x0 + y1 * cw + z1 * cw * ch]; r += c6.r; g += c6.g; b += c6.b; a += c6.a;
                            Color32 c7 = cur[x1 + y1 * cw + z1 * cw * ch]; r += c7.r; g += c7.g; b += c7.b; a += c7.a;
                            box[x + y * nw + z * nw * nh] = new Color32(
                                (byte)((r + 4) >> 3), (byte)((g + 4) >> 3),
                                (byte)((b + 4) >> 3), (byte)((a + 4) >> 3));
                        }
                    }
                }

                Color32[] outMip = box;
                if (nw >= 8 && nh >= 8 && nd >= 8 && nw <= 128)
                {
                    outMip = new Color32[nw * nh * nd];
                    float s = mipSharpenStrength * (m == 1 ? 0.85f : 1.0f);
                    for (int z = 0; z < nd; z++)
                    {
                        int zm = (z - 1 + nd) % nd, zp = (z + 1) % nd;
                        for (int y = 0; y < nh; y++)
                        {
                            int ym = (y - 1 + nh) % nh, yp = (y + 1) % nh;
                            for (int x = 0; x < nw; x++)
                            {
                                int xm = (x - 1 + nw) % nw, xp = (x + 1) % nw;
                                int idx = x + y * nw + z * nw * nh;
                                Color32 c = box[idx];
                                Color32 n0 = box[xm + y * nw + z * nw * nh];
                                Color32 n1 = box[xp + y * nw + z * nw * nh];
                                Color32 n2 = box[x + ym * nw + z * nw * nh];
                                Color32 n3 = box[x + yp * nw + z * nw * nh];
                                Color32 n4 = box[x + y * nw + zm * nw * nh];
                                Color32 n5 = box[x + y * nw + zp * nw * nh];
                                float avgR = (n0.r + n1.r + n2.r + n3.r + n4.r + n5.r) * (1f / 6f);
                                float avgG = (n0.g + n1.g + n2.g + n3.g + n4.g + n5.g) * (1f / 6f);
                                float avgB = (n0.b + n1.b + n2.b + n3.b + n4.b + n5.b) * (1f / 6f);
                                float avgA = (n0.a + n1.a + n2.a + n3.a + n4.a + n5.a) * (1f / 6f);
                                outMip[idx] = new Color32(
                                    (byte)Mathf.Clamp(Mathf.RoundToInt(c.r + (c.r - avgR) * s), 0, 255),
                                    (byte)Mathf.Clamp(Mathf.RoundToInt(c.g + (c.g - avgG) * s), 0, 255),
                                    (byte)Mathf.Clamp(Mathf.RoundToInt(c.b + (c.b - avgB) * s), 0, 255),
                                    (byte)Mathf.Clamp(Mathf.RoundToInt(c.a + (c.a - avgA) * s), 0, 255));
                            }
                        }
                    }
                }
                tex.SetPixels32(outMip, m);
                cur = outMip;
                cw = nw; ch = nh; cd = nd;
            }
            tex.Apply(false, false);
        }

        private static Texture3D SaveOrUpdateTexture3D(string path, string texName, int w, int h, int d,
            Color32[] pixels, bool mipChain, float mipSharpenStrength)
        {
            TextureCreationFlags flags = mipChain ? TextureCreationFlags.MipChain : TextureCreationFlags.None;
            Texture3D existing = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
            if (existing == null)
            {
                var created = new Texture3D(w, h, d, GraphicsFormat.R8G8B8A8_UNorm, flags)
                {
                    name = texName,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 0
                };
                UploadTexture3DWithOptionalSharpenedMips(created, w, h, d, pixels, mipChain, mipSharpenStrength);
                AssetDatabase.CreateAsset(created, path);
                return created;
            }

            bool mipMismatch = (mipChain && existing.mipmapCount <= 1) || (!mipChain && existing.mipmapCount > 1);
            if (existing.width != w || existing.height != h || existing.depth != d || mipMismatch)
            {
                var temp = new Texture3D(w, h, d, GraphicsFormat.R8G8B8A8_UNorm, flags)
                {
                    name = texName,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 0
                };
                UploadTexture3DWithOptionalSharpenedMips(temp, w, h, d, pixels, mipChain, mipSharpenStrength);
                EditorUtility.CopySerialized(temp, existing);
                existing.name = texName;
                DestroyImmediate(temp);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            existing.name = texName;

            existing.wrapMode = TextureWrapMode.Repeat;
            existing.filterMode = FilterMode.Trilinear;
            UploadTexture3DWithOptionalSharpenedMips(existing, w, h, d, pixels, mipChain, mipSharpenStrength);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        public static void RefreshPreview(NNKCloudTextureBakerConfig cfg, int previewTarget, int previewChannel, float slice01, ref Texture2D previewTex)
        {
            if (previewTarget >= 3)
            {
                string path2D = previewTarget == 3 ? cfg.ProfileTexPath
                              : (previewTarget == 4 ? cfg.OvercastTurbPath : cfg.SupercellCurlPath);
                Texture2D t2d = AssetDatabase.LoadAssetAtPath<Texture2D>(path2D);
                if (t2d == null)
                {
                    if (previewTex != null) { DestroyImmediate(previewTex); previewTex = null; }
                    return;
                }
                int w2 = t2d.width, h2 = t2d.height;
                EnsurePreviewTex(ref previewTex, w2, h2);
                Color32[] src = t2d.GetPixels32(0);
                var dst = new Color32[w2 * h2];
                for (int i = 0; i < w2 * h2; i++) dst[i] = FilterChannel(src[i], previewChannel);
                previewTex.SetPixels32(dst);
                previewTex.Apply(false, false);
                return;
            }

            string path3D = previewTarget == 0 ? cfg.FormationPath
                          : (previewTarget == 1 ? cfg.CellsPath : cfg.ScShapePath);
            Texture3D vol = AssetDatabase.LoadAssetAtPath<Texture3D>(path3D);
            if (vol == null)
            {
                if (previewTex != null) { DestroyImmediate(previewTex); previewTex = null; }
                return;
            }
            int w = vol.width, h = vol.height, d = vol.depth;
            int z = Mathf.Clamp(Mathf.RoundToInt(slice01 * (d - 1)), 0, d - 1);
            EnsurePreviewTex(ref previewTex, w, h);
            if (s_cachedPreviewVol != vol || s_cachedPreviewVolPixels == null
                || s_cachedPreviewVolPixels.Length != w * h * d
                || s_cachedPreviewVolHash != vol.imageContentsHash)
            {
                s_cachedPreviewVol = vol;
                s_cachedPreviewVolPixels = vol.GetPixels32(0);
                s_cachedPreviewVolHash = vol.imageContentsHash;
            }
            var slice = new Color32[w * h];
            int offset = z * w * h;
            for (int i = 0; i < w * h; i++) slice[i] = FilterChannel(s_cachedPreviewVolPixels[offset + i], previewChannel);
            previewTex.SetPixels32(slice);
            previewTex.Apply(false, false);
        }

        private static void EnsurePreviewTex(ref Texture2D tex, int w, int h)
        {
            if (tex != null && (tex.width != w || tex.height != h))
            {
                DestroyImmediate(tex);
                tex = null;
            }
            if (tex == null)
            {
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
            }
        }

        private static Color32 FilterChannel(Color32 c, int channel)
        {
            switch (channel)
            {
                case 1: return new Color32(c.r, c.r, c.r, 255);
                case 2: return new Color32(c.g, c.g, c.g, 255);
                case 3: return new Color32(c.b, c.b, c.b, 255);
                case 4: return new Color32(c.a, c.a, c.a, 255);
                default: return new Color32(c.r, c.g, c.b, 255);
            }
        }

        private static string ToAbsoluteProjectPath(string assetRelPath)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (string.IsNullOrEmpty(assetRelPath)) return Application.dataPath;
            return Path.GetFullPath(Path.Combine(projectRoot, assetRelPath));
        }

        private static string ToRelativeAssetPath(string absolutePath)
        {
            string fullAssets = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
            string fullPicked = Path.GetFullPath(absolutePath).Replace('\\', '/').TrimEnd('/');
            if (fullPicked.Equals(fullAssets, StringComparison.OrdinalIgnoreCase)) return "Assets";
            if (fullPicked.StartsWith(fullAssets + "/", StringComparison.OrdinalIgnoreCase))
                return "Assets" + fullPicked.Substring(fullAssets.Length);
            return null;
        }
    }
}
