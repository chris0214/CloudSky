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

        private static Vector2 s_lastMiniMapStrokeUV;

        /// <summary>
        /// 绘制内嵌的俯视雷达手绘云图画板（实时显示当前镜头坐标、FOV 视野扇形、距离雷达圈，支持最大 160km 全天穹绘制）。
        /// </summary>
        public static bool DrawCloudPainter(
            CloudSkyUdsClouds sources,
            CloudSkyUdsSettings settings,
            ref int brushMode,
            ref float brushRadius,
            ref float brushStrength,
            UnityEngine.Object settingsOwner = null,
            float maxCloudDistance = 70000f,
            Vector2 windXZ = default)
        {
            if (sources == null || settings == null)
            {
                EditorGUILayout.HelpBox(CloudSkyLoc.Tr(
                    "请先在三维云层页启用立体体积主云。",
                    "先に3D雲タブでメイン雲を有効にしてください。",
                    "Enable the 3D primary cloud layer first."), MessageType.Info);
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

            // 读取当前活动镜头（优先 SceneView 镜头，回退 Camera.main）
            Camera sceneCam = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : null;
            Camera mainCam = Camera.main;
            Camera activeCam = sceneCam != null ? sceneCam : mainCam;
            Vector3 camPos = activeCam != null ? activeCam.transform.position : Vector3.zero;
            Vector2 camXZ = new Vector2(camPos.x, camPos.z);
            Vector2 lookDirXZ = Vector2.up;
            float horizHalfFovDeg = 42f;
            if (activeCam != null)
            {
                Vector3 fwd = activeCam.transform.forward;
                Vector2 f2 = new Vector2(fwd.x, fwd.z);
                if (f2.sqrMagnitude < 1e-4f)
                {
                    Vector3 up3 = activeCam.transform.up;
                    f2 = new Vector2(up3.x, up3.z);
                }
                if (f2.sqrMagnitude > 1e-6f)
                    lookDirXZ = f2.normalized;
                float vRad = activeCam.fieldOfView * Mathf.Deg2Rad;
                float hRad = 2f * Mathf.Atan(Mathf.Tan(vRad * 0.5f) * Mathf.Max(activeCam.aspect, 0.5f));
                horizHalfFovDeg = Mathf.Clamp(hRad * Mathf.Rad2Deg * 0.5f, 15f, 75f);
            }

            bool modified = false;
            NNKCloudGuiStyle.BeginCard(
                CloudSkyLoc.Tr("俯视雷达手绘云图画板 (实时镜头定位 · 全天穹覆盖)", "トップダウン雲ペイントレーダー", "Top-Down Sky Radar Cloud Painter"),
                NNKCloudGuiStyle.AccentGold,
                $"{paintTex.width}×{paintTex.height} · {(settings.CloudPaintWorldSize * 0.001f):0}km");
            NNKCloudGuiStyle.DrawMutedNote(CloudSkyLoc.Tr(
                "青色圆点与扇形 = 你当前的镜头位置与视线范围 | R 红：挖晴空洞 · G 绿：铺积云带 · B 蓝：造局部浓云",
                "水色の点と扇形＝現在のカメラ位置と視界範囲 | R赤:晴天穴 · G緑:積雲帯 · B青:局地嵐雲",
                "Cyan dot & cone = current camera & FOV | R: Clear Hole · G: Cumulus Belt · B: Local Storm"));

            EditorGUI.BeginChangeCheck();
            bool nextUsePaint = EditorGUILayout.Toggle(
                CloudSkyLoc.Tr("启用手绘云图覆盖", "手描き雲マップを有効化", "Enable Cloud Paint Override"), settings.UseCloudPaint);
            float nextOpacity = EditorGUILayout.Slider(
                CloudSkyLoc.Tr("手绘干预权重", "手描き反映強度", "Paint Blend Weight"), settings.CloudPaintOpacity, 0f, 1f);
            Vector2 nextCenter = EditorGUILayout.Vector2Field(
                CloudSkyLoc.Tr("画板世界中心 XZ (m)", "キャンバス中心 XZ (m)", "Canvas Center XZ (m)"), settings.CloudPaintCenterXZ);
            float nextSize = EditorGUILayout.Slider(
                CloudSkyLoc.Tr("画板世界范围 (m)", "キャンバス範囲 (m)", "Canvas World Span (m)"),
                Mathf.Clamp(settings.CloudPaintWorldSize, 6000f, 160000f), 6000f, 160000f);
            if (EditorGUI.EndChangeCheck())
            {
                if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Edit CloudSky Paint Settings");
                settings.UseCloudPaint = nextUsePaint;
                settings.CloudPaintOpacity = nextOpacity;
                settings.CloudPaintCenterXZ = nextCenter;
                settings.CloudPaintWorldSize = nextSize;
                modified = true;
            }

            // 快捷定位与尺幅预设栏（彻底解决“只能画头顶一小块”与“找不到当前镜头”）
            GUILayout.Space(2f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "📍 中心对齐当前镜头", "📍 カメラ位置へ中心移動", "📍 Center on Camera",
                    "将画板世界中心 XZ 一键移到当前 Scene 镜头脚下",
                    "キャンバスの中心を現在のカメラXZ座標に合わせます",
                    "Snap CloudPaintCenterXZ to the current camera XZ position"), 21f))
                {
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Center Cloud Paint on Camera");
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    modified = true;
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "近景 30km", "近景 30km", "Near 30km"), 21f))
                {
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Set Cloud Paint 30km");
                    settings.CloudPaintWorldSize = 30000f;
                    modified = true;
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "广域 80km", "広域 80km", "Wide 80km"), 21f))
                {
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Set Cloud Paint 80km");
                    settings.CloudPaintWorldSize = 80000f;
                    modified = true;
                }
                float fullDomeSize = Mathf.Clamp(Mathf.Round(maxCloudDistance * 2f / 1000f) * 1000f, 80000f, 160000f);
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    $"全天穹 {(fullDomeSize * 0.001f):0}km", $"全天球 {(fullDomeSize * 0.001f):0}km", $"Full Sky {(fullDomeSize * 0.001f):0}km",
                    "将画板范围扩展至覆盖整个最大云层视距直径，连地平线远景云也能直接手绘！",
                    "雲の最大描画距離全体をカバーする広さに拡大します",
                    "Expand canvas to cover the entire MaxCloudDistance horizon diameter"), 21f))
                {
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Set Cloud Paint Full Dome");
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    settings.CloudPaintWorldSize = fullDomeSize;
                    modified = true;
                }
            }

            GUILayout.Space(4f);
            brushMode = GUILayout.SelectionGrid(brushMode, new[]
            {
                CloudSkyLoc.Tr("橡皮擦（恢复自然云）", "消しゴム（自然雲へ戻す）", "Eraser (Natural)"),
                CloudSkyLoc.Tr("R · 挖出晴空洞", "R · 晴天ホール", "R · Clear Sky Hole"),
                CloudSkyLoc.Tr("G · 铺设积云带", "G · 積雲ベルト", "G · Cumulus Belt"),
                CloudSkyLoc.Tr("B · 堆积局部浓云", "B · 局地嵐雲", "B · Local Storm")
            }, 2);
            float worldBrushRadiusKm = brushRadius * settings.CloudPaintWorldSize * 0.001f;
            brushRadius = EditorGUILayout.Slider(
                $"{CloudSkyLoc.Tr("画笔半径", "ブラシ半径", "Brush Radius")} (~{worldBrushRadiusKm:0.1} km)", brushRadius, 0.015f, 0.30f);
            brushStrength = EditorGUILayout.Slider(
                CloudSkyLoc.Tr("单笔浓度", "ブラシ濃度", "Brush Strength"), brushStrength, 0.10f, 1.0f);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(CloudSkyLoc.Tr("清空画板", "クリア", "Clear Canvas"), GUILayout.Height(22f)))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Clear CloudSky Paint");
                    ClearPaintTexture(paintTex);
                    modified = true;
                }
                if (GUILayout.Button(CloudSkyLoc.Tr("示例：镜头前方破云晴空洞", "例：視界前方に晴天穴", "Demo: Clear Hole Ahead"), GUILayout.Height(22f)))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Preset CloudSky Clear Hole");
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Preset CloudSky Clear Hole");
                    ClearPaintTexture(paintTex);
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    if (settings.CloudPaintWorldSize < 60000f) settings.CloudPaintWorldSize = 80000f;
                    Vector2 aheadWorld = camXZ + lookDirXZ * Mathf.Min(9000f, settings.CloudPaintWorldSize * 0.20f);
                    Vector2 aheadUV = WorldXZToPaintUV(aheadWorld, settings.CloudPaintCenterXZ, settings.CloudPaintWorldSize);
                    StampRadialBrush(paintTex, aheadUV, 0.18f, 1.0f, new Color(1f, 0f, 0f, 1f));
                    settings.UseV11CoverageSlider = true;
                    settings.CloudCoverage = 7.6f;
                    settings.CloudDensity = settings.GetEffectiveInternalDensity();
                    settings.UseCloudPaint = true;
                    modified = true;
                }
                if (GUILayout.Button(CloudSkyLoc.Tr("示例：镜头前方局部风暴", "例：視界前方に局地嵐雲", "Demo: Storm Ahead"), GUILayout.Height(22f)))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Preset CloudSky Local Storm");
                    if (settingsOwner != null) Undo.RecordObject(settingsOwner, "Preset CloudSky Local Storm");
                    ClearPaintTexture(paintTex);
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    if (settings.CloudPaintWorldSize < 60000f) settings.CloudPaintWorldSize = 80000f;
                    Vector2 aheadWorld = camXZ + lookDirXZ * Mathf.Min(14000f, settings.CloudPaintWorldSize * 0.24f);
                    Vector2 aheadUV = WorldXZToPaintUV(aheadWorld, settings.CloudPaintCenterXZ, settings.CloudPaintWorldSize);
                    StampRadialBrush(paintTex, aheadUV, 0.18f, 1.0f, new Color(0f, 0f, 1f, 1f));
                    settings.UseV11CoverageSlider = true;
                    settings.CloudCoverage = 1.6f;
                    settings.CloudDensity = settings.GetEffectiveInternalDensity();
                    settings.UseCloudPaint = true;
                    modified = true;
                }
            }

            // 全屏游戏级大地图主入口按钮
            if (NNKCloudGuiStyle.DrawAccentButton(
                CloudSkyLoc.Tr("🗺 按 M 打开全屏「天穹战术气象大地图」（支持滚轮缩放 / 地形轮廓 / 双击看云）",
                    "🗺 [M] 全画面「スカイ戦術気象マップ」を開く（ズーム・地形・ダブルクリック視線移動）",
                    "🗺 Open Full-Screen Sky Tactical Map [M] (Zoom / World Blueprint / Double-Click Look)"),
                NNKCloudGuiStyle.AccentPrimary, 30f))
            {
                CloudSkyTacticalMapWindow.OpenForProfile(settingsOwner as CloudSkyProfile);
            }

            GUILayout.Space(6f);
            float maxCanvasPx = Mathf.Clamp(EditorGUIUtility.currentViewWidth - 56f, 240f, 380f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                Rect canvasRect = GUILayoutUtility.GetRect(maxCanvasPx, maxCanvasPx, GUILayout.Width(maxCanvasPx), GUILayout.Height(maxCanvasPx));
                var ownerProfile = settingsOwner as CloudSkyProfile;
                if (ownerProfile != null)
                {
                    EditorGUI.DrawRect(new Rect(canvasRect.x - 1f, canvasRect.y - 1f, canvasRect.width + 2f, canvasRect.height + 2f),
                        new Color(0.24f, 0.42f, 0.62f, 0.90f));
                    int mappedTool = brushMode == 0 ? 5 : brushMode;
                    CloudSkyTacticalMapWindow.RenderMiniMapPreview(canvasRect, ownerProfile, settings, paintTex,
                        activeCam, camXZ, lookDirXZ, horizHalfFovDeg, mappedTool, brushRadius);
                }
                else
                {
                    DrawRadarCanvasOverlay(canvasRect, paintTex, settings, camXZ, lookDirXZ, horizHalfFovDeg, mainCam, maxCloudDistance, windXZ, brushMode, brushRadius);
                }

                Event e = Event.current;
                if (e != null && canvasRect.Contains(e.mousePosition))
                {
                    if (e.type == EventType.MouseMove)
                        HandleUtility.Repaint();

                    if (e.type == EventType.MouseDown && e.button == 0 && ((e.modifiers & EventModifiers.Alt) != 0 || e.clickCount == 2))
                    {
                        Vector2 clickUV = new Vector2(
                            (e.mousePosition.x - canvasRect.xMin) / canvasRect.width,
                            1f - (e.mousePosition.y - canvasRect.yMin) / canvasRect.height);
                        Vector2 clickWorld = settings.CloudPaintCenterXZ + (clickUV - new Vector2(0.5f, 0.5f)) * settings.CloudPaintWorldSize;
                        SceneView sv = SceneView.lastActiveSceneView;
                        if (sv != null && sv.camera != null)
                        {
                            Vector3 cp = sv.camera.transform.position;
                            float cloudY = ownerProfile != null ? (ownerProfile.CloudBase + ownerProfile.CloudThickness * 0.32f) : 1000f;
                            Vector3 dir = new Vector3(clickWorld.x, Mathf.Max(cloudY, cp.y + 80f), clickWorld.y) - cp;
                            if (dir.sqrMagnitude > 1f)
                            {
                                sv.LookAtDirect(cp + dir.normalized * sv.cameraDistance, Quaternion.LookRotation(dir.normalized, Vector3.up));
                                sv.Repaint();
                            }
                        }
                        e.Use();
                    }
                    else if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0)
                    {
                        Vector2 uv = new Vector2(
                            (e.mousePosition.x - canvasRect.xMin) / canvasRect.width,
                            1f - (e.mousePosition.y - canvasRect.yMin) / canvasRect.height);
                        if (e.type == EventType.MouseDown)
                        {
                            Undo.RegisterCompleteObjectUndo(paintTex, "Paint CloudSky Canvas");
                            if (settingsOwner != null && !settings.UseCloudPaint)
                                Undo.RecordObject(settingsOwner, "Enable CloudSky Paint");
                            s_lastMiniMapStrokeUV = uv;
                        }
                        int mappedTool = brushMode == 0 ? 5 : brushMode;
                        CloudSkyTacticalMapWindow.ApplyToolAtUV(paintTex, s_lastMiniMapStrokeUV, uv, brushRadius, brushStrength, mappedTool, e.type == EventType.MouseDrag);
                        s_lastMiniMapStrokeUV = uv;
                        settings.UseCloudPaint = true;
                        e.Use();
                        modified = true;
                    }
                }
                GUILayout.FlexibleSpace();
            }

            // 实时镜头与鼠标雷达读数栏
            float camDistFromCenterKm = Vector2.Distance(camXZ, settings.CloudPaintCenterXZ) * 0.001f;
            bool camInside = Mathf.Abs(camXZ.x - settings.CloudPaintCenterXZ.x) <= settings.CloudPaintWorldSize * 0.5f
                          && Mathf.Abs(camXZ.y - settings.CloudPaintCenterXZ.y) <= settings.CloudPaintWorldSize * 0.5f;
            string camStatus = camInside
                ? CloudSkyLoc.Tr(
                    $"当前镜头 XZ: ({camXZ.x:0}, {camXZ.y:0}) m  |  画板半径: ±{(settings.CloudPaintWorldSize * 0.0005f):0.0} km",
                    $"カメラ XZ: ({camXZ.x:0}, {camXZ.y:0}) m  |  半径: ±{(settings.CloudPaintWorldSize * 0.0005f):0.0} km",
                    $"Camera XZ: ({camXZ.x:0}, {camXZ.y:0}) m  |  Span Radius: ±{(settings.CloudPaintWorldSize * 0.0005f):0.0} km")
                : CloudSkyLoc.Tr(
                    $"⚠ 当前镜头距画板中心 {camDistFromCenterKm:0.1} km（已超出画板边界，点击上方「📍 中心对齐当前镜头」即可拉回）",
                    $"⚠ カメラがキャンバス外 ({camDistFromCenterKm:0.1} km) にあります。「📍 カメラ位置へ中心移動」を押してください",
                    $"⚠ Camera is {camDistFromCenterKm:0.1} km from canvas center (outside bounds — click '📍 Center on Camera')");
            NNKCloudGuiStyle.DrawMutedNote(camStatus);

            NNKCloudGuiStyle.EndCard();
            return modified;
        }

        private static Vector2 WorldXZToPaintUV(Vector2 worldXZ, Vector2 centerXZ, float worldSize)
        {
            float span = Mathf.Max(worldSize, 100f);
            return new Vector2(
                (worldXZ.x - centerXZ.x) / span + 0.5f,
                (worldXZ.y - centerXZ.y) / span + 0.5f);
        }

        private static Vector2 PaintUVToLocalCanvas(Vector2 uv, float width, float height)
        {
            return new Vector2(uv.x * width, (1f - uv.y) * height);
        }

        private static void DrawRadarCanvasOverlay(
            Rect canvasRect,
            Texture2D paintTex,
            CloudSkyUdsSettings settings,
            Vector2 camXZ,
            Vector2 lookDirXZ,
            float horizHalfFovDeg,
            Camera mainCam,
            float maxCloudDistance,
            Vector2 windXZ,
            int brushMode,
            float brushRadius)
        {
            // 外框与底图
            EditorGUI.DrawRect(new Rect(canvasRect.x - 1f, canvasRect.y - 1f, canvasRect.width + 2f, canvasRect.height + 2f),
                new Color(0.22f, 0.30f, 0.40f, 0.95f));
            GUI.DrawTexture(canvasRect, paintTex, ScaleMode.StretchToFill, false);

            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            float w = canvasRect.width;
            float h = canvasRect.height;
            float worldSpan = Mathf.Max(settings.CloudPaintWorldSize, 1000f);
            float pxPerMeter = w / worldSpan;

            GUI.BeginClip(canvasRect);
            Handles.BeginGUI();
            Color prevHandleCol = Handles.color;
            try
            {
                // 1. 四象限网格细线
                Color gridCol = new Color(1f, 1f, 1f, 0.08f);
                EditorGUI.DrawRect(new Rect(w * 0.25f, 0f, 1f, h), gridCol);
                EditorGUI.DrawRect(new Rect(w * 0.50f, 0f, 1f, h), new Color(1f, 1f, 1f, 0.14f));
                EditorGUI.DrawRect(new Rect(w * 0.75f, 0f, 1f, h), gridCol);
                EditorGUI.DrawRect(new Rect(0f, h * 0.25f, w, 1f), gridCol);
                EditorGUI.DrawRect(new Rect(0f, h * 0.50f, w, 1f), new Color(1f, 1f, 1f, 0.14f));
                EditorGUI.DrawRect(new Rect(0f, h * 0.75f, w, 1f), gridCol);

                Vector2 camUV = WorldXZToPaintUV(camXZ, settings.CloudPaintCenterXZ, worldSpan);
                Vector2 camPt = PaintUVToLocalCanvas(camUV, w, h);

                // 2. 以当前镜头为圆心的同心距离雷达圈 + 最大云层视距圈
                float[] ringKmCandidates = worldSpan <= 36000f
                    ? new[] { 5f, 10f, 15f }
                    : (worldSpan <= 90000f ? new[] { 10f, 25f, 40f } : new[] { 15f, 35f, 70f });

                GUIStyle miniTag = EditorStyles.miniLabel;
                foreach (float rKm in ringKmCandidates)
                {
                    float rPx = rKm * 1000f * pxPerMeter;
                    if (rPx < 18f || rPx > w * 0.95f) continue;
                    Handles.color = new Color(0.56f, 0.82f, 1f, 0.20f);
                    Handles.DrawWireDisc(new Vector3(camPt.x, camPt.y, 0f), Vector3.forward, rPx);
                    GUI.Label(new Rect(camPt.x + 3f, camPt.y - rPx + 1f, 52f, 15f), $"{rKm:0}km", miniTag);
                }

                float horizonPx = Mathf.Max(maxCloudDistance, 12000f) * pxPerMeter;
                if (horizonPx >= 24f && horizonPx <= w * 0.98f)
                {
                    Handles.color = new Color(0.98f, 0.78f, 0.32f, 0.32f);
                    Handles.DrawWireDisc(new Vector3(camPt.x, camPt.y, 0f), Vector3.forward, horizonPx);
                }

                // 3. 主相机 (Main Camera / 出生点参考) 标记（若与当前 Scene 镜头不重合）
                if (mainCam != null)
                {
                    Vector2 mainXZ = new Vector2(mainCam.transform.position.x, mainCam.transform.position.z);
                    if (Vector2.Distance(mainXZ, camXZ) > worldSpan * 0.015f)
                    {
                        Vector2 mPt = PaintUVToLocalCanvas(WorldXZToPaintUV(mainXZ, settings.CloudPaintCenterXZ, worldSpan), w, h);
                        Handles.color = new Color(0.98f, 0.82f, 0.28f, 0.90f);
                        Handles.DrawSolidDisc(new Vector3(mPt.x, mPt.y, 0f), Vector3.forward, 3.5f);
                        GUI.Label(new Rect(mPt.x + 5f, mPt.y - 7f, 46f, 15f), "MainCam", miniTag);
                    }
                }

                // 4. 当前活动镜头视线扇形 (FOV Frustum Cone) + 中心箭头 + 定位发光点
                Vector2 guiLook = new Vector2(lookDirXZ.x, -lookDirXZ.y).normalized;
                float coneReachPx = Mathf.Clamp(Mathf.Min(maxCloudDistance * pxPerMeter, w * 0.62f), 48f, w * 0.85f);
                const int fanSegs = 18;
                Vector3 origin3 = new Vector3(camPt.x, camPt.y, 0f);
                Color fanFill = new Color(0.22f, 0.78f, 0.98f, 0.16f);
                for (int s = 0; s < fanSegs; s++)
                {
                    float a0 = Mathf.Lerp(-horizHalfFovDeg, horizHalfFovDeg, (float)s / fanSegs) * Mathf.Deg2Rad;
                    float a1 = Mathf.Lerp(-horizHalfFovDeg, horizHalfFovDeg, (float)(s + 1) / fanSegs) * Mathf.Deg2Rad;
                    Vector2 d0 = Rotate2D(guiLook, a0) * coneReachPx;
                    Vector2 d1 = Rotate2D(guiLook, a1) * coneReachPx;
                    Handles.color = fanFill;
                    Handles.DrawAAConvexPolygon(origin3,
                        new Vector3(camPt.x + d0.x, camPt.y + d0.y, 0f),
                        new Vector3(camPt.x + d1.x, camPt.y + d1.y, 0f));
                }

                Vector2 leftEdge = Rotate2D(guiLook, -horizHalfFovDeg * Mathf.Deg2Rad) * coneReachPx;
                Vector2 rightEdge = Rotate2D(guiLook, horizHalfFovDeg * Mathf.Deg2Rad) * coneReachPx;
                Handles.color = new Color(0.32f, 0.86f, 1.0f, 0.72f);
                Handles.DrawAAPolyLine(2f, origin3, new Vector3(camPt.x + leftEdge.x, camPt.y + leftEdge.y, 0f));
                Handles.DrawAAPolyLine(2f, origin3, new Vector3(camPt.x + rightEdge.x, camPt.y + rightEdge.y, 0f));

                // 视线正前中轴虚线/箭头
                Vector2 fwdTip = camPt + guiLook * (coneReachPx * 0.82f);
                Handles.color = new Color(0.55f, 0.94f, 1.0f, 0.92f);
                Handles.DrawAAPolyLine(2.4f, origin3, new Vector3(fwdTip.x, fwdTip.y, 0f));

                // 镜头位置外圈 + 实心点
                Handles.color = new Color(0.06f, 0.12f, 0.18f, 0.95f);
                Handles.DrawSolidDisc(origin3, Vector3.forward, 6.2f);
                Handles.color = new Color(0.28f, 0.90f, 1.0f, 1.0f);
                Handles.DrawSolidDisc(origin3, Vector3.forward, 4.4f);

                // 5. 右上角风向小箭头 + 东南西北方位标
                GUI.Label(new Rect(w * 0.5f - 18f, 2f, 42f, 16f), "N (+Z)", miniTag);
                GUI.Label(new Rect(w * 0.5f - 16f, h - 17f, 42f, 16f), "S (-Z)", miniTag);
                GUI.Label(new Rect(4f, h * 0.5f - 8f, 42f, 16f), "W (-X)", miniTag);
                GUI.Label(new Rect(w - 38f, h * 0.5f - 8f, 36f, 16f), "E (+X)", miniTag);

                if (windXZ.sqrMagnitude > 1e-4f)
                {
                    Vector2 wGui = new Vector2(windXZ.x, -windXZ.y).normalized;
                    Vector2 wCenter = new Vector2(w - 28f, 24f);
                    Handles.color = new Color(0.75f, 0.88f, 1f, 0.78f);
                    Handles.DrawWireDisc(new Vector3(wCenter.x, wCenter.y, 0f), Vector3.forward, 13f);
                    Handles.DrawAAPolyLine(2.2f,
                        new Vector3(wCenter.x - wGui.x * 9f, wCenter.y - wGui.y * 9f, 0f),
                        new Vector3(wCenter.x + wGui.x * 9f, wCenter.y + wGui.y * 9f, 0f));
                    Handles.DrawSolidDisc(new Vector3(wCenter.x + wGui.x * 9f, wCenter.y + wGui.y * 9f, 0f), Vector3.forward, 2.6f);
                    GUI.Label(new Rect(w - 44f, 37f, 42f, 15f), CloudSkyLoc.Tr("风向", "風向", "Wind"), miniTag);
                }

                // 6. 鼠标悬停画笔预览圈与距离提示
                Vector2 localMouse = Event.current.mousePosition;
                if (localMouse.x >= 0f && localMouse.x <= w && localMouse.y >= 0f && localMouse.y <= h)
                {
                    Color ringCol = Color.white;
                    if (brushMode == 1) ringCol = new Color(1f, 0.38f, 0.38f, 0.92f);
                    else if (brushMode == 2) ringCol = new Color(0.38f, 0.96f, 0.52f, 0.92f);
                    else if (brushMode == 3) ringCol = new Color(0.42f, 0.68f, 1f, 0.92f);
                    Handles.color = ringCol;
                    Handles.DrawWireDisc(new Vector3(localMouse.x, localMouse.y, 0f), Vector3.forward, brushRadius * w);

                    Vector2 hoverUV = new Vector2(localMouse.x / w, 1f - localMouse.y / h);
                    Vector2 hoverWorld = settings.CloudPaintCenterXZ + (hoverUV - new Vector2(0.5f, 0.5f)) * worldSpan;
                    float distKm = Vector2.Distance(hoverWorld, camXZ) * 0.001f;
                    EditorGUI.DrawRect(new Rect(4f, h - 34f, 168f, 16f), new Color(0.05f, 0.08f, 0.12f, 0.78f));
                    GUI.Label(new Rect(8f, h - 35f, 164f, 16f),
                        CloudSkyLoc.Tr($"光标距镜头: {distKm:0.1} km", $"カメラ距離: {distKm:0.1} km", $"Cursor Dist: {distKm:0.1} km"),
                        miniTag);
                }
            }
            finally
            {
                Handles.color = prevHandleCol;
                Handles.EndGUI();
                GUI.EndClip();
            }
        }

        private static Vector2 Rotate2D(Vector2 v, float rad)
        {
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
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

        public static bool EnsurePaintTextureReadable(Texture2D tex)
        {
            if (tex == null) return false;
            if (tex.isReadable) return true;
            string assetPath = AssetDatabase.GetAssetPath(tex);
            if (!string.IsNullOrEmpty(assetPath) && AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.isReadable = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            return tex.isReadable;
        }

        public static void ClearPaintTexture(Texture2D tex)
        {
            if (!EnsurePaintTextureReadable(tex)) return;
            var pixels = new Color32[tex.width * tex.height];
            var clear = new Color32(0, 0, 0, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            EditorUtility.SetDirty(tex);
        }

        public static void StampRadialBrush(Texture2D tex, Vector2 centerUV, float radius, float strength, Color targetColor)
        {
            if (!EnsurePaintTextureReadable(tex)) return;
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
                // 画板最外框 4% 像素自动平滑羽化归零，防止画到边界时在远方天际留下方形硬切边
                float uEdge = Mathf.Min((float)x / Mathf.Max(w - 1, 1), (float)(w - 1 - x) / Mathf.Max(w - 1, 1));
                float vEdge = Mathf.Min((float)y / Mathf.Max(h - 1, 1), (float)(h - 1 - y) / Mathf.Max(h - 1, 1));
                float borderFeather = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(uEdge, vEdge) / 0.04f));

                float falloff = (1f - d * d);
                float alpha = Mathf.Clamp01(falloff * falloff * strength);
                int idx = y * w + x;
                Color cur = pixels[idx];
                Color effTarget = targetColor * borderFeather;
                Color next = Color.Lerp(cur, effTarget, alpha) * borderFeather + Color.black * (1f - borderFeather);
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
