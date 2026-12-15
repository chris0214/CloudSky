using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    /// <summary>
    /// CloudSky Studio 主工作台：
    /// 圆角深色极简界面、中/日/英三语实时切换、6 套核心常用预设（晴/云/晚霞/蓝调/雨/雪）、
    /// 常用/专家双档参数分层与一键发布 VRChat 零脚本天空材质。
    /// </summary>
    public sealed class CloudSkyAuthoringWindow : EditorWindow
    {
        private const string DefaultProfile = "Assets/CloudSky/Profiles/Studio.asset";
        private const int PreviewViewSamples = 64;
        private const int PreviewSunSamples = 12;
        private const string PreviewQualityKey = "CloudSky.SkyStudio.SceneQuality.";
        private const string ExpertModeKey = "CloudSky.Studio.ExpertMode";
        private const int CustomPreviewQuality = 4;
        private readonly CloudSkyWeatherPanel weatherPanel = new CloudSkyWeatherPanel();
        private const int FollowProfileQuality = 3;
        private const string SpatialBudgetKey = PreviewQualityKey + "SpatialBudget";
        private static readonly Quaternion GroundViewRotation = Quaternion.Euler(-14f, 140f, 0f);

        // --- 保持序列化与测试反射兼容的核心状态字段 ---
        [SerializeField] private CloudSkyProfile profile;
        [SerializeField] private Material source;
        [SerializeField] private Vector3 observationPosition = new Vector3(0f, 2f, 0f);
        [SerializeField] private int tab = 0; // 0:全部 1:云层 2:大气 3:日月星夜 4:天象雷电 5:发布与工坊
        [SerializeField] private int faceSize = 1024;
        [SerializeField] private int bakeViewSamples = 192;
        [SerializeField] private int bakeSunSamples = 64;
        [SerializeField] private string outputFolder = "Assets/CloudSkyBakes";
        [SerializeField] private string outputName = "MySky";
        [SerializeField] private float hoursPerSecond = 0.1f;
        [SerializeField] private bool syncLighting = true;
        [SerializeField] private Vector2 scroll;
        [SerializeField] private string lastOutput;
        [SerializeField] private bool resumeAfterReload;
        [SerializeField] private bool resumeAnimationPlaying;
        [SerializeField] private bool resumeSolarPlaying;

        // --- 折叠卡片与子视图状态 ---
        [SerializeField] private string searchQuery = "";
        [SerializeField] private int publishSubTab = 0;
        [SerializeField] private bool foldPrimaryClouds = true;
        [SerializeField] private bool foldHighAndSpecialtyClouds = true;
        [SerializeField] private bool foldAtmosphereExposure = true;
        [SerializeField] private bool foldCloudLightAndFog = true;
        [SerializeField] private bool foldCelestialSunMoon = true;
        [SerializeField] private bool foldStarsGalaxyAurora = true;
        [SerializeField] private bool foldStormAndCycle = true;
        [SerializeField] private bool foldOpticsHalosFlare = true;
        [SerializeField] private bool foldLegacyVolumeSources = false;

        // --- 内嵌噪声烘焙 / 曲线 / 手绘画板状态 ---
        private readonly NNKCloudTextureBakerConfig bakerConfig = new NNKCloudTextureBakerConfig();
        private ComputeShader bakerComputeShader;
        private int bakerPreviewTarget;
        private int bakerPreviewChannel;
        private float bakerPreviewSlice = 0.25f;
        private Texture2D bakerPreviewTex;
        private int painterBrushMode = 1;
        private float painterBrushRadius = 0.12f;
        private float painterBrushStrength = 0.75f;

        // --- 实时预览与时钟生命周期状态 ---
        private CloudSkyPreviewRenderer renderer;
        private CloudSkyLiveShadows liveShadows;
        [SerializeField] private bool liveGroundShadow = true;
        [SerializeField] private bool liveSceneShadow;
        [SerializeField] private float liveSceneShadowWidth = 20000f;
        [SerializeField] private float liveGroundStrength = 1f;
        [SerializeField] private bool liveVolume;
        [SerializeField] private float liveShaftHaze = 0.35f;
        private readonly CloudSkyPreviewCompilation compilation = new CloudSkyPreviewCompilation();
        private CloudSkyProfile runtimeProfile;
        private CloudSkyProfile boundProfile;
        private SerializedObject serializedProfile;
        private bool previewEnabled;
        private bool solarPlaying;
        private bool animationPlaying;
        private bool resumeAfterSave;
        private int resumeSceneHandle;
        private int previewGeneration;
        private bool restoringSceneState;
        private double lastTick;
        private double lastRender;
        private double animationTime;
        private float solarTime;
        private double trackedAnimationTime;
        private float trackedSolarTime;
        private Vector3Int solarCalendar;
        private Vector3Int trackedCalendar;
        private bool needsRefresh;
        private string trackedCloudFamilySource;
        private string error;
        private ScenePreviewState original;
        private Material previousPublishedSkybox;
        private static CloudSkyAuthoringWindow s_liveInstance;

        internal CloudSkyProfile ActiveProfile => profile;

        internal static CloudSkyProfile GetEffectivePreviewProfile(CloudSkyProfile target, out double animSeconds)
        {
            if (s_liveInstance != null && s_liveInstance.previewEnabled && s_liveInstance.profile == target)
            {
                animSeconds = s_liveInstance.animationTime;
                return s_liveInstance.runtimeProfile != null ? s_liveInstance.runtimeProfile : target;
            }
            animSeconds = target != null ? target.AnimationTimeSeconds : 0d;
            return target;
        }

        internal void NotifyExternalProfileChanged()
        {
            if (serializedProfile != null)
                serializedProfile.Update();
            needsRefresh = true;
            Repaint();
        }

        private static bool ExpertMode
        {
            get => EditorPrefs.GetBool(ExpertModeKey, false);
            set => EditorPrefs.SetBool(ExpertModeKey, value);
        }

        private sealed class ScenePreviewState
        {
            public Scene Scene;
            public Material Skybox;
            public Light Sun;
            public Quaternion SunRotation;
            public Color SunColor;
            public float SunIntensity;
            public AmbientMode AmbientMode;
            public Color Sky, Equator, Ground;
            public float AmbientIntensity;
            public float ReflectionIntensity;
            public int ReflectionBounces;
            public DefaultReflectionMode DefaultReflectionMode;
            public Texture CustomReflection;

            public static ScenePreviewState Capture()
            {
                Light sun = RenderSettings.sun;
                return new ScenePreviewState
                {
                    Scene = SceneManager.GetActiveScene(),
                    Skybox = RenderSettings.skybox,
                    Sun = sun,
                    SunRotation = sun != null ? sun.transform.rotation : Quaternion.identity,
                    SunColor = sun != null ? sun.color : Color.white,
                    SunIntensity = sun != null ? sun.intensity : 1f,
                    AmbientMode = RenderSettings.ambientMode,
                    Sky = RenderSettings.ambientSkyColor,
                    Equator = RenderSettings.ambientEquatorColor,
                    Ground = RenderSettings.ambientGroundColor,
                    AmbientIntensity = RenderSettings.ambientIntensity,
                    ReflectionIntensity = RenderSettings.reflectionIntensity,
                    ReflectionBounces = RenderSettings.reflectionBounces,
                    DefaultReflectionMode = RenderSettings.defaultReflectionMode,
                    CustomReflection = RenderSettings.customReflectionTexture
                };
            }

            public void RestoreLighting()
            {
                RenderSettings.ambientMode = AmbientMode;
                RenderSettings.ambientSkyColor = Sky;
                RenderSettings.ambientEquatorColor = Equator;
                RenderSettings.ambientGroundColor = Ground;
                RenderSettings.ambientIntensity = AmbientIntensity;
                RenderSettings.reflectionIntensity = ReflectionIntensity;
                RenderSettings.reflectionBounces = ReflectionBounces;
                RenderSettings.customReflectionTexture = CustomReflection;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode;
                RestoreSun();
            }

            public void RestoreSun()
            {
                if (Sun == null)
                    return;
                Sun.transform.rotation = SunRotation;
                Sun.color = SunColor;
                Sun.intensity = SunIntensity;
            }
        }

        // =====================================================================
        // 顶部菜单入口与内部样本打开兼容接口
        // =====================================================================
        [MenuItem("Tools/CloudSky/CloudSky Studio", priority = -25)]
        public static void Open()
        {
            var window = GetWindow<CloudSkyAuthoringWindow>();
            if (window.resumeAfterReload && !window.previewEnabled)
                window.ResumeReloadedPreview();
            bool firstPreview = !window.previewEnabled && !window.resumeAfterReload;
            window.titleContent = new GUIContent("CloudSky Studio");
            window.minSize = new Vector2(460f, 600f);
            if (window.profile == null)
            {
                window.profile = CloudSkyContinuousBanks.EnsureUserEditableDefaultSky();
                if (window.profile == null)
                    window.profile = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(DefaultProfile);
                if (window.profile == null)
                {
                    Material material = RenderSettings.skybox;
                    if (material == null || material.shader.name != CloudSkyBuilder.ShaderName)
                        material = AssetDatabase.LoadAssetAtPath<Material>(CloudSkyBuilder.Presets + "/Day.mat");
                    if (material != null)
                    {
                        window.profile = CloudSkyProfile.CreateFromMaterial(material, DefaultProfile);
                        window.profile.EnableUnifiedTime();
                        EditorUtility.SetDirty(window.profile);
                        AssetDatabase.SaveAssetIfDirty(window.profile);
                    }
                }
            }
            window.BindProfile();
            if (window.profile != null)
            {
                window.StartPreview();
                if (firstPreview && window.profile.AuroraEnabled)
                    window.SetClockPlayback(false, true);
            }
            window.Show();
        }

        public static void OpenLegacyMenu() => Open();

        public static void OpenReady()
        {
            EditorApplication.delayCall += Open;
        }

        public static void OpenClearDaySample()
        {
            OpenCloudReview(CloudSkyWeatherPresets.Root + "/Sunny.asset", new Vector3(0f, 2f, 0f), GroundViewRotation);
        }

        public static void OpenCloudFamilyReview()
        {
            OpenCloudReview("Assets/CloudSky/Profiles/CloudFamilies/Stratocumulus.asset",
                new Vector3(0f, 2f, 0f), Quaternion.Euler(-15f, 120f, 0f));
        }

        public static void OpenCloudCompositions()
        {
            OpenCloudReview(CloudSkyWeatherPresets.Root + "/BillowingBank.asset",
                new Vector3(0f, 2f, 0f), Quaternion.Euler(-18f, 120f, 0f));
        }

        public static void OpenThunderheadComposition()
        {
            Vector3 observer = new Vector3(20000f, 2f, 5000f);
            string updated = CloudSkyWeatherPresets.Root + "/LocalThunderhead.asset";
            string path = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(updated) != null ? updated
                : CloudSkyReferenceClouds.CompositionRoot + "/LocalThunderhead.asset";
            OpenCloudReview(path, observer,
                Quaternion.LookRotation(new Vector3(30000f, 5500f, 24000f) - observer));
        }

        public static void OpenWeatherPresets()
        {
            var p = CloudSkyContinuousBanks.EnsureUserEditableDefaultSky();
            string path = p != null ? AssetDatabase.GetAssetPath(p) : CloudSkyContinuousBanks.SkyPath;
            OpenCloudReview(path, new Vector3(0f, 2f, 0f), GroundViewRotation);
        }

        internal static void OpenCloudReview(string path, Vector3 observer, Quaternion rotation, bool groundReview = false)
        {
            var sample = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(path);
            if (sample == null)
            {
                Debug.LogError("CloudSky: Missing profile " + path);
                return;
            }
            var window = GetWindow<CloudSkyAuthoringWindow>();
            window.CommitClocks();
            window.StopPreview();
            window.profile = sample;
            window.observationPosition = observer;
            window.tab = groundReview ? 2 : 1;
            if (groundReview) window.syncLighting = true;
            window.titleContent = new GUIContent("CloudSky Studio");
            window.minSize = new Vector2(460f, 600f);
            window.BindProfile();
            window.StartPreview();
            window.FocusObservationRotation(rotation);
            window.Show();
        }

        [MenuItem("Tools/CloudSky/Play or Pause Sky Animation %&p", priority = -15)]
        public static void ToggleSkyAnimation()
        {
            if (!CanToggleSkyAnimation())
                return;
            var window = GetWindow<CloudSkyAuthoringWindow>();
            if (window.profile == null)
                return;
            window.BindProfile();
            window.SetClockPlayback(false, !(window.previewEnabled && window.animationPlaying));
        }

        [MenuItem("Tools/CloudSky/Play or Pause Sky Animation %&p", true)]
        private static bool CanToggleSkyAnimation()
        {
            return HasOpenInstances<CloudSkyAuthoringWindow>()
                && !EditorGUIUtility.editingTextField && !EditorApplication.isCompiling
                && !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        // =====================================================================
        // 窗口与场景生命周期回调
        // =====================================================================
        private void OnEnable()
        {
            s_liveInstance = this;
            titleContent = new GUIContent("CloudSky Studio");
            lastTick = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            CloudSkyShaderWarmup.Changed += Repaint;
            Undo.undoRedoPerformed += OnUndoRedo;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorSceneManager.sceneSaved += OnSceneSaved;
            EditorSceneManager.sceneClosing += OnSceneClosing;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
            SceneView.duringSceneGui += OnSceneGUIForPainterRadar;
            if (resumeAfterReload)
                EditorApplication.delayCall += ResumeReloadedPreview;
        }

        private void OnDisable()
        {
            if (s_liveInstance == this)
                s_liveInstance = null;
            if (previewEnabled)
                RememberPlayback();
            CommitClocks();
            ReleasePreview(true);
            EditorApplication.update -= Tick;
            CloudSkyShaderWarmup.Changed -= Repaint;
            Undo.undoRedoPerformed -= OnUndoRedo;
            AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneSaved -= OnSceneSaved;
            EditorSceneManager.sceneClosing -= OnSceneClosing;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
            SceneView.duringSceneGui -= OnSceneGUIForPainterRadar;
            if (runtimeProfile != null)
                DestroyImmediate(runtimeProfile);
            runtimeProfile = null;
            if (bakerPreviewTex != null)
                DestroyImmediate(bakerPreviewTex);
            bakerPreviewTex = null;
        }

        private void OnSceneGUIForPainterRadar(SceneView sv)
        {
            if (tab == 5 && publishSubTab == 3 && Event.current != null && Event.current.type == EventType.Repaint)
                Repaint();
        }

        private void BeforeReload()
        {
            resumeAfterReload = previewEnabled;
            resumeAnimationPlaying = animationPlaying;
            resumeSolarPlaying = solarPlaying;
            SaveProfile();
            ReleasePreview(true);
        }

        private void ResumeReloadedPreview()
        {
            if (this == null || !resumeAfterReload || previewEnabled)
                return;
            if (profile != null && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                bool playAnimation = resumeAnimationPlaying;
                bool playSolar = resumeSolarPlaying;
                BindProfile();
                StartPreview();
                animationPlaying = playAnimation;
                solarPlaying = playSolar;
                RememberPlayback();
            }
            else resumeAfterReload = false;
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                CommitClocks();
                StopPreview();
            }
        }

        private void OnSceneSaving(Scene scene, string path)
        {
            if (!previewEnabled || original == null || original.Scene != scene)
                return;
            CommitClocks();
            ReleasePreview(true);
            resumeAfterSave = true;
            resumeSceneHandle = scene.handle;
        }

        private void OnSceneSaved(Scene scene)
        {
            if (!resumeAfterSave || scene.handle != resumeSceneHandle)
                return;
            resumeAfterSave = false;
            int generation = previewGeneration;
            int savedHandle = scene.handle;
            EditorApplication.delayCall += () =>
            {
                if (this != null && generation == previewGeneration
                    && SceneManager.GetActiveScene().handle == savedHandle)
                    StartPreview();
            };
        }

        private void OnSceneClosing(Scene scene, bool removingScene)
        {
            if (restoringSceneState)
                return;
            if ((previewEnabled && original != null && original.Scene == scene)
                || (resumeAfterSave && resumeSceneHandle == scene.handle))
                StopForSceneChange();
        }

        private void OnActiveSceneChanged(Scene previous, Scene next)
        {
            if (restoringSceneState)
                return;
            if ((previewEnabled && original != null && original.Scene != next)
                || (resumeAfterSave && resumeSceneHandle != next.handle))
                StopForSceneChange();
        }

        private void StopForSceneChange()
        {
            CommitClocks();
            solarPlaying = animationPlaying = false;
            StopPreview();
            Repaint();
        }

        private void BindProfile()
        {
            if (boundProfile == profile && serializedProfile != null)
                return;
            bool resume = previewEnabled;
            StopPreview();
            if (runtimeProfile != null)
                DestroyImmediate(runtimeProfile);
            runtimeProfile = null;
            boundProfile = profile;
            serializedProfile = profile != null ? new SerializedObject(profile) : null;
            if (profile == null)
                return;
            if (profile.WeatherCycleEnabled || profile.WeatherCycleManualPhase >= 0f)
            {
                profile.WeatherCycleEnabled = false;
                profile.WeatherCycleManualPhase = -0.01f;
                EditorUtility.SetDirty(profile);
                serializedProfile.Update();
            }
            source = profile.SourceMaterial;
            solarTime = trackedSolarTime = profile.SolarTimeHours;
            solarCalendar = trackedCalendar = CloudSkyCelestialClock.Calendar(profile);
            animationTime = trackedAnimationTime = profile.AnimationTimeSeconds;
            runtimeProfile = Instantiate(profile);
            runtimeProfile.hideFlags = HideFlags.HideAndDontSave;
            solarPlaying = animationPlaying = false;
            needsRefresh = true;
            if (resume)
                StartPreview();
        }

        // =====================================================================
        // 主界面绘制 (Concept B 圆角深色自适应工作台)
        // =====================================================================
        private void OnGUI()
        {
            // 支持像开放世界游戏一样直接按 M 键弹出「天穹战术气象大地图」
            if (Event.current != null && Event.current.type == EventType.KeyDown
                && Event.current.keyCode == KeyCode.M && Event.current.modifiers == EventModifiers.None
                && !EditorGUIUtility.editingTextField && profile != null)
            {
                Event.current.Use();
                CloudSkyTacticalMapWindow.OpenForProfile(profile);
            }

            NNKCloudGuiStyle.DrawCanvasBackground(new Rect(0f, 0f, position.width, position.height));

            string[] qLabels = CloudSkyLoc.PreviewQualityLabels();
            string statusText = !previewEnabled
                ? CloudSkyLoc.Tr("○ 预览已暂停", "○ 一時停止", "○ Paused")
                : (compilation.NightEffectsPending || compilation.NightLightingPending || compilation.Pending)
                    ? CloudSkyLoc.Tr("● 着色器准备中…", "● シェーダー準備中…", "● Preparing…")
                    : CloudSkyLoc.Tr("● 实时预览中 · ", "● プレビュー中 · ", "● Live · ") + qLabels[ScenePreviewQuality];

            Color statusColor = !previewEnabled
                ? NNKCloudGuiStyle.ChipBg
                : (compilation.Pending || compilation.NightEffectsPending || compilation.NightLightingPending)
                    ? NNKCloudGuiStyle.AccentWarn
                    : NNKCloudGuiStyle.AccentEmerald;

            // 1. 顶部品牌栏 + 实时预览胶囊开关 + 搜索框 + [中|日|EN] 语言胶囊
            NNKCloudGuiStyle.DrawStudioTopBar(
                "CloudSky Studio",
                previewEnabled,
                statusText,
                statusColor,
                onTogglePreview: profile == null ? (Action)null : () =>
                {
                    if (previewEnabled) { CommitClocks(); StopPreview(); }
                    else StartPreview();
                },
                ref searchQuery,
                showSearch: profile != null);

            // 窄窗下把搜索框独立放在第二行，避免挤压标题
            if (profile != null && position.width < 500f)
            {
                GUILayout.Space(4f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8f);
                    Rect narrowSearch = GUILayoutUtility.GetRect(120f, 22f, GUILayout.ExpandWidth(true), GUILayout.Height(22f));
                    NNKCloudGuiStyle.DrawRoundedSearchBox(narrowSearch, ref searchQuery);
                    GUILayout.Space(8f);
                }
            }

            // 2. 配置文件槽与快捷视角工具条
            GUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                DrawProfileToolbar();
                GUILayout.Space(8f);
            }

            if (profile == null)
            {
                GUILayout.Space(8f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8f);
                    using (new EditorGUILayout.VerticalScope())
                    {
                        EditorGUILayout.HelpBox(CloudSkyLoc.Tr(
                            "请选择一个天空配置文件 (.asset)，或点击下方按钮一键创建并载入默认晴空云海配置。",
                            "空のプロファイル (.asset) を選択するか、下のボタンで標準プロファイルを読み込んでください。",
                            "Select an existing CloudSky Profile (.asset), or click below to load the default sky profile."),
                            MessageType.Info);
                        if (NNKCloudGuiStyle.DrawAccentButton(
                            CloudSkyLoc.Tr("一键载入默认晴空积云配置", "標準の晴天積雲プロファイルを読込", "Load Default Cumulus Sky Profile"),
                            NNKCloudGuiStyle.AccentPrimary, 30f))
                        {
                            profile = CloudSkyContinuousBanks.EnsureSky();
                            BindProfile();
                            StartPreview();
                        }
                    }
                    GUILayout.Space(8f);
                }
                return;
            }

            BindProfile();
            serializedProfile.Update();

            Vector4 previousRates = profile.AuroraMotionRates;
            float previousSpeed = profile.AuroraSpeed;
            bool wasIndependent = profile.AuroraArtControls;

            // 3. 6 套核心常用天气视觉预设卡片条 (晴 / 云 / 晚霞 / 蓝调 / 雨 / 雪)
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                DrawCorePresetStrip();
                GUILayout.Space(8f);
            }

            // 4. 圆角分段筛选导航 + [常用 | 专家] 模式胶囊
            GUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                int curTab = Mathf.Clamp(tab, 0, 5);
                int nextTab = NNKCloudGuiStyle.DrawSegmentedPills(curTab, CloudSkyLoc.FilterTabLabels(), 27f);
                if (nextTab != curTab)
                {
                    tab = nextTab;
                    scroll = Vector2.zero;
                }
                GUILayout.Space(6f);
                int curMode = ExpertMode ? 1 : 0;
                int nextMode = NNKCloudGuiStyle.DrawSegmentedPills(curMode, CloudSkyLoc.ModePillLabels(), 27f, 108f);
                if (nextMode != curMode)
                    ExpertMode = nextMode == 1;
                GUILayout.Space(8f);
            }

            // 5. 常驻双主控滑杆卡（时刻/太阳仰角 + 总云量 0~10）
            if (tab != 5 || publishSubTab == 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8f);
                    DrawMasterControlBar();
                    GUILayout.Space(8f);
                }
            }

            DrawViewWarning();

            // 6. 主滚动参数区（宽窗自动双列卡片网格，窄窗自动单列堆叠）
            GUILayout.Space(2f);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            weatherPanel.Draw(previewEnabled);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                using (new EditorGUILayout.VerticalScope())
                {
                    DrawMainContentArea();
                    GUILayout.Space(6f);
                }
                GUILayout.Space(8f);
            }
            EditorGUILayout.EndScrollView();

            if (serializedProfile.ApplyModifiedProperties())
            {
                if (wasIndependent && profile.AuroraArtControls
                    && (previousRates != profile.AuroraMotionRates || previousSpeed != profile.AuroraSpeed))
                    profile.RebaseAuroraMotion(animationTime, previousRates, previousSpeed);
                TrackSerializedClocks();
                needsRefresh = true;
            }

            if (!string.IsNullOrEmpty(error))
                EditorGUILayout.HelpBox(error, MessageType.Error);

            // 7. 底部常驻 VRChat 就绪状态与一键发布栏
            DrawBottomVrchatFooter();
        }

        private void DrawProfileToolbar()
        {
            Rect row = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint)
                NNKCloudGuiStyle.DrawRoundedBox(row, NNKCloudGuiStyle.CardBg, NNKCloudGuiStyle.CardBorder, 7f, 1f);
            GUILayout.Space(5f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                EditorGUI.BeginChangeCheck();
                float prevLabelW = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 54f;
                CloudSkyProfile selected = (CloudSkyProfile)EditorGUILayout.ObjectField(
                    CloudSkyLoc.Tr("配置", "設定", "Profile"), profile, typeof(CloudSkyProfile), false, GUILayout.MinWidth(130f));
                EditorGUIUtility.labelWidth = prevLabelW;
                if (EditorGUI.EndChangeCheck())
                {
                    CommitClocks();
                    profile = selected;
                    BindProfile();
                }

                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("新建", "新規", "New",
                    "从材质新建天空配置资产", "新規プロファイルを作成", "Create a new Sky Profile asset"), 20f, 44f))
                    CreateProfile();

                using (new EditorGUI.DisabledScope(profile == null))
                {
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("保存", "保存", "Save",
                        "保存当前配置资产", "現在の設定を保存", "Save current profile asset"), 20f, 44f))
                        SaveProfile();
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("另存", "複製", "Clone",
                        "另存为新的预设资产 (.asset)", "別名でプリセット保存", "Save a copy as a new preset asset"), 20f, 44f))
                        DuplicateProfile();

                    if (position.width >= 560f)
                    {
                        GUILayout.Space(4f);
                        if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("🗺 气象图(M)", "🗺 気象図(M)", "🗺 Sky Map(M)",
                            "按 M 键或点击打开全屏游戏级「天穹战术气象大地图」自由绘云", "Mキーで全画面戦術雲ペイントマップを開く", "Press M to open full-screen Sky Tactical Weather Map"), 20f, 82f))
                            CloudSkyTacticalMapWindow.OpenForProfile(profile);
                        if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("地面视角", "地上視点", "Ground View",
                            "将 Scene 视图相机移回地面观察点", "Sceneカメラを地上観察点へ移動", "Move Scene camera to ground observer"), 20f, 64f))
                            FocusObservationPoint();
                        using (new EditorGUI.DisabledScope(!profile.HasMaterialSnapshot))
                        {
                            if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("快照", "高画質確認", "Snapshot",
                                "按完整采样率渲染高清对比快照", "フル品質スナップショットを描画", "Render full-quality snapshot"), 20f, 50f))
                                ReviewFullQuality();
                        }
                    }
                }
                GUILayout.Space(8f);
            }
            if (CloudSkyShaderWarmup.Running)
            {
                GUILayout.Space(3f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8f);
                    DrawShaderWarmup();
                    GUILayout.Space(8f);
                }
            }
            GUILayout.Space(5f);
            EditorGUILayout.EndVertical();
        }

        private void DrawCorePresetStrip()
        {
            int count = CloudSkyLoc.CorePresets.Length; // 6
            float availW = Mathf.Max(320f, position.width - 16f);
            bool singleRow = availW >= 580f;
            int cols = singleRow ? 6 : 3;
            int rows = singleRow ? 1 : 2;
            const float gap = 6f;
            float cardW = (availW - gap * (cols - 1)) / cols;
            float cardH = singleRow ? 60f : 56f;

            for (int r = 0; r < rows; r++)
            {
                if (r > 0) GUILayout.Space(5f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int idx = r * cols + c;
                        if (idx >= count) break;
                        if (c > 0) GUILayout.Space(gap);
                        Rect cardRect = GUILayoutUtility.GetRect(cardW, cardH, GUILayout.Width(cardW), GUILayout.Height(cardH));
                        bool selected = profile.WeatherPresetIndex == idx;
                        if (NNKCloudGuiStyle.DrawPresetCard(
                            cardRect,
                            idx,
                            CloudSkyLoc.CorePresetTitle(idx),
                            CloudSkyLoc.CorePresetSubtitle(idx),
                            selected))
                        {
                            ApplyCorePreset(idx);
                        }
                    }
                }
            }
        }

        private void ApplyCorePreset(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, CloudSkyLoc.CorePresets.Length - 1);
            NnkWeatherPreset preset = CloudSkyLoc.CorePresets[clamped];
            ApplyNnkPreset(preset, clamped);
            if (preset == NnkWeatherPreset.ThunderstormDownpour && previewEnabled && !animationPlaying)
                animationPlaying = true;
        }

        private void DrawMasterControlBar()
        {
            SerializedProperty udsSettings = serializedProfile.FindProperty("UdsSettings");
            bool useUds = (profile.EnabledCloudShapes & CloudSkyProfile.UdsCloudMask) != 0 && udsSettings != null;

            Rect box = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint)
                NNKCloudGuiStyle.DrawRoundedBox(box, NNKCloudGuiStyle.CardBg, NNKCloudGuiStyle.CardBorder, 7f, 1f);
            GUILayout.Space(6f);

            bool wide = position.width >= 760f;
            if (wide)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(10f);
                    using (new EditorGUILayout.HorizontalScope(GUILayout.Width((position.width - 52f) * 0.5f)))
                        DrawMasterTimeSliderInline();
                    GUILayout.Space(12f);
                    using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandWidth(true)))
                        DrawMasterCoverageSliderInline(udsSettings, useUds);
                    GUILayout.Space(10f);
                }
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(10f);
                    DrawMasterTimeSliderInline();
                    GUILayout.Space(10f);
                }
                GUILayout.Space(3f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(10f);
                    DrawMasterCoverageSliderInline(udsSettings, useUds);
                    GUILayout.Space(10f);
                }
            }

            GUILayout.Space(6f);
            EditorGUILayout.EndVertical();
        }

        private void DrawMasterTimeSliderInline()
        {
            float prevLW = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 88f;

            if (profile.SunMode == CloudSkySunMode.Manual)
            {
                SerializedProperty elevProp = serializedProfile.FindProperty("ManualSunElevationDegrees");
                EditorGUI.BeginChangeCheck();
                float nextElev = EditorGUILayout.Slider(
                    CloudSkyLoc.Content("太阳仰角", "太陽高度角", "Sun Elev",
                        "当前处于手动太阳角度模式；拖动可实时升降落日、晚霞或蓝调高度，点击右侧 24h 可切换全天时钟。",
                        "手動太陽角度モード：太陽高度を直接調整します。右の 24h で時刻モードへ切替。",
                        "Manual sun elevation angle. Click 24h on the right to switch to 24-hour clock."),
                    elevProp.floatValue, -25f, 90f);
                if (EditorGUI.EndChangeCheck())
                {
                    elevProp.floatValue = nextElev;
                    profile.WeatherPresetIndex = -1;
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("24h", "24h", "24h",
                    "切换为 24 小时日月联动时钟条", "24時間太陽・月連動時計へ切替", "Switch to 24h Unified Sun & Moon Clock"), 19f, 34f))
                {
                    SetTimeMode(CloudSkySunMode.UnifiedClock);
                }
                if (NNKCloudGuiStyle.DrawResetButton(CloudSkyLoc.Tr("重置仰角为 36°", "36°に戻す", "Reset to 36°")))
                {
                    elevProp.floatValue = 36f;
                    profile.WeatherPresetIndex = -1;
                }
            }
            else
            {
                string timeLabel = CloudSkyLoc.Tr("时刻 ", "時刻 ", "Time ") + FormatTime(solarTime);
                EditorGUI.BeginChangeCheck();
                float nextSolar = EditorGUILayout.Slider(timeLabel, solarTime, 0f, 24f);
                if (EditorGUI.EndChangeCheck())
                {
                    serializedProfile.ApplyModifiedProperties();
                    TrackSerializedClocks();
                    Undo.RecordObject(profile, "Set CloudSky Time");
                    solarPlaying = false;
                    profile.SolarTimeHours = solarTime = trackedSolarTime = nextSolar;
                    profile.WeatherPresetIndex = -1;
                    EditorUtility.SetDirty(profile);
                    serializedProfile.Update();
                    needsRefresh = true;
                }
                bool playing = previewEnabled && solarPlaying;
                string playIcon = playing ? "⏸" : "▶";
                if (NNKCloudGuiStyle.DrawSecondaryButton(new GUIContent(playIcon,
                    CloudSkyLoc.Tr("播放/暂停昼夜时间流转", "時間の再生/一時停止", "Play / Pause time of day")), 19f, 26f))
                {
                    serializedProfile.ApplyModifiedProperties();
                    TrackSerializedClocks();
                    SetClockPlayback(true, !playing);
                    serializedProfile.Update();
                }
                if (NNKCloudGuiStyle.DrawResetButton(CloudSkyLoc.Tr("重置时刻为 14:30", "14:30に戻す", "Reset to 14:30")))
                {
                    serializedProfile.ApplyModifiedProperties();
                    Undo.RecordObject(profile, "Reset CloudSky Time");
                    solarPlaying = false;
                    profile.SolarTimeHours = solarTime = trackedSolarTime = 14.5f;
                    EditorUtility.SetDirty(profile);
                    serializedProfile.Update();
                    needsRefresh = true;
                }
            }

            EditorGUIUtility.labelWidth = prevLW;
        }

        private void DrawMasterCoverageSliderInline(SerializedProperty udsSettings, bool useUds)
        {
            float prevLW = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 76f;

            if (useUds)
            {
                SerializedProperty covProp = udsSettings.FindPropertyRelative("CloudCoverage");
                SerializedProperty denProp = udsSettings.FindPropertyRelative("CloudDensity");
                SerializedProperty useSlider = udsSettings.FindPropertyRelative("UseV11CoverageSlider");
                EditorGUI.BeginChangeCheck();
                float nextCov = EditorGUILayout.Slider(
                    CloudSkyLoc.Content("总云量", "雲量", "Cloudiness",
                        "0.0 晴空无云 → 1.8 疏淡积云 → 3.8 经典立体云海 → 5.8 浓云 → 8.8 满天阴云",
                        "0.0 快晴 → 1.8 薄雲 → 3.8 標準積雲 → 5.8 雲海 → 8.8 曇天",
                        "0.0 Clear -> 1.8 Light -> 3.8 Classic Cumulus -> 5.8 Dense -> 8.8 Overcast"),
                    covProp.floatValue, 0f, 10f);
                if (EditorGUI.EndChangeCheck())
                {
                    useSlider.boolValue = true;
                    SetLinkedCoverage(covProp, denProp, nextCov);
                    profile.WeatherPresetIndex = -1;
                }
                bool animOn = previewEnabled && animationPlaying;
                if (NNKCloudGuiStyle.DrawSecondaryButton(new GUIContent(animOn ? "⏸" : "▶",
                    CloudSkyLoc.Tr("播放/暂停云层与天象流动动画 (Ctrl+Alt+P)", "雲アニメーション再生/停止", "Play / Pause cloud motion (Ctrl+Alt+P)")), 19f, 26f))
                {
                    serializedProfile.ApplyModifiedProperties();
                    TrackSerializedClocks();
                    SetClockPlayback(false, !animOn);
                    serializedProfile.Update();
                }
                if (NNKCloudGuiStyle.DrawResetButton(CloudSkyLoc.Tr("重置云量为 3.8", "3.8に戻す", "Reset coverage to 3.8")))
                {
                    useSlider.boolValue = true;
                    SetLinkedCoverage(covProp, denProp, 3.8f);
                    profile.WeatherPresetIndex = -1;
                }
            }
            else
            {
                SerializedProperty legacyCov = serializedProfile.FindProperty("Coverage");
                EditorGUILayout.PropertyField(legacyCov, CloudSkyLoc.Content("主云覆盖率", "雲カバー率", "Coverage"));
                bool animOn = previewEnabled && animationPlaying;
                if (NNKCloudGuiStyle.DrawSecondaryButton(new GUIContent(animOn ? "⏸" : "▶"), 19f, 26f))
                {
                    serializedProfile.ApplyModifiedProperties();
                    TrackSerializedClocks();
                    SetClockPlayback(false, !animOn);
                    serializedProfile.Update();
                }
            }

            EditorGUIUtility.labelWidth = prevLW;
        }

        private static void SetLinkedCoverage(SerializedProperty covProp, SerializedProperty denProp, float cov)
        {
            covProp.floatValue = cov;
            float cov03 = cov / (10f / 3f);
            float zeroPush = cov03 < 0.2f ? (0.2f * (1f - cov03 / 0.2f)) : 0f;
            denProp.floatValue = Mathf.Clamp((cov03 - zeroPush) * 1.15f, -0.20f, 3.00f);
        }

        // =====================================================================
        // 自适应双列/单列卡片网格路由与实时搜索过滤
        // =====================================================================
        private bool HasSearch => !string.IsNullOrWhiteSpace(searchQuery);

        private bool MatchesSearch(string keywords)
        {
            if (!HasSearch)
                return true;
            string q = searchQuery.Trim();
            return keywords.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void DrawMainContentArea()
        {
            bool searching = HasSearch;
            int activeTab = searching ? 0 : Mathf.Clamp(tab, 0, 5);
            if (activeTab == 5 && !searching)
            {
                DrawPublishAndWorkshopTab();
                return;
            }

            bool twoColumns = !searching && position.width >= 720f;
            float colWidth = (position.width - 36f) * 0.5f;

            if (activeTab == 0)
            {
                if (twoColumns)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(colWidth)))
                        {
                            DrawPrimaryCloudsCard();
                            DrawHighAndSpecialtyCloudsCard();
                            DrawStormAndCycleCard();
                        }
                        GUILayout.Space(10f);
                        using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                        {
                            DrawAtmosphereExposureCard();
                            DrawCloudLightAndFogCard();
                            DrawCelestialSunMoonCard();
                            DrawStarsGalaxyAuroraCard();
                            DrawOpticsHalosFlareCard();
                        }
                    }
                }
                else
                {
                    if (MatchesSearch("云 主云 积云 厚度 云底 遮光 双层 雕刻 风 cloud cumulus base thickness wind erosion"))
                        DrawPrimaryCloudsCard();
                    if (MatchesSearch("高云 卷云 高积云 高层云 夜光云 砧状云 积雨云 乳状云 浓积云 航迹云 cirrus altocumulus anvil contrail"))
                        DrawHighAndSpecialtyCloudsCard();
                    if (MatchesSearch("大气 空气 气溶胶 臭氧 曝光 蓝调 晚霞 透视 atmosphere rayleigh aerosol ozone exposure blue hour"))
                        DrawAtmosphereExposureCard();
                    if (MatchesSearch("受光 高度雾 山谷雾 云海雾 浮尘 云隙光 云影 多重散射 fog lighting ambient scattering shadow"))
                        DrawCloudLightAndFogCard();
                    if (MatchesSearch("太阳 月亮 时间 时钟 经纬度 月相 月晕 月华 sun moon time clock phase lunar"))
                        DrawCelestialSunMoonCard();
                    if (MatchesSearch("星空 恒星 银河 流星 极光 气辉 star galaxy milky way meteor aurora airglow"))
                        DrawStarsGalaxyAuroraCard();
                    if (MatchesSearch("风暴 闪电 落雷 雨幡 雨量 雪量 雨雪联动 降雨 降雪 心雨 凛冬 降雪量 storm lightning virga weather rain snow XinYu LinDong"))
                        DrawStormAndCycleCard();
                    if (MatchesSearch("彩虹 副虹 霓 日晕 日弧 幻日 镜头光晕 rainbow halo sun dog lens flare"))
                        DrawOpticsHalosFlareCard();
                    if (searching && MatchesSearch("发布 烘焙 VRChat 贴图 曲线 手绘 bake cubemap publish noise paint"))
                        DrawPublishAndWorkshopTab();
                }
                return;
            }

            if (activeTab == 1) // 三维云层
            {
                if (twoColumns)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(colWidth)))
                            DrawPrimaryCloudsCard();
                        GUILayout.Space(10f);
                        using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                            DrawHighAndSpecialtyCloudsCard();
                    }
                }
                else
                {
                    DrawPrimaryCloudsCard();
                    DrawHighAndSpecialtyCloudsCard();
                }
            }
            else if (activeTab == 2) // 大气与雾
            {
                if (twoColumns)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(colWidth)))
                            DrawAtmosphereExposureCard();
                        GUILayout.Space(10f);
                        using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                            DrawCloudLightAndFogCard();
                    }
                }
                else
                {
                    DrawAtmosphereExposureCard();
                    DrawCloudLightAndFogCard();
                }
            }
            else if (activeTab == 3) // 日月星夜
            {
                if (twoColumns)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(colWidth)))
                            DrawCelestialSunMoonCard();
                        GUILayout.Space(10f);
                        using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                            DrawStarsGalaxyAuroraCard();
                    }
                }
                else
                {
                    DrawCelestialSunMoonCard();
                    DrawStarsGalaxyAuroraCard();
                }
            }
            else if (activeTab == 4) // 天象雷电
            {
                if (twoColumns)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(colWidth)))
                            DrawStormAndCycleCard();
                        GUILayout.Space(10f);
                        using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                            DrawOpticsHalosFlareCard();
                    }
                }
                else
                {
                    DrawStormAndCycleCard();
                    DrawOpticsHalosFlareCard();
                }
            }
        }

        // =====================================================================
        // 卡片 1A：主云层造型与空间几何
        // =====================================================================
        private void DrawPrimaryCloudsCard()
        {
            SerializedProperty settings = serializedProfile.FindProperty("UdsSettings");
            SerializedProperty bodyEnabled = serializedProfile.FindProperty("CloudBodyEnabled");
            SerializedProperty referenceEnabled = serializedProfile.FindProperty("ReferenceCloudsEnabled");
            SerializedProperty referenceAsset = serializedProfile.FindProperty("ReferenceCloudAssets");
            SerializedProperty anvilEnabled = serializedProfile.FindProperty(nameof(CloudSkyProfile.AnvilEnabled));

            bool useUds = (profile.EnabledCloudShapes & CloudSkyProfile.UdsCloudMask) != 0;
            bool open = HasSearch || foldPrimaryClouds;
            string hint = $"{profile.CloudBase:0}m · {profile.CloudThickness:0}m";

            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("主云层造型与空间几何", "メイン3D雲層と空間形状", "Primary 3D Cloud Layer"),
                NNKCloudGuiStyle.AccentSky, ref open, hint))
            {
                if (!HasSearch) foldPrimaryClouds = open;
                return;
            }
            if (!HasSearch) foldPrimaryClouds = open;

            // 主云层总开关
            bool nextUseMain = EditorGUILayout.Toggle(
                CloudSkyLoc.Content("启用立体体积主云", "立体メイン雲を有効化", "Enable 3D Primary Clouds"), useUds);
            if (nextUseMain != useUds)
            {
                int nextMask = nextUseMain ? CloudSkyProfile.UdsCloudMask : 0;
                serializedProfile.FindProperty("CloudShapeMask").intValue = nextMask;
                if (nextUseMain)
                {
                    serializedProfile.FindProperty("CloudShape").intValue = (int)CloudSkyCloudShape.UdsNative;
                    bodyEnabled.boolValue = false;
                    referenceEnabled.boolValue = false;
                    SerializedProperty udsAsset = serializedProfile.FindProperty("UdsCloudAssets");
                    if (udsAsset.objectReferenceValue == null)
                        udsAsset.objectReferenceValue = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
                }
                useUds = nextUseMain;
            }

            if (useUds && settings != null)
            {
                PropertyWithReset("CloudBase", CloudSkyLoc.Tr("云底高度 (m)", "雲底高度 (m)", "Cloud Base (m)"), 650f);
                PropertyWithReset("CloudThickness", CloudSkyLoc.Tr("云层厚度 (m)", "雲層の厚さ (m)", "Cloud Thickness (m)"), 1100f);

                using (new EditorGUILayout.HorizontalScope())
                {
                    SerializedProperty thickProp = serializedProfile.FindProperty("CloudThickness");
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("750m 平阔", "750m 薄層", "750m Flat"), Mathf.Abs(thickProp.floatValue - 750f) < 12f))
                        thickProp.floatValue = 750f;
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("1100m 标准", "1100m 標準", "1100m Balanced"), Mathf.Abs(thickProp.floatValue - 1100f) < 12f))
                        thickProp.floatValue = 1100f;
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("2200m 高耸", "2200m 雄大", "2200m Towering"), Mathf.Abs(thickProp.floatValue - 2200f) < 20f))
                        thickProp.floatValue = 2200f;
                }

                RelativePropertyWithReset(settings, "ExtinctionScale",
                    CloudSkyLoc.Tr("云体浓密遮光度", "雲の光学濃度", "Cloud Optical Density"), 9.2f);
                RelativePropertyWithReset(settings, "EdgeCrispness",
                    CloudSkyLoc.Tr("云边清晰锐度", "輪郭のシャープさ", "Edge Crispness"), 0.68f);
                RelativePropertyWithReset(settings, "WispyEdgeAmount",
                    CloudSkyLoc.Tr("边缘丝絮羽化", "雲縁の繊維感", "Wispy Rim"), 0.30f);
                RelativePropertyWithReset(settings, "SoftRimWidth",
                    CloudSkyLoc.Tr("外缘柔透过渡", "外縁の透過幅", "Soft Rim Width"), 0.18f);
                RelativePropertyWithReset(settings, "SkyBlueShadowTint",
                    CloudSkyLoc.Tr("云腹天青通透度", "雲底の青み透過", "Sky-Blue Belly"), 0.28f);

                SerializedProperty formScale = settings.FindPropertyRelative("FormationScale");
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    float sVal = EditorGUILayout.Slider(
                        CloudSkyLoc.Content("云团分布尺度 (m)", "雲群の周期 (m)", "Formation Scale (m)"),
                        formScale.floatValue, 4000f, 50000f);
                    if (EditorGUI.EndChangeCheck())
                        formScale.floatValue = sVal;
                    if (NNKCloudGuiStyle.DrawResetButton())
                        formScale.floatValue = 12000f;
                }

                // 双层异构云
                SerializedProperty twoLayers = settings.FindPropertyRelative("TwoLayers");
                EditorGUILayout.PropertyField(twoLayers,
                    CloudSkyLoc.Content("双层高低错落云系", "二層クラウド構造", "Dual-Layer Cloud Deck"));
                if (twoLayers.boolValue)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("LayerGapRatio"),
                            CloudSkyLoc.Content("上下层间距比", "層間隔比率", "Layer Gap Ratio"));
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("Layer2CoverageScale"),
                            CloudSkyLoc.Content("上层云量比例", "上層雲量スケール", "Upper Coverage Scale"));
                        if (ExpertMode)
                        {
                            EditorGUILayout.PropertyField(settings.FindPropertyRelative("Layer2XYScale"),
                                CloudSkyLoc.Content("上层水平缩放", "上層XYスケール", "Upper XY Scale"));
                            EditorGUILayout.PropertyField(settings.FindPropertyRelative("Layer2MipOffset"),
                                CloudSkyLoc.Content("上层柔化等级", "上層ソフト度", "Upper Softness Mip"));
                            EditorGUILayout.PropertyField(settings.FindPropertyRelative("Layer2ExtinctionScale"),
                                CloudSkyLoc.Content("上层遮光倍率", "上層濃度倍率", "Upper Density Scale"));
                        }
                    }
                }

                DrawSharedHorizontalWind();

                // --- 专家模式：解锁全部造型引擎、柔透风格、3D 内凹雕刻与贴图资产 ---
                if (ExpertMode)
                {
                    NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("造型引擎模式", "雲造形エンジン", "Cloud Shaping Engine"));
                    SerializedProperty mainModeProp = settings.FindPropertyRelative("MainCloudMode");
                    int curMode = Mathf.Clamp(mainModeProp.enumValueIndex, 0, 2);
                    int nextMode = NNKCloudGuiStyle.DrawSegmentedPills(curMode, CloudSkyLoc.MainCloudModeLabels(), 24f);
                    if (nextMode != curMode)
                        mainModeProp.enumValueIndex = nextMode;

                    if (nextMode != 0)
                    {
                        if (nextMode == 2)
                        {
                            EditorGUILayout.PropertyField(settings.FindPropertyRelative("ScHybridAmount"),
                                CloudSkyLoc.Content("复合云系混合权重", "複合ブレンド率", "Composite Blend"));
                        }
                        SerializedProperty scLayersProp = settings.FindPropertyRelative("ScLayerWeights");
                        Vector3 lw = scLayersProp.vector3Value;
                        EditorGUI.BeginChangeCheck();
                        lw.x = EditorGUILayout.Slider(CloudSkyLoc.Content("低层云比重", "層雲ウェイト", "Stratus Weight"), lw.x, 0f, 2f);
                        lw.y = EditorGUILayout.Slider(CloudSkyLoc.Content("层积云比重", "層積雲ウェイト", "Stratocumulus Weight"), lw.y, 0f, 2f);
                        lw.z = EditorGUILayout.Slider(CloudSkyLoc.Content("立体积云比重", "積雲ウェイト", "Cumulus Weight"), lw.z, 0f, 2f);
                        if (EditorGUI.EndChangeCheck())
                            scLayersProp.vector3Value = lw;
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("ScShapeScale"),
                            CloudSkyLoc.Content("气团造型尺度 (m)", "気団造形スケール (m)", "Air-Mass Scale (m)"));
                    }

                    NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("柔透巨云与团块聚合", "柔透・巨大雲クラスタ", "Airy Plumpness & Clustering"));
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("自然写实", "リアル標準", "Realistic")))
                        {
                            settings.FindPropertyRelative("SoftRimWidth").floatValue = 0.18f;
                            settings.FindPropertyRelative("BackdropTranslucency").floatValue = 0.55f;
                            settings.FindPropertyRelative("SkyBlueShadowTint").floatValue = 0.28f;
                            settings.FindPropertyRelative("BillowPlumpness").floatValue = 0.0f;
                            settings.FindPropertyRelative("EdgeCrispness").floatValue = 0.68f;
                            settings.FindPropertyRelative("NearDetailStrength").floatValue = 0.68f;
                        }
                        if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("湖畔奶油柔透", "湖畔ソフト雲", "Lakeside Soft")))
                        {
                            settings.FindPropertyRelative("SoftRimWidth").floatValue = 0.84f;
                            settings.FindPropertyRelative("BackdropTranslucency").floatValue = 0.98f;
                            settings.FindPropertyRelative("SkyBlueShadowTint").floatValue = 0.90f;
                            settings.FindPropertyRelative("BillowPlumpness").floatValue = 0.78f;
                            settings.FindPropertyRelative("EdgeCrispness").floatValue = 0.14f;
                            settings.FindPropertyRelative("NearDetailStrength").floatValue = 0.16f;
                        }
                        if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("盛夏高耸云海", "盛夏の入道雲", "Grand Summer")))
                        {
                            settings.FindPropertyRelative("SoftRimWidth").floatValue = 0.68f;
                            settings.FindPropertyRelative("BackdropTranslucency").floatValue = 0.86f;
                            settings.FindPropertyRelative("SkyBlueShadowTint").floatValue = 0.82f;
                            settings.FindPropertyRelative("BillowPlumpness").floatValue = 0.58f;
                            settings.FindPropertyRelative("EdgeCrispness").floatValue = 0.28f;
                            settings.FindPropertyRelative("NearDetailStrength").floatValue = 0.32f;
                        }
                    }
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("BackdropTranslucency"),
                        CloudSkyLoc.Content("背景天光前向透射", "背景光の透過率", "Backdrop Translucency"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("BillowPlumpness"),
                        CloudSkyLoc.Content("云团饱满圆润度", "雲塊の丸み", "Billow Plumpness"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("ClusterGrouping"),
                        CloudSkyLoc.Content("巨云山脉聚合度", "巨大雲の凝集度", "Cluster Grouping"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("ClusterScaleMeters"),
                        CloudSkyLoc.Content("巨云群落尺度 (m)", "凝集スケール (m)", "Cluster Scale (m)"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("CoreSolidness"),
                        CloudSkyLoc.Content("厚云核心实心保护", "雲核の保護", "Core Solidness"));

                    NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("3D 雕刻、高频细节与阵型动态", "3D彫刻・高周波ディテール", "3D Sculpting & Micro-Detail"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("BottomSmoothHeight"),
                        CloudSkyLoc.Content("云底柔和过渡比", "雲底の滑らかさ", "Bottom Smoothness"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("NearDetailStrength"),
                        CloudSkyLoc.Content("近景微团块增强", "近景ディテール強度", "Near Detail Strength"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("TopCohesion"),
                        CloudSkyLoc.Content("云顶收拢抱团度", "雲頂のまとまり", "Top Cohesion"));
                    BoundedVector(settings.FindPropertyRelative("NoiseScaleMeters"),
                        CloudSkyLoc.Tr("3D 雕刻周期 X/Y/Z (m)", "3D彫刻スケール X/Y/Z (m)", "3D Noise Scale X/Y/Z (m)"),
                        100f, 50000f, "", false);
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("Erosion"),
                        CloudSkyLoc.Content("主云瓣内凹雕刻", "主浸食強度", "Primary Erosion"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("ErosionPower"),
                        CloudSkyLoc.Content("内凹圆润幂次", "浸食カーブ指数", "Erosion Power"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("MinimumErosion"),
                        CloudSkyLoc.Content("最小侵蚀保底", "最小浸食量", "Minimum Erosion"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("HighFrequency"),
                        CloudSkyLoc.Content("高频花菜细节", "高周波ディテール", "High-Frequency Detail"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("HighFrequencyDistortion"),
                        CloudSkyLoc.Content("高频域扭曲", "高周波ワープ", "HF Domain Warp"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("HighFrequencyOctaves"),
                        CloudSkyLoc.Content("高频叠加层数", "高周波オクターブ", "HF Octaves"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("HighFrequencyDistance"),
                        CloudSkyLoc.Content("高频淡出距离 (m)", "高周波減衰距離 (m)", "HF Fade Distance (m)"));

                    NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("宏观起伏与体积噪声资产", "マクロ起伏と3Dテクスチャ", "Macro Relief & Noise Assets"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("UseV11CoverageSlider"),
                        CloudSkyLoc.Content("启用 0~10 智能联动滑杆", "0〜10連動スライダー", "Use 0-10 Linked Coverage"));
                    if (!settings.FindPropertyRelative("UseV11CoverageSlider").boolValue)
                    {
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("CloudDensity"),
                            CloudSkyLoc.Content("原始内部密度", "内部密度 (Raw)", "Raw Internal Density"));
                    }
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("AutoSimplifyWhenOvercast"),
                        CloudSkyLoc.Content("满阴自动无缝融合", "曇天シームレス補間", "Auto-Smooth Overcast"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("MacroVariation"),
                        CloudSkyLoc.Content("晴空走廊疏密对比", "晴天回廊コントラスト", "Macro Corridor Variation"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("MacroScale"),
                        CloudSkyLoc.Content("宏观周期倍率", "マクロ周期倍率", "Macro Scale"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("ToweringIntensity"),
                        CloudSkyLoc.Content("云顶独立耸立度", "雲頂の盛り上がり", "Towering Intensity"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("FloorCloudy"),
                        CloudSkyLoc.Content("浓云云底起伏", "雲底の起伏", "Cloud Base Relief"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("FloorVariationShade"),
                        CloudSkyLoc.Content("云底高低暗部层次", "雲底の陰影コントラスト", "Base Relief Shading"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("OvercastTurbulence"),
                        CloudSkyLoc.Content("阴云底部乱流", "曇天雲底の乱流", "Overcast Turbulence"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("BottomCurlIntensity"),
                        CloudSkyLoc.Content("云底风切微卷曲", "雲底カール強度", "Bottom Curl"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("OffsetMeters"),
                        CloudSkyLoc.Content("云场偏移 X/Y/Z (m)", "雲フィールド位置オフセット", "Cloud Offset X/Y/Z (m)"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("FormationPhase"),
                        CloudSkyLoc.Content("形态初始相位", "初期フェーズ", "Formation Phase"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("FormationSpeed"),
                        CloudSkyLoc.Content("三维形态演变速度", "形状変化速度", "Morph Speed"));
                    Property("Seed", CloudSkyLoc.Tr("云场随机种子", "ランダムシード", "Random Seed"));
                    Property("UdsCloudAssets", CloudSkyLoc.Tr("体积云噪声源资产", "3Dノイズアセット", "3D Cloud Noise Assets"));
                }
            }
            else if (!useUds && ExpertMode)
            {
                DrawLegacyCloudFallback(bodyEnabled, referenceEnabled, referenceAsset, anvilEnabled);
            }

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        private void DrawLegacyCloudFallback(SerializedProperty bodyEnabled, SerializedProperty referenceEnabled,
            SerializedProperty referenceAsset, SerializedProperty anvilEnabled)
        {
            if (NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("兼容体积源（独立 VDB 云体 / 旧程序云）", "互換ボリュームソース", "Legacy / VDB Cloud Sources"),
                NNKCloudGuiStyle.AccentNight, ref foldLegacyVolumeSources))
            {
                bool cloudBody = DrawCloudBody();
                if (!cloudBody)
                {
                    Property("ReferenceCloudsEnabled", CloudSkyLoc.Tr("使用四层天气图体积云", "4層マップ雲を使用", "Use 4-Layer Map Clouds"));
                    if (referenceEnabled.boolValue)
                    {
                        Property("ReferenceCloudAssets", CloudSkyLoc.Tr("分层云源资产", "レイヤー雲アセット", "Layered Cloud Assets"));
                        if (referenceAsset.objectReferenceValue is CloudSkyReferenceClouds a && a.IsComplete)
                            DrawReferenceClouds();
                    }
                    Property(nameof(CloudSkyProfile.AnvilEnabled), CloudSkyLoc.Tr("旧版独立程序化砧云", "旧・独立かなとこ雲", "Legacy Standalone Anvil"));
                    if (anvilEnabled.boolValue)
                    {
                        Property(nameof(CloudSkyProfile.AnvilPosition), CloudSkyLoc.Tr("位置 X/Z (m)", "位置 X/Z (m)", "Position X/Z (m)"));
                        Property(nameof(CloudSkyProfile.AnvilBase), CloudSkyLoc.Tr("云底高度 (m)", "雲底高度 (m)", "Base Altitude (m)"));
                        Property(nameof(CloudSkyProfile.AnvilScale), CloudSkyLoc.Tr("整体尺度", "スケール", "Scale"));
                        Property(nameof(CloudSkyProfile.AnvilDensity), CloudSkyLoc.Tr("密度", "密度", "Density"));
                    }
                }
                NNKCloudGuiStyle.EndFoldoutCard();
            }
        }

        // =====================================================================
        // 卡片 1B：高空薄云、特色云种与砧状积雨云
        // =====================================================================
        private void DrawHighAndSpecialtyCloudsCard()
        {
            SerializedProperty settings = serializedProfile.FindProperty("UdsSettings");
            int activeHigh = profile.EnabledHighCloudShapes;
            bool cbOn = settings != null && settings.FindPropertyRelative("CbCoverage").floatValue > 0.002f;
            string hint = activeHigh != 0
                ? CloudSkyLoc.Tr("高云已开启", "高層雲 ON", "High Clouds ON")
                : (cbOn ? CloudSkyLoc.Tr("积雨云 ON", "積乱雲 ON", "Anvil ON") : CloudSkyLoc.Tr("卷云 · 积雨云", "巻雲・積乱雲", "Cirrus & Anvil"));

            bool open = HasSearch || foldHighAndSpecialtyClouds;
            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("高空薄云与特色气象云种", "高層雲と特殊気象雲", "High Clouds & Specialty Clouds"),
                NNKCloudGuiStyle.AccentTeal, ref open, hint))
            {
                if (!HasSearch) foldHighAndSpecialtyClouds = open;
                return;
            }
            if (!HasSearch) foldHighAndSpecialtyClouds = open;

            // 高空薄云多选开关
            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("高空云层类型（可多选叠加）", "高層雲タイプ（複数選択可）", "High Cloud Types"));
            int highMask = DrawCloudToggles(CloudSkyLoc.HighCloudLabels(), activeHigh);
            if (highMask != activeHigh)
            {
                serializedProfile.FindProperty("HighCloudShapeMask").intValue = highMask;
                serializedProfile.FindProperty("HighClouds").boolValue = highMask != 0;
                if (highMask != 0)
                {
                    serializedProfile.FindProperty("HighCloudShape").intValue = 4 + FirstCloudIndex(highMask);
                    if (activeHigh == 0 && !profile.HighClouds)
                    {
                        InitializeCloudAmount("HighCloudCoverage", 0.48f);
                        InitializeCloudAmount("HighCloudOpacity", 0.25f);
                    }
                }
            }

            if (highMask != 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("丝缕卷云", "絹雲プリセット", "Wispy Cirrus")))
                        ApplyHighCloudRecommended(CloudSkyHighCloudShape.Cirrus, highMask);
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("棉絮高积云", "高積雲プリセット", "Altocumulus")))
                        ApplyHighCloudRecommended(CloudSkyHighCloudShape.Altocumulus, highMask);
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("波状高层云", "高層雲プリセット", "Altostratus")))
                        ApplyHighCloudRecommended(CloudSkyHighCloudShape.Altostratus, highMask);
                }

                PropertyWithReset("HighCloudCoverage", CloudSkyLoc.Tr("高云覆盖率", "高層雲カバー率", "High Cloud Coverage"), 0.45f);
                PropertyWithReset("HighCloudOpacity", CloudSkyLoc.Tr("高云不透明度", "高層雲の濃さ", "High Cloud Opacity"), 0.22f);
                PropertyWithReset("HighCloudLightResponse",
                    CloudSkyLoc.Tr("高云受光亮度倍率", "高層雲の受光感度", "High Cloud Light Response"), 0.80f);
                Property("HighCloudAltitude", CloudSkyLoc.Tr("高云海拔 (m)", "高層雲の高度 (m)", "High Cloud Altitude (m)"));
                Property("HighCloudScale", CloudSkyLoc.Tr("高云纹理周期 (m)", "高層雲スケール (m)", "High Cloud Scale (m)"));
                Property("HighCloudTint", CloudSkyLoc.Tr("高云染色", "高層雲カラー", "High Cloud Tint"));

                if (ExpertMode)
                {
                    Property("HighCloudThickness", CloudSkyLoc.Tr("高云层厚 (m)", "高層雲の厚さ (m)", "High Cloud Thickness (m)"));
                    Property("HighCloudRotation", CloudSkyLoc.Tr("条带朝向 (°)", "方向 (°)", "Rotation (°)"));
                    Property("HighCloudDetail", CloudSkyLoc.Tr("细碎结构强度", "ディテール", "Fine Detail"));
                    Property("HighCloudSoftness", CloudSkyLoc.Tr("边缘柔化度", "エッジの柔らかさ", "Edge Softness"));
                    if ((highMask & 1) != 0)
                    {
                        Property("HighCloudFibers", CloudSkyLoc.Tr("卷云纤维对比", "繊維コントラスト", "Cirrus Fibers"));
                        Property("HighCloudFiberElongation", CloudSkyLoc.Tr("纤维拉伸度", "繊維の伸び", "Fiber Elongation"));
                        Property("HighCloudCurl", CloudSkyLoc.Tr("纤维卷曲度", "繊維のカール", "Fiber Curl"));
                        Property("HighCloudTexture", CloudSkyLoc.Tr("自定义纤维贴图", "カスタム繊維テクスチャ", "Custom Fiber Map"));
                    }
                    if ((highMask & 2) != 0)
                    {
                        NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("高积云五维棉絮塑形", "高積雲ディテール造形", "Altocumulus Sculpting"));
                        Property("AltocumulusDensity", CloudSkyLoc.Tr("棉絮体积密度", "高積雲の密度", "Altocumulus Density"));
                        Property("AltocumulusCohesion", CloudSkyLoc.Tr("云洲连绵抱团度", "雲塊のまとまり", "Patch Cohesion"));
                        Property("AltocumulusBillowContrast", CloudSkyLoc.Tr("团块起伏对比", "起伏コントラスト", "Billow Contrast"));
                        Property("AltocumulusElongation", CloudSkyLoc.Tr("顺风波纹舒展比", "風方向の伸び", "Wave Elongation"));
                        Property("AltocumulusSelfShadow", CloudSkyLoc.Tr("底部银蓝自阴影", "自己シャドウ立体感", "Self-Shadow Depth"));
                    }
                    Property("HighCloudLayerScatter", CloudSkyLoc.Tr("层间平面错位", "レイヤーずれ", "Layer Scatter"));
                    Property("HighCloudLayers", CloudSkyLoc.Tr("纵向采样步数", "縦サンプル数", "Vertical Samples"));
                    Property("HighCloudWindShear", CloudSkyLoc.Tr("高空风切变", "高空ウィンドシア", "Wind Shear"));
                    Property("HighCloudIndependentWind", CloudSkyLoc.Tr("独立高空风权重", "独立風ブレンド", "Independent Wind Blend"));
                    if (serializedProfile.FindProperty("HighCloudIndependentWind").floatValue > 0f)
                    {
                        Property("HighCloudWindDirection", CloudSkyLoc.Tr("高空风向 (°)", "高空風向 (°)", "High Wind Dir (°)"));
                        Property("HighCloudWindSpeed", CloudSkyLoc.Tr("高空风速 (m/s)", "高空風速 (m/s)", "High Wind Speed (m/s)"));
                    }
                    Property("HighCloudHorizonFade", CloudSkyLoc.Tr("地平线额外淡出", "地平線フェード", "Horizon Fade"));
                }
            }

            // 高空航迹云
            Property(nameof(CloudSkyProfile.ContrailIntensity),
                CloudSkyLoc.Tr("高空客机航迹云", "飛行機雲の強度", "Jet Contrails"));
            if (serializedProfile.FindProperty(nameof(CloudSkyProfile.ContrailIntensity)).floatValue > 0.005f)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property(nameof(CloudSkyProfile.ContrailCount), CloudSkyLoc.Tr("航道数量", "飛行機雲の本数", "Contrail Count"));
                    Property(nameof(CloudSkyProfile.ContrailSpread), CloudSkyLoc.Tr("尾流羽化扩散", "拡散度", "Plume Spread"));
                    Property(nameof(CloudSkyProfile.ContrailHeading), CloudSkyLoc.Tr("航向角 (°)", "方位角 (°)", "Heading (°)"));
                }
            }

            // 特色云种与电影级砧状积雨云 (在常用模式提供核心滑杆，专家模式展开全参数)
            if (settings != null)
            {
                NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("砧状积雨云与特色云种", "かなとこ積乱雲・特殊雲", "Supercell Anvil & Specialty"));
                SerializedProperty cbCov = settings.FindPropertyRelative("CbCoverage");
                EditorGUILayout.PropertyField(cbCov,
                    CloudSkyLoc.Content("远景砧状积雨云", "かなとこ積乱雲の量", "Supercell Anvil Amount",
                        "0 为关闭（零额外开销）；开启后在远景生成高耸平流层铁砧积雨云。",
                        "0で無効（負荷ゼロ）。遠景に巨大な積乱雲を生成します。",
                        "0 disables supercell anvil (zero GPU cost)."));
                if (cbCov.floatValue > 0.002f)
                {
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                        "摆至当前视野正前方 24 km", "現在の視界前方24kmに配置", "Place 24 km Ahead of View")))
                        PlaceNnkSupercellInFront();
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbAnvil"),
                        CloudSkyLoc.Content("砧顶伞盖外展度", "かなとこ頂部の広がり", "Anvil Spread"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbHeight"),
                        CloudSkyLoc.Content("积雨云总高 (m)", "積乱雲の高さ (m)", "Anvil Height (m)"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbMammatus"),
                        CloudSkyLoc.Content("砧底悬垂乳状云袋", "乳房雲 (Mammatus)", "Mammatus Pouches"));
                    if (ExpertMode)
                    {
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbScale"),
                            CloudSkyLoc.Content("风暴水平尺度 (m)", "水平スケール (m)", "Horizontal Scale (m)"));
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbWindSkew"),
                            CloudSkyLoc.Content("高空风切斜拉 (m)", "風シア傾斜 (m)", "Wind Skew (m)"));
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbBottomOcclusion"),
                            CloudSkyLoc.Content("风暴云底压暗", "雲底の暗さ", "Base Occlusion"));
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbDensity"),
                            CloudSkyLoc.Content("风暴密度倍率", "積乱雲の密度", "Storm Density"));
                        EditorGUILayout.PropertyField(settings.FindPropertyRelative("CbOffsetXZ"),
                            CloudSkyLoc.Content("风暴中心 XZ (m)", "中心座標 XZ (m)", "Storm Center XZ (m)"));
                    }
                }

                if (ExpertMode)
                {
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("CongestusTurrets"),
                        CloudSkyLoc.Content("夏日浓积云城堡耸立度", "雄大積雲の塔状化", "Congestus Turrets"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("NimboPannus"),
                        CloudSkyLoc.Content("压城雨层云与低碎雨云", "乱層雲・ちぎれ雲", "Nimbostratus & Scud"));

                    SerializedProperty refBg = serializedProfile.FindProperty("ReferenceBackgroundClouds");
                    Property("ReferenceBackgroundClouds", CloudSkyLoc.Tr("球面背景薄云层", "天球背景薄雲レイヤー", "Spherical Backdrop Thin Clouds"));
                    if (refBg.boolValue)
                        DrawHighClouds(false, false, 0);
                }
            }

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        // =====================================================================
        // 卡片 2A：物理光谱大气与曝光
        // =====================================================================
        private void DrawAtmosphereExposureCard()
        {
            bool open = HasSearch || foldAtmosphereExposure;
            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("物理光谱大气与曝光", "物理スペクトル大気と露出", "Spectral Atmosphere & Exposure"),
                NNKCloudGuiStyle.AccentGold, ref open, "4-Band CIE"))
            {
                if (!HasSearch) foldAtmosphereExposure = open;
                return;
            }
            if (!HasSearch) foldAtmosphereExposure = open;

            using (new EditorGUI.DisabledScope(serializedProfile.FindProperty("AtmosphereModel").intValue == 0))
            {
                PropertyWithReset("AirDensity", CloudSkyLoc.Tr("空气分子密度 (蓝天)", "空気分子密度 (青空)", "Rayleigh Air Density"), 1.0f);
                PropertyWithReset("AerosolDensity", CloudSkyLoc.Tr("气溶胶雾白浓度", "エアロゾル霞濃度", "Mie Aerosol Haze"), 1.0f);
                PropertyWithReset("OzoneDensity", CloudSkyLoc.Tr("高空臭氧吸收 (蓝调)", "オゾン吸収 (薄明の青)", "Ozone Absorption"), 1.0f);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("清透高原", "澄んだ高原", "Crisp Alpine")))
                        ApplyAerosolPreset(0.45f, 0.55f, 0.985f);
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("标准晴空", "標準の晴天", "Standard Clear")))
                        ApplyAerosolPreset(1.0f, 0.80f, 0.972f);
                    if (NNKCloudGuiStyle.DrawPresetChip(CloudSkyLoc.Tr("海边夏霭", "海辺の夏霞", "Coastal Haze")))
                        ApplyAerosolPreset(1.65f, 1.55f, 0.988f);
                }

                PropertyWithReset("SolarPhysicalOptics",
                    CloudSkyLoc.Tr("太阳临边昏暗与落日折射扁日", "太陽周辺減光・大気差扁平", "Solar Limb Darkening & Refraction"), 1.0f);
            }

            PropertyWithReset("SceneAerialPerspective",
                CloudSkyLoc.Tr("远景 3D 山体晴空瑞利透视", "遠景3Dオブジェクト空気遠近", "3D Scene Aerial Perspective"), 0.0f);

            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("相机曝光与晨昏通透度", "露出と薄明補正", "Exposure & Twilight Clarity"));
            DrawExposure();

            if (ExpertMode)
            {
                NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("高级大气参数", "詳細大気パラメータ", "Advanced Atmosphere"));
                EnumChoice("AtmosphereModel", CloudSkyLoc.Tr("大气求解模型", "大気モデル", "Atmosphere Solver"),
                    new[]
                    {
                        CloudSkyLoc.Tr("旧版简化 RGB", "旧・簡易RGB", "Legacy RGB"),
                        CloudSkyLoc.Tr("预积分 4 波段连续光谱多重散射", "4バンド連続スペクトル多重散乱", "4-Band Spectral Multi-Scattering")
                    }, "");
                Property("AerosolScaleHeightKm", CloudSkyLoc.Tr("气溶胶层高 (km)", "エアロゾル層高 (km)", "Aerosol Scale Height (km)"));
                Property("AerosolSingleScatteringAlbedo", CloudSkyLoc.Tr("气溶胶反照率 (SSA)", "単一散乱アルベド (SSA)", "Aerosol Albedo (SSA)"));
                Property("ToneMap", CloudSkyLoc.Tr("色调映射", "トーンマップ", "Tone Mapping"));
                Property("AtmosphereAltitude", CloudSkyLoc.Tr("观测基准海拔 (m)", "基準標高 (m)", "Base Altitude (m)"));
                Property("GroundColor", CloudSkyLoc.Tr("地面反照率颜色", "地表アルベド色", "Ground Albedo"));
            }

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        private void ApplyAerosolPreset(float density, float scaleHeightKm, float ssa)
        {
            serializedProfile.ApplyModifiedProperties();
            Undo.RecordObject(profile, "Apply Aerosol Preset");
            profile.AerosolDensity = density;
            profile.AerosolScaleHeightKm = scaleHeightKm;
            profile.AerosolSingleScatteringAlbedo = ssa;
            EditorUtility.SetDirty(profile);
            serializedProfile.Update();
            needsRefresh = true;
        }

        // =====================================================================
        // 卡片 2B：云层受光、高度雾与实时预览画质
        // =====================================================================
        private void DrawCloudLightAndFogCard()
        {
            SerializedProperty settings = serializedProfile.FindProperty("UdsSettings");
            SerializedProperty fogP = serializedProfile.FindProperty(nameof(CloudSkyProfile.HeightFogDensity));
            string hint = fogP.floatValue > 0.001f
                ? CloudSkyLoc.Tr("高度雾 ON", "高度フォグ ON", "Height Fog ON")
                : CloudSkyLoc.Tr("多重散射 · 体积雾", "多重散乱・フォグ", "Scattering & Fog");

            bool open = HasSearch || foldCloudLightAndFog;
            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("云层受光与低空体积高度雾", "雲のライティングと高度フォグ", "Cloud Lighting & Height Fog"),
                NNKCloudGuiStyle.AccentSky, ref open, hint))
            {
                if (!HasSearch) foldCloudLightAndFog = open;
                return;
            }
            if (!HasSearch) foldCloudLightAndFog = open;

            PropertyWithReset("SunCloudIntensity", CloudSkyLoc.Tr("太阳照云亮度", "太陽の雲照射強度", "Sun Cloud Brightness"), 1.25f);
            PropertyWithReset("AmbientIntensity", CloudSkyLoc.Tr("天空环境补光", "天空環境ライト", "Sky Ambient Fill"), 0.75f);
            Property("CloudTint", CloudSkyLoc.Tr("云体固有染色", "雲のベースカラー", "Cloud Tint"));
            PropertyWithReset("ForwardScattering", CloudSkyLoc.Tr("逆光银边强度", "逆光シルバーライニング", "Silver Lining"), 0.72f);
            PropertyWithReset("AerialPerspective", CloudSkyLoc.Tr("远云大气透视融合", "遠方雲の大気遠近", "Cloud Aerial Perspective"), 1.0f);
            using (new EditorGUI.DisabledScope(profile.AtmosphereModel != CloudSkyAtmosphereModel.SpectralMultipleScattering))
            {
                Property("CloudLightShafts", CloudSkyLoc.Tr("云隙丁达尔光束", "雲間の光芒 (God Rays)", "Cloud Light Shafts"));
            }

            // 低空体积高度雾与山谷云海雾
            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("低空指数高度雾与山谷云海雾", "低空指数フォグ・雲海霧", "Exponential & Valley Height Fog"));
            PropertyWithReset(nameof(CloudSkyProfile.HeightFogDensity),
                CloudSkyLoc.Tr("低空高度雾浓度", "高度フォグ濃度", "Height Fog Density"), 0f);
            if (fogP.floatValue > 0.001f)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property(nameof(CloudSkyProfile.HeightFogBaseAltitude), CloudSkyLoc.Tr("雾层基准高度 (m)", "フォグ基準高度 (m)", "Fog Base Altitude (m)"));
                    Property(nameof(CloudSkyProfile.HeightFogFalloff), CloudSkyLoc.Tr("垂直衰减厚度 (m)", "減衰スケール (m)", "Vertical Falloff (m)"));
                    Property(nameof(CloudSkyProfile.HeightFogValleyBillow), CloudSkyLoc.Tr("山谷翻涌起伏度", "雲海のうねり", "Valley Billow"));
                    Property(nameof(CloudSkyProfile.HeightFogTint), CloudSkyLoc.Tr("雾海散射色调", "フォグの色合い", "Fog Tint"));
                    if (ExpertMode)
                        Property(nameof(CloudSkyProfile.HeightFogMaxDistanceKm), CloudSkyLoc.Tr("最大远裁距离 (km)", "最大距離 (km)", "Max Distance (km)"));
                }
            }
            PropertyWithReset(nameof(CloudSkyProfile.DustHazeIntensity),
                CloudSkyLoc.Tr("暖金浮尘霾浓度", "黄砂・ダスト霞", "Warm Dust Haze"), 0f);

            EditorGUI.BeginChangeCheck();
            bool newSync = EditorGUILayout.Toggle(
                CloudSkyLoc.Content("同步驱动场景方向光与环境光", "シーンの太陽・環境光を同期", "Sync Scene Sun & Ambient Light"),
                syncLighting);
            if (EditorGUI.EndChangeCheck())
            {
                if (!newSync && original != null) original.RestoreLighting();
                syncLighting = newSync;
                needsRefresh = true;
            }

            if (ExpertMode)
            {
                if (settings != null)
                {
                    NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("云内各向同性多重散射核心", "雲内部の等方性多重散乱", "Internal Multi-Scattering Core"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("PhiFwdIntensity"),
                        CloudSkyLoc.Content("内部散射通透度", "内部散乱強度", "Internal Scatter Gain"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("PhiFwdCompress"),
                        CloudSkyLoc.Content("强光防过曝压缩", "ハイライト圧縮", "Highlight Compression"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("PhiFwdBoundaryConfidence"),
                        CloudSkyLoc.Content("云顶受光立体权重", "雲頂法線ウェイト", "Top Normal Confidence"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("PhiFwdMSBuildScale"),
                        CloudSkyLoc.Content("多散射建立深度", "多重散乱構築スケール", "MS Build Scale"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("PhiFwdDepthPow"),
                        CloudSkyLoc.Content("云底暗部衰减指数", "雲底減衰カーブ", "Base Attenuation Pow"));
                }

                Property("BackwardScattering", CloudSkyLoc.Tr("顺光背向散射", "後方散乱", "Backward Scattering"));
                Property("MultipleScattering", CloudSkyLoc.Tr("多散射相位衰减", "多重散乱減衰", "Multi-Scatter Phase"));
                DrawNightCloudLighting();
                DrawLiveShadowsAndPreviewQuality();
            }

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        private void DrawLiveShadowsAndPreviewQuality()
        {
            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("实时地表云影与编辑器预览画质", "リアルタイム雲影とプレビュー品質", "Live Cloud Shadows & Preview Quality"));
            bool reviewGround = CloudSkyGroundShadowReview.FindReceiver() != null;
            EditorGUI.BeginChangeCheck();
            if (reviewGround)
                liveGroundShadow = EditorGUILayout.Toggle(CloudSkyLoc.Tr("预览地表云影", "地表の雲影", "Ground Cloud Shadows"), liveGroundShadow);
            else
                liveSceneShadow = EditorGUILayout.Toggle(CloudSkyLoc.Tr("方向光投影云影", "シーン雲影 (Cookie)", "Directional Cloud Shadows"), liveSceneShadow);
            bool groundShadow = reviewGround ? liveGroundShadow : liveSceneShadow;
            if (groundShadow)
            {
                liveGroundStrength = EditorGUILayout.Slider(CloudSkyLoc.Tr("云影浓度", "雲影の濃さ", "Shadow Strength"), liveGroundStrength, 0f, 1f);
                if (!reviewGround)
                    liveSceneShadowWidth = EditorGUILayout.Slider(CloudSkyLoc.Tr("云影范围 (m)", "雲影範囲 (m)", "Shadow Width (m)"), liveSceneShadowWidth, 1000f, 100000f);
            }
            liveVolume = EditorGUILayout.Toggle(CloudSkyLoc.Tr("编辑器低空体积光预览", "低空ボリューム光", "Live Volumetric Shafts"), liveVolume);
            if (liveVolume)
                liveShaftHaze = EditorGUILayout.Slider(CloudSkyLoc.Tr("低空湿雾浓度", "低空ミスト", "Shaft Haze"), liveShaftHaze, 0f, 2f);
            if (EditorGUI.EndChangeCheck())
                needsRefresh = true;

            int quality = ScenePreviewQuality;
            int next = NNKCloudGuiStyle.DrawSegmentedPills(quality, CloudSkyLoc.PreviewQualityLabels(), 23f);
            if (next != quality)
            {
                EditorPrefs.SetInt(PreviewQualityKey + "Mode", next);
                needsRefresh = true;
            }
            Property("ViewSamples", CloudSkyLoc.Tr("配置视线步数", "視線サンプル数", "View Ray Samples"));
            Property("SunSamples", CloudSkyLoc.Tr("配置太阳步数", "太陽サンプル数", "Sun Light Samples"));
            Property("MaxCloudDistance", CloudSkyLoc.Tr("云层最远绘制距离 (m)", "最大描画距離 (m)", "Max Cloud Distance (m)"));
            Property("MirrorQuality", CloudSkyLoc.Tr("VRChat 镜面反射质量", "ミラー反射品質", "Mirror Reflection Quality"));
        }

        // =====================================================================
        // 卡片 3A：24h 日月轨迹曲线、太阳与月亮
        // =====================================================================
        private void DrawCelestialSunMoonCard()
        {
            string rightHint = profile.SunMode == CloudSkySunMode.Manual
                ? $"{profile.ManualSunElevationDegrees:0.0}°"
                : FormatTime(solarTime);

            bool open = HasSearch || foldCelestialSunMoon;
            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("日月轨迹、太阳与月亮", "太陽・月の軌道と月齢", "Sun, Moon & 24h Trajectory"),
                NNKCloudGuiStyle.AccentGold, ref open, rightHint))
            {
                if (!HasSearch) foldCelestialSunMoon = open;
                return;
            }
            if (!HasSearch) foldCelestialSunMoon = open;

            // 交互式 24h 日月仰角曲线图
            if (NNKCloudGuiStyle.DrawCelestialElevationGraph(profile, solarTime, out float scrubbedHours))
            {
                serializedProfile.ApplyModifiedProperties();
                TrackSerializedClocks();
                Undo.RecordObject(profile, "Scrub CloudSky 24h Curve");
                solarPlaying = false;
                profile.SolarTimeHours = solarTime = trackedSolarTime = scrubbedHours;
                profile.WeatherPresetIndex = -1;
                EditorUtility.SetDirty(profile);
                serializedProfile.Update();
                needsRefresh = true;
            }
            GUILayout.Space(3f);

            EditorGUI.BeginChangeCheck();
            var mode = (CloudSkySunMode)EditorGUILayout.Popup(
                CloudSkyLoc.Tr("时间控制方式", "時間制御モード", "Time Control"),
                (int)profile.SunMode, CloudSkyLoc.SunModeLabels());
            if (EditorGUI.EndChangeCheck())
                SetTimeMode(mode);

            if (profile.SunMode == CloudSkySunMode.Manual)
            {
                Property("ManualSunAzimuthDegrees", CloudSkyLoc.Tr("太阳方位角 (°)", "太陽方位角 (°)", "Sun Azimuth (°)"));
                Property("ManualSunElevationDegrees", CloudSkyLoc.Tr("太阳仰角 (°)", "太陽高度角 (°)", "Sun Elevation (°)"));
            }
            else if (profile.UsesAstronomicalTime)
            {
                Property("CalendarYear", CloudSkyLoc.Tr("年份", "年", "Year"));
                Property("CalendarMonth", CloudSkyLoc.Tr("月份", "月", "Month"));
                Property("CalendarDay", CloudSkyLoc.Tr("日期", "日", "Day"));
                Property("UtcOffsetHours", CloudSkyLoc.Tr("UTC 时区", "UTC 時差", "UTC Offset"));
                Property("Latitude", CloudSkyLoc.Tr("纬度 (°)", "緯度 (°)", "Latitude (°)"));
                Property("Longitude", CloudSkyLoc.Tr("经度 (°)", "経度 (°)", "Longitude (°)"));
                if (ExpertMode)
                    Property("WorldNorthDegrees", CloudSkyLoc.Tr("世界北向偏角 (°)", "北方向オフセット (°)", "World North (°)"));
            }
            else
            {
                Property("ClockHeadingDegrees", CloudSkyLoc.Tr("日升日落朝向 (°)", "太陽軌道の向き (°)", "Orbit Heading (°)"));
                Property("ClockMaximumElevationDegrees", CloudSkyLoc.Tr("正午最高仰角 (°)", "南中高度 (°)", "Noon Peak Elevation (°)"));
                if (profile.UsesUnifiedTime)
                    Property("MoonCycle", CloudSkyLoc.Tr("月相周期 (0.5=满月)", "月齢周期 (0.5=満月)", "Lunar Cycle (0.5=Full)"));
            }

            if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                "Scene 镜头对准当前日落 / 蓝调 / 月亮", "現在の夕日・月・銀河へカメラを向ける", "Aim Scene View at Sun / Moon / Milky Way")))
                FocusTwilightShowcaseAngle();

            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("太阳光球与能量", "太陽ディスクと強度", "Solar Disk & Energy"));
            Property("SunColor", CloudSkyLoc.Tr("太阳光色", "太陽カラー", "Sun Color"));
            PropertyWithReset("SunIntensity", CloudSkyLoc.Tr("太阳发光强度", "太陽エネルギー", "Sun Intensity"), 7.5f);
            PropertyWithReset("SunAngularRadius", CloudSkyLoc.Tr("太阳视半径 (°)", "太陽の視半径 (°)", "Sun Radius (°)"), 0.27f);

            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("月亮与冰晶月华/月晕", "月・月光冠・22°月暈", "Moon & Lunar Halo"));
            Property("MoonEnabled", CloudSkyLoc.Tr("启用月亮", "月を表示", "Enable Moon"));
            if (serializedProfile.FindProperty("MoonEnabled").boolValue)
            {
                Property("MoonColor", CloudSkyLoc.Tr("月光颜色", "月光カラー", "Moon Color"));
                Property("MoonDiskIntensity", CloudSkyLoc.Tr("月面显示亮度", "月面の明るさ", "Moon Disk Brightness"));
                Property("MoonIntensity", CloudSkyLoc.Tr("满月环境照明强度", "月光の照明強度", "Moonlight Intensity"));
                Property(nameof(CloudSkyProfile.LunarOpticsEnabled),
                    CloudSkyLoc.Tr("高云彩色月华与 22° 月晕", "彩雲月光冠と22°月暈", "Lunar Corona & 22° Halo"));
                if (serializedProfile.FindProperty(nameof(CloudSkyProfile.LunarOpticsEnabled)).boolValue)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        Property(nameof(CloudSkyProfile.LunarCoronaIntensity), CloudSkyLoc.Tr("彩色衍射月华", "月光冠の強度", "Corona Intensity"));
                        Property(nameof(CloudSkyProfile.LunarHalo22Intensity), CloudSkyLoc.Tr("22° 冰晶月晕环", "22°月暈の強度", "22° Halo Intensity"));
                        Property(nameof(CloudSkyProfile.LunarCoronaRadiusScale), CloudSkyLoc.Tr("月华半径缩放", "月光冠サイズ", "Corona Radius Scale"));
                    }
                }
                if (ExpertMode)
                {
                    Property("MoonAlbedo", CloudSkyLoc.Tr("月面反照率贴图", "月面テクスチャ", "Moon Albedo Map"));
                    Property("MoonAngularRadius", CloudSkyLoc.Tr("月亮视半径 (°)", "月の視半径 (°)", "Moon Radius (°)"));
                    Property("MoonRotation", CloudSkyLoc.Tr("月面旋转 (°)", "月面の回転 (°)", "Moon Rotation (°)"));
                    if (!profile.UsesUnifiedTime)
                    {
                        Property("MoonElevation", CloudSkyLoc.Tr("月亮仰角 (°)", "月の高度角 (°)", "Moon Elevation (°)"));
                        Property("MoonAzimuth", CloudSkyLoc.Tr("月亮方位角 (°)", "月の方位角 (°)", "Moon Azimuth (°)"));
                        Property("MoonPhaseFromSun", CloudSkyLoc.Tr("按太阳方向自动计算月相", "太陽位置から月相を計算", "Auto Phase from Sun"));
                        if (!serializedProfile.FindProperty("MoonPhaseFromSun").boolValue)
                            Property("MoonPhaseAngle", CloudSkyLoc.Tr("手动月相角 (0=满月)", "手動月相角 (0=満月)", "Manual Phase Angle"));
                    }
                }
            }

            if (ExpertMode)
            {
                NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("时间流速与动画时钟", "アニメーション時計", "Playback Speeds"));
                hoursPerSecond = EditorGUILayout.Slider(
                    CloudSkyLoc.Tr("昼夜播放速度 (小时/秒)", "時刻再生速度 (時間/秒)", "Time Speed (hr/s)"),
                    hoursPerSecond, 0.01f, 1f);
                EditorGUI.BeginChangeCheck();
                double seconds = EditorGUILayout.DelayedDoubleField(
                    CloudSkyLoc.Tr("天空动画时间 (秒)", "アニメーション秒数", "Animation Time (s)"), animationTime);
                if (EditorGUI.EndChangeCheck() && !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds <= float.MaxValue)
                {
                    serializedProfile.ApplyModifiedProperties();
                    Undo.RecordObject(profile, "Set CloudSky Animation Time");
                    animationPlaying = false;
                    profile.AnimationTimeSeconds = animationTime = trackedAnimationTime = Math.Max(0d, seconds);
                    EditorUtility.SetDirty(profile);
                    serializedProfile.Update();
                    RememberPlayback();
                    needsRefresh = true;
                }
            }

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        // =====================================================================
        // 卡片 3B：真实星表、银河、流星雨与极光
        // =====================================================================
        private void DrawStarsGalaxyAuroraCard()
        {
            bool auroraOn = serializedProfile.FindProperty("AuroraEnabled").boolValue;
            string hint = auroraOn
                ? CloudSkyLoc.Tr("极光 ON", "オーロラ ON", "Aurora ON")
                : CloudSkyLoc.Tr("HYG 星表 · 银河", "実恒星・天の川", "HYG Stars & Galaxy");

            bool open = HasSearch || foldStarsGalaxyAurora;
            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("星空、银河、流星雨与极光", "星空・天の川・流星群・オーロラ", "Stars, Milky Way, Meteors & Aurora"),
                NNKCloudGuiStyle.AccentNight, ref open, hint))
            {
                if (!HasSearch) foldStarsGalaxyAurora = open;
                return;
            }
            if (!HasSearch) foldStarsGalaxyAurora = open;

            // 星空
            Property("StarsEnabled", CloudSkyLoc.Tr("启用夜空繁星", "星空を表示", "Enable Stars"));
            if (serializedProfile.FindProperty("StarsEnabled").boolValue)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property("RealStars", CloudSkyLoc.Tr("使用 HYG 真实星座星表", "HYG実在星座データを使用", "Real HYG Star Catalog"));
                    Property("StarIntensity", CloudSkyLoc.Tr("星光亮度", "星の明るさ", "Star Intensity"));
                    if (serializedProfile.FindProperty("RealStars").boolValue)
                        Property("StarLimitMagnitude", CloudSkyLoc.Tr("可见极限星等", "限界等級", "Limiting Magnitude"));
                    else
                        Property("StarDensity", CloudSkyLoc.Tr("程序星点密度", "星の密度", "Star Density"));
                    Property("StarScintillation", CloudSkyLoc.Tr("大气色散闪烁", "大気シンチレーション瞬き", "Atmospheric Twinkle"));
                    if (ExpertMode)
                    {
                        if (serializedProfile.FindProperty("RealStars").boolValue)
                            Property("RealStarData", CloudSkyLoc.Tr("HYG 星表纹理", "HYG星表データ", "HYG Star Texture"));
                        else
                            Property("StarSeed", CloudSkyLoc.Tr("随机星种", "ランダムシード", "Star Seed"));
                        Property("StarSize", CloudSkyLoc.Tr("星点角宽 (°)", "星のサイズ (°)", "Star Angular Size (°)"));
                        Property("StarsAutomaticVisibility", CloudSkyLoc.Tr("随白昼天光柔和淡出", "昼間の自動フェード", "Auto Daylight Fade"));
                    }
                }
            }

            // 银河
            Property("GalaxyEnabled", CloudSkyLoc.Tr("启用银河星云带", "天の川を表示", "Enable Milky Way"));
            if (serializedProfile.FindProperty("GalaxyEnabled").boolValue)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    SerializedProperty galModeProp = serializedProfile.FindProperty("GalaxyMapMode");
                    int curGal = Mathf.Clamp(galModeProp.enumValueIndex, 0, 1);
                    int nextGal = NNKCloudGuiStyle.DrawSegmentedPills(curGal, CloudSkyLoc.GalaxyModeLabels(), 23f);
                    if (nextGal != curGal)
                    {
                        galModeProp.enumValueIndex = nextGal;
                        serializedProfile.FindProperty("ObservedGalaxy").boolValue = true;
                    }
                    Property("GalaxyIntensity", CloudSkyLoc.Tr("银河亮度", "天の川の明るさ", "Milky Way Intensity"));
                    Property("GalaxySaturation", CloudSkyLoc.Tr("星云色彩饱和度", "天の川の彩度", "Milky Way Saturation"));
                    Property("GalaxyContrast", CloudSkyLoc.Tr("尘埃带对比度", "暗黒星雲コントラスト", "Dust Contrast"));
                    if (ExpertMode && nextGal == 0)
                    {
                        Property("GalaxyPanorama", CloudSkyLoc.Tr("自定义银河全景图", "銀河パノラマ画像", "Custom Galaxy Map"));
                        Property("GalaxyFineDetail", CloudSkyLoc.Tr("微细星云纹理", "微細ディテール", "Fine Detail"));
                    }
                }
            }

            if (ExpertMode && !profile.UsesAstronomicalTime)
                Property("StarRotation", CloudSkyLoc.Tr("天球整体旋转 (°)", "天球回転 (°)", "Celestial Rotation (°)"));

            // 流星雨
            bool prevMeteor = serializedProfile.FindProperty(nameof(CloudSkyProfile.MeteorShowerEnabled)).boolValue;
            Property(nameof(CloudSkyProfile.MeteorShowerEnabled), CloudSkyLoc.Tr("启用夜空流星雨", "流星群を表示", "Enable Meteor Shower"));
            bool nextMeteor = serializedProfile.FindProperty(nameof(CloudSkyProfile.MeteorShowerEnabled)).boolValue;
            if (!prevMeteor && nextMeteor && previewEnabled && !animationPlaying)
                animationPlaying = true;
            if (nextMeteor)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property(nameof(CloudSkyProfile.MeteorRate), CloudSkyLoc.Tr("流星划过频率", "出現頻度", "Meteor Rate"));
                    Property(nameof(CloudSkyProfile.MeteorBrightness), CloudSkyLoc.Tr("流星尾迹亮度", "流星の明るさ", "Meteor Brightness"));
                    if (ExpertMode)
                    {
                        Property(nameof(CloudSkyProfile.MeteorFireballRatio), CloudSkyLoc.Tr("火流星比例", "火球の割合", "Fireball Ratio"));
                        Property(nameof(CloudSkyProfile.MeteorRadiantElevation), CloudSkyLoc.Tr("辐射点仰角 (°)", "放射点高度 (°)", "Radiant Elevation (°)"));
                        Property(nameof(CloudSkyProfile.MeteorRadiantAzimuth), CloudSkyLoc.Tr("辐射点方位 (°)", "放射点方位 (°)", "Radiant Azimuth (°)"));
                    }
                }
            }

            // 极光
            Property("AuroraEnabled", CloudSkyLoc.Tr("启用高空极光幕帘", "オーロラを表示", "Enable Aurora Borealis"));
            if (serializedProfile.FindProperty("AuroraEnabled").boolValue)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property("AuroraIntensity", CloudSkyLoc.Tr("极光总亮度", "オーロラ輝度", "Aurora Intensity"));
                    Property("AuroraDensity", CloudSkyLoc.Tr("光幕环绕密度", "オーロラ密度", "Curtain Density"));
                    Property("AuroraSpeed", CloudSkyLoc.Tr("极光舞动流速", "揺らぎ速度", "Flow Speed"));
                    Property("AuroraUseGradient", CloudSkyLoc.Tr("自定义高度渐变色", "高度グラデーションを使用", "Use Height Gradient"));
                    if (serializedProfile.FindProperty("AuroraUseGradient").boolValue)
                    {
                        Property("AuroraGradient", CloudSkyLoc.Tr("高度色彩渐变", "発光グラデーション", "Aurora Gradient"));
                    }
                    else
                    {
                        Property("AuroraLowerColor", CloudSkyLoc.Tr("底缘翠绿光色", "下部カラー", "Lower Color"));
                        Property("AuroraMiddleColor", CloudSkyLoc.Tr("中部青蓝光色", "中間カラー", "Middle Color"));
                        Property("AuroraUpperColor", CloudSkyLoc.Tr("顶缘紫红光色", "上部カラー", "Upper Color"));
                    }
                    if (ExpertMode)
                        DrawAuroraExpertFields();
                }
            }

            if (ExpertMode)
            {
                NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("高层大气气辉", "大気光 (Airglow)", "Night Airglow"));
                Property("NightAtmosphere", CloudSkyLoc.Tr("启用夜间高层气辉", "夜間大気光を有効化", "Enable Night Airglow"));
                if (serializedProfile.FindProperty("NightAtmosphere").boolValue)
                {
                    Property("NightAdaptation", CloudSkyLoc.Tr("亮空压暗微星", "明順応コントラスト", "Sky Brightness Adaptation"));
                    Property("AirglowIntensity", CloudSkyLoc.Tr("气辉亮度", "大気光の強さ", "Airglow Intensity"));
                    Property("AirglowColor", CloudSkyLoc.Tr("气辉颜色", "大気光カラー", "Airglow Color"));
                }
            }

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        private void DrawAuroraExpertFields()
        {
            Property("AuroraContinuous", CloudSkyLoc.Tr("连续环绕幕帘模式", "連続カーテン構造", "Continuous Curtain"));
            bool continuous = serializedProfile.FindProperty("AuroraContinuous").boolValue;
            if (continuous)
            {
                Property("AuroraCoherent", CloudSkyLoc.Tr("连贯长弧光幕", "長弧コヒーレント幕", "Coherent Long Arc"));
                Property("AuroraRayLength", CloudSkyLoc.Tr("纵向射线长度", "光条の長さ", "Vertical Ray Length"));
                Property("AuroraGlow", CloudSkyLoc.Tr("外围柔光晕", "周囲のグロー", "Outer Glow"));
                Property("AuroraFlow", CloudSkyLoc.Tr("内部波纹流速", "内部フロー速度", "Internal Ripple Speed"));
                Property("AuroraCompanions", CloudSkyLoc.Tr("伴生副幕强度", "副カーテン強度", "Companion Curtains"));
                Property("AuroraSkyLayers", CloudSkyLoc.Tr("全天环绕伴生层数", "全天副レイヤー数", "Sky Companion Layers"));
                Property("AuroraLayers", CloudSkyLoc.Tr("主幕叠层数", "主レイヤー数", "Main Layer Count"));
            }
            Property("AuroraHeading", CloudSkyLoc.Tr("极光走向 (°)", "カーテンの向き (°)", "Heading (°)"));
            Property("AuroraBase", CloudSkyLoc.Tr("底缘海拔 (m)", "下部高度 (m)", "Base Altitude (m)"));
            Property("AuroraHeight", CloudSkyLoc.Tr("垂直高度 (m)", "垂直サイズ (m)", "Vertical Extent (m)"));
            Property("AuroraCurl", CloudSkyLoc.Tr("褶皱卷曲度", "カールの強さ", "Curtain Curl"));
            Property("AuroraSamples", CloudSkyLoc.Tr("极光步进采样数", "サンプル数", "Aurora Samples"));
            if (continuous && serializedProfile.FindProperty("AuroraCoherent").boolValue)
                DrawAuroraArtControls();
        }

        // =====================================================================
        // 卡片 4A：风暴闪电与远景雨幡
        // =====================================================================
        private void DrawStormAndCycleCard()
        {
            SerializedProperty lightEn = serializedProfile.FindProperty(nameof(CloudSkyProfile.LightningEnabled));
            SerializedProperty virgaP = serializedProfile.FindProperty(nameof(CloudSkyProfile.VirgaIntensity));
            bool precipitation = serializedProfile.FindProperty(nameof(CloudSkyProfile.RainIntensity)).floatValue > 0f
                || serializedProfile.FindProperty(nameof(CloudSkyProfile.SnowIntensity)).floatValue > 0f;
            string hint = precipitation
                ? CloudSkyLoc.Tr("有降水", "降水あり", "Precipitation")
                : lightEn.boolValue ? CloudSkyLoc.Tr("闪电已启用", "雷 ON", "Lightning ON")
                : CloudSkyLoc.Tr("无降水", "降水なし", "Dry");

            bool open = HasSearch || foldStormAndCycle;
            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("闪电、雨雪联动与远景雨幡", "雷・雨雪連携・遠景の雨筋", "Lightning, Rain & Snow"),
                NNKCloudGuiStyle.AccentStorm, ref open, hint))
            {
                if (!HasSearch) foldStormAndCycle = open;
                return;
            }
            if (!HasSearch) foldStormAndCycle = open;

            // 风暴闪电
            bool prevLight = lightEn.boolValue;
            Property(nameof(CloudSkyProfile.LightningEnabled), CloudSkyLoc.Tr("启用云内闪电与枝状落雷", "雲中稲妻・落雷を有効化", "Enable Storm Lightning"));
            if (!prevLight && lightEn.boolValue && previewEnabled && !animationPlaying)
                animationPlaying = true;
            if (lightEn.boolValue)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property(nameof(CloudSkyProfile.LightningIntensity), CloudSkyLoc.Tr("闪电发光强度", "稲妻の輝度", "Lightning Intensity"));
                    Property(nameof(CloudSkyProfile.LightningSceneBounce),
                        CloudSkyLoc.Tr("落雷照亮地面/建筑强度", "地面・建物への照り返し", "3D Scene Bounce Light"));
                    Property(nameof(CloudSkyProfile.LightningFrequency), CloudSkyLoc.Tr("闪击频率 (Hz)", "発生頻度 (Hz)", "Strike Frequency (Hz)"));
                    Property(nameof(CloudSkyProfile.LightningBoltAmount), CloudSkyLoc.Tr("云底分叉主闪比例", "雲底放電アーク比率", "Forked Bolt Ratio"));
                    Property(nameof(CloudSkyProfile.LightningColor), CloudSkyLoc.Tr("闪电色温", "稲妻のカラー", "Lightning Color"));
                    if (ExpertMode)
                        Property(nameof(CloudSkyProfile.LightningRadiusMeters), CloudSkyLoc.Tr("云内散射半径 (m)", "雲内散乱半径 (m)", "Cloud Glow Radius (m)"));
                }
            }

            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("雨雪联动（近景需配套插件跟随天空）",
                "雨雪連携（近景は対応プラグインで空に追従）", "Precipitation (nearby effects require compatible followers)"));
            PropertyWithReset(nameof(CloudSkyProfile.RainIntensity), CloudSkyLoc.Tr("雨量", "雨量", "Rain Intensity"), 0f);
            PropertyWithReset(nameof(CloudSkyProfile.SnowIntensity), CloudSkyLoc.Tr("雪量", "降雪量", "Snow Intensity"), 0f);
            PropertyWithReset(nameof(CloudSkyProfile.VirgaIntensity),
                CloudSkyLoc.Tr("远景云底雨幡 / 雪幕强度", "遠景の雨筋・雪幕の濃さ", "Distant Virga Veil"), 0f);
            if (virgaP.floatValue > 0.002f || precipitation)
                Property(nameof(CloudSkyProfile.PrecipWindTilt), CloudSkyLoc.Tr("随风斜吹倾角", "風による傾き", "Wind Slant"));

            if (ExpertMode)
                Property(nameof(CloudSkyProfile.WeatherGroundLevelY), CloudSkyLoc.Tr("场景地面高度 Y (m)", "地面基準高さ Y (m)", "Scene Ground Y (m)"));

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        // =====================================================================
        // 卡片 4B：双彩虹、冰晶日晕与镜头光晕
        // =====================================================================
        private void DrawOpticsHalosFlareCard()
        {
            bool open = HasSearch || foldOpticsHalosFlare;
            if (!NNKCloudGuiStyle.BeginFoldoutCard(
                CloudSkyLoc.Tr("双彩虹、冰晶日晕与镜头光晕", "二重虹・氷晶ハロ・レンズフレア", "Rainbows, Ice Halos & Lens Flare"),
                NNKCloudGuiStyle.AccentTeal, ref open, "Optics"))
            {
                if (!HasSearch) foldOpticsHalosFlare = open;
                return;
            }
            if (!HasSearch) foldOpticsHalosFlare = open;

            // 彩虹与副霓
            PropertyWithReset(nameof(CloudSkyProfile.RainbowAutoCoupling),
                CloudSkyLoc.Tr("雨后初晴自动双彩虹强度", "雨上がり自動二重虹の連動", "Sunshower Auto Rainbow"), 0f);
            Property(nameof(CloudSkyProfile.RainbowEnabled), CloudSkyLoc.Tr("常驻主彩虹", "主虹を常時表示", "Always Show Primary Rainbow"));
            if (serializedProfile.FindProperty(nameof(CloudSkyProfile.RainbowEnabled)).boolValue
                || serializedProfile.FindProperty(nameof(CloudSkyProfile.RainbowAutoCoupling)).floatValue > 0.01f)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property(nameof(CloudSkyProfile.RainbowIntensity), CloudSkyLoc.Tr("主虹亮度", "主虹の明るさ", "Primary Intensity"));
                    Property(nameof(CloudSkyProfile.SecondaryRainbowEnabled), CloudSkyLoc.Tr("启用副虹（霓）", "副虹を表示", "Enable Secondary Bow"));
                    if (serializedProfile.FindProperty(nameof(CloudSkyProfile.SecondaryRainbowEnabled)).boolValue)
                        Property(nameof(CloudSkyProfile.SecondaryRainbowIntensity), CloudSkyLoc.Tr("副虹亮度", "副虹の明るさ", "Secondary Intensity"));
                    Property(nameof(CloudSkyProfile.RainbowWidth), CloudSkyLoc.Tr("虹带宽度", "虹の幅", "Rainbow Width"));
                    if (ExpertMode)
                    {
                        Property(nameof(CloudSkyProfile.RainbowAzimuthOffset), CloudSkyLoc.Tr("水平偏移 (°)", "水平オフセット (°)", "Azimuth Offset (°)"));
                        Property(nameof(CloudSkyProfile.RainbowElevationOffset), CloudSkyLoc.Tr("高低偏移 (°)", "高度オフセット (°)", "Elevation Offset (°)"));
                        Property(nameof(CloudSkyProfile.RainbowArcLength), CloudSkyLoc.Tr("弧长 (°)", "弧の長さ (°)", "Arc Length (°)"));
                        Property(nameof(CloudSkyProfile.RainbowRotation), CloudSkyLoc.Tr("旋转 (°)", "回転 (°)", "Rotation (°)"));
                    }
                }
            }

            // 镜头光晕
            Property(nameof(CloudSkyProfile.LensFlareEnabled), CloudSkyLoc.Tr("启用太阳镜头光晕", "太陽レンズフレアを表示", "Enable Solar Lens Flare"));
            if (serializedProfile.FindProperty(nameof(CloudSkyProfile.LensFlareEnabled)).boolValue)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Property(nameof(CloudSkyProfile.LensFlareIntensity), CloudSkyLoc.Tr("光晕总强度", "フレア強度", "Flare Intensity"));
                    Property(nameof(CloudSkyProfile.LensFlareSize), CloudSkyLoc.Tr("光晕尺寸", "フレアサイズ", "Flare Scale"));
                    if (ExpertMode)
                    {
                        Property(nameof(CloudSkyProfile.LensFlareGlow), CloudSkyLoc.Tr("中心柔光", "中心グロー", "Core Glow"));
                        Property(nameof(CloudSkyProfile.LensFlareGhosts), CloudSkyLoc.Tr("镜片重影反射", "ゴースト反射", "Lens Ghosts"));
                        Property(nameof(CloudSkyProfile.LensFlareRing), CloudSkyLoc.Tr("色散光环", "色収差リング", "Chromatic Ring"));
                        Property(nameof(CloudSkyProfile.LensFlareStreak), CloudSkyLoc.Tr("横向拉丝", "アナモルフィック光条", "Streak"));
                        Property(nameof(CloudSkyProfile.LensFlareStar), CloudSkyLoc.Tr("星芒", "スターバースト", "Starburst"));
                        Property(nameof(CloudSkyProfile.LensFlareColorSplit), CloudSkyLoc.Tr("边缘色散", "色収差量", "Color Split"));
                    }
                }
            }

            // 冰晶日晕与日弧
            if (ExpertMode)
            {
                NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("大气六方冰晶日晕与稀有日弧 (11 种)", "氷晶ハロ・幻日・環天頂アーク", "Atmospheric Ice Crystal Halos"));
                DrawIceHalos();
            }
            else
            {
                SerializedProperty haloMask = serializedProfile.FindProperty(nameof(CloudSkyProfile.IceHaloMask));
                bool halo22 = (haloMask.intValue & 1) != 0;
                bool nextHalo22 = EditorGUILayout.Toggle(
                    CloudSkyLoc.Content("启用 22° 太阳冰晶日晕与幻日", "22°日暈・幻日を表示", "Enable 22° Solar Halo & Sundogs"),
                    halo22);
                if (nextHalo22 != halo22)
                    haloMask.intValue = nextHalo22 ? (haloMask.intValue | 3) : 0;
            }

            NNKCloudGuiStyle.EndFoldoutCard();
        }

        // =====================================================================
        // 页签 5：VRChat 一键发布、HDR 烘焙与 3D 噪声/曲线/手绘工坊
        // =====================================================================
        private void DrawPublishAndWorkshopTab()
        {
            publishSubTab = NNKCloudGuiStyle.DrawSegmentedPills(publishSubTab, CloudSkyLoc.PublishSubTabLabels(), 26f);
            GUILayout.Space(4f);

            if (publishSubTab == 0)
            {
                DrawVrchatPublishAndBakeCards();
            }
            else
            {
                EnsureWorkshopSources();
                if (publishSubTab == 1)
                {
                    NNKCloudTextureBakerWindow.DrawEmbeddedBakerUI(
                        bakerConfig,
                        ref bakerComputeShader,
                        ref bakerPreviewTarget,
                        ref bakerPreviewChannel,
                        ref bakerPreviewSlice,
                        ref bakerPreviewTex,
                        onTexturesBaked: set =>
                        {
                            var sources = NNKCloudTextureBakerWindow.SyncToDefaultSourcesAsset(set, bakerConfig);
                            if (sources != null && profile != null)
                            {
                                Undo.RecordObject(profile, "Bind Baked CloudSky Textures");
                                profile.UdsCloudAssets = sources;
                                EditorUtility.SetDirty(profile);
                                serializedProfile.Update();
                                needsRefresh = true;
                            }
                        },
                        showStandaloneHeader: true);
                }
                else if (publishSubTab == 2)
                {
                    if (NNKCloudTextureBakerWindow.DrawProfileCurveEditor(profile.UdsCloudAssets, profile.UdsSettings))
                    {
                        needsRefresh = true;
                        SceneView.RepaintAll();
                    }
                }
                else
                {
                    serializedProfile.ApplyModifiedProperties();
                    float maxDist = profile != null ? profile.MaxCloudDistance : 70000f;
                    Vector2 windDir = profile != null ? new Vector2(profile.Wind.x, profile.Wind.y) : Vector2.right;
                    if (NNKCloudTextureBakerWindow.DrawCloudPainter(profile.UdsCloudAssets, profile.UdsSettings,
                        ref painterBrushMode, ref painterBrushRadius, ref painterBrushStrength, profile, maxDist, windDir))
                    {
                        EditorUtility.SetDirty(profile);
                        serializedProfile.Update();
                        needsRefresh = true;
                        SceneView.RepaintAll();
                    }
                }
            }
        }

        private void EnsureWorkshopSources()
        {
            if (profile.UdsCloudAssets == null || !profile.UdsCloudAssets.IsComplete)
            {
                var ensured = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
                if (ensured != null)
                {
                    serializedProfile.FindProperty("UdsCloudAssets").objectReferenceValue = ensured;
                    serializedProfile.ApplyModifiedProperties();
                    serializedProfile.Update();
                }
            }
        }

        private void DrawVrchatPublishAndBakeCards()
        {
            // 1. VRChat 零脚本实时天空发布卡
            NNKCloudGuiStyle.BeginCard(
                CloudSkyLoc.Tr("VRChat 零脚本实时天空发布", "VRChat ゼロスクリプト公開", "VRChat 0-Script Sky Publish"),
                NNKCloudGuiStyle.AccentPrimary, "VRChat SDK3 Ready");

            bool hasDepthVol = CloudSkyDepthVolumeSync.HasDepthVolumeInActiveScene();
            bool hasWeatherVol = CloudSkyWeatherVolumeSync.HasWeatherVolumeInActiveScene();
            bool birpOk = GraphicsSettings.currentRenderPipeline == null;

            string targetPublishPath = CloudSkyBuilder.GetScenePublishMaterialPath();
            NNKCloudGuiStyle.DrawMutedNote(
                $"<color=#4ADE80>✓</color> {CloudSkyLoc.Tr("零运行时 C# 脚本（100% 原生材质与查表上传 VRChat）", "ランタイムC#スクリプトゼロ（VRChat完全対応）", "Zero Runtime C# Scripts (100% VRChat Native)")}\n" +
                $"<color={(birpOk ? "#4ADE80" : "#F59E0B")}>{(birpOk ? "✓" : "!")}</color> {CloudSkyLoc.Tr("渲染管线：Built-in Render Pipeline (BIRP)", "描画パイプライン：Built-in RP (BIRP)", "Render Pipeline: Built-in RP (BIRP)")}\n" +
                $"<color={(hasDepthVol ? "#4ADE80" : "#94A3B8")}>{(hasDepthVol ? "✓" : "○")}</color> {CloudSkyLoc.Tr(hasDepthVol ? "场景 3D 深度遮挡体：已装配（高空俯瞰地面不挡云）" : "场景 3D 深度遮挡体：将在发布时自动装配", hasDepthVol ? "3D深度オクルーダー：配置済み" : "3D深度オクルーダー：公開時に自動配置", hasDepthVol ? "Scene 3D Depth Occluder: Installed" : "Scene 3D Depth Occluder: Auto-installed on publish")}\n" +
                $"<color=#38BDF8>→</color> {CloudSkyLoc.Tr("当前场景独立输出路径：", "現在のシーン専用出力先：", "Per-Scene Output Path: ")}{targetPublishPath}");

            GUILayout.Space(4f);
            EditorGUI.BeginChangeCheck();
            bool newVrcDyn = EditorGUILayout.ToggleLeft(
                CloudSkyLoc.Content(
                    "支持 VRChat 24h 动态太阳升降动画（开启蓝噪逐像素光谱大气）",
                    "VRChat 24h 太陽アニメーション対応（ピクセル毎スペクトル大気）",
                    "Support VRChat 24h Animated Sun (Per-Pixel Spectral Sky)",
                    "固定时刻地图无需勾选（默认使用烘焙 SkyView 查表性能最高）；若地图中用 Animator 旋转太阳做日出日落流转，请勾选此项。",
                    "固定時刻ワールドではオフ推奨（LUT使用で最軽量）。Animatorで太陽を回す昼夜ワールドではオンにしてください。",
                    "Leave unchecked for static-time worlds (fastest LUT path). Check if an Animator rotates the Sun in VRChat."),
                profile.VrchatDynamicSky);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(profile, "Toggle VRChat Dynamic Sky");
                profile.VrchatDynamicSky = newVrcDyn;
                EditorUtility.SetDirty(profile);
            }

            GUILayout.Space(5f);
            if (NNKCloudGuiStyle.DrawAccentButton(
                CloudSkyLoc.Tr("一键发布 VRChat 实时体积云材质并同步当前场景",
                    "VRChat用リアルタイム雲マテリアルを生成・シーンへ適用",
                    "Publish VRChat Realtime Sky Material & Sync Scene"),
                NNKCloudGuiStyle.AccentPrimary, 32f))
            {
                PublishRealtimeVrchatMaterial();
            }

            if (previousPublishedSkybox != null && RenderSettings.skybox != previousPublishedSkybox)
            {
                GUILayout.Space(3f);
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "↺ 恢复发布前的场景天空盒材质", "↺ 公開前のスカイボックスに戻す", "↺ Revert to Pre-Publish Skybox"), 21f))
                {
                    StopPreview();
                    RenderSettings.skybox = previousPublishedSkybox;
                    CloudSkyDepthVolumeSync.SyncSceneDepthVolume(previousPublishedSkybox, allowDiskWrite: false);
                    CloudSkyWeatherVolumeSync.SyncSceneWeatherVolume(previousPublishedSkybox, allowDiskWrite: false);
                    EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                    SceneView.RepaintAll();
                }
            }

            GUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    hasDepthVol ? "重新同步深度遮挡体" : "装配 3D 深度遮挡体",
                    "3D深度オクルーダーを同期", "Sync 3D Depth Occluder"), 22f))
                {
                    CloudSkyDepthVolumeSync.EnsureDepthVolumeInScene(RenderSettings.skybox, markDirty: true, recordUndo: true);
                    SceneView.RepaintAll();
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    hasWeatherVol ? "重新同步低空雾与落雷壳体" : "装配低空雾与落雷壳体",
                    "高度フォグ・落雷ボリュームを同期", "Sync Fog & Lightning Volume"), 22f))
                {
                    serializedProfile.ApplyModifiedProperties();
                    CloudSkyWeatherVolumeSync.EnsureWeatherVolumeInScene(RenderSettings.skybox, markDirty: true, recordUndo: true);
                    CloudSkyWeatherVolumeSync.SyncSceneWeatherVolume(RenderSettings.skybox, allowDiskWrite: true);
                    SceneView.RepaintAll();
                }
                if (CloudSkyBuilder.IsAuthoringRepository() && NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "导出 .unitypackage 发布包", ".unitypackage を書き出し", "Export .unitypackage"), 22f))
                {
                    CloudSkyBuilder.ExportPackage();
                }
            }
            NNKCloudGuiStyle.EndCard();

            // 2. 六面体线性 HDR 天空盒烘焙卡（静态极致性能模式）
            NNKCloudGuiStyle.BeginCard(
                CloudSkyLoc.Tr("静态六面体 HDR 天空盒烘焙 (Cubemap)", "6面リニアHDRスカイボックスベイク", "Static 6-Face HDR Cubemap Baker"),
                NNKCloudGuiStyle.AccentEmerald, "HDR Cubemap");

            EditorGUI.BeginChangeCheck();
            observationPosition = EditorGUILayout.Vector3Field(
                CloudSkyLoc.Tr("烘焙观察点坐标 (m)", "ベイク観察位置 (m)", "Observer Position (m)"), observationPosition);
            if (EditorGUI.EndChangeCheck())
                needsRefresh = true;

            if (Camera.main != null && NNKCloudGuiStyle.DrawSecondaryButton(
                CloudSkyLoc.Content("读取当前主相机位置", "メインカメラ位置を取得", "Use Main Camera Position"), 20f))
            {
                observationPosition = Camera.main.transform.position;
                needsRefresh = true;
            }

            faceSize = EditorGUILayout.IntPopup(CloudSkyLoc.Tr("单面分辨率", "各面の解像度", "Face Resolution"), faceSize,
                new[] { "256", "512", "1024", "2048", "4096" }, new[] { 256, 512, 1024, 2048, 4096 });
            bakeViewSamples = EditorGUILayout.IntSlider(CloudSkyLoc.Tr("烘焙视线采样", "視線サンプル数", "View Samples"), bakeViewSamples, 16, 512);
            bakeSunSamples = EditorGUILayout.IntSlider(CloudSkyLoc.Tr("烘焙太阳采样", "太陽サンプル数", "Sun Samples"), bakeSunSamples, 2, 64);
            outputFolder = EditorGUILayout.TextField(CloudSkyLoc.Tr("导出目录", "出力フォルダ", "Output Folder"), outputFolder);
            outputName = EditorGUILayout.TextField(CloudSkyLoc.Tr("天空成品名", "出力名", "Output Name"), outputName);

            GUILayout.Space(4f);
            if (NNKCloudGuiStyle.DrawAccentButton(
                CloudSkyLoc.Tr("烘焙六面体线性 HDR 天空盒", "6面リニアHDRスカイボックスをベイク", "Bake 6-Face Linear HDR Cubemap"),
                NNKCloudGuiStyle.AccentEmerald, 28f))
                Bake();

            if (!string.IsNullOrEmpty(lastOutput))
            {
                GUILayout.Space(4f);
                NNKCloudGuiStyle.DrawMutedNote(CloudSkyLoc.Tr("最近烘焙成品：", "最新出力：", "Latest Bake: ") + lastOutput);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("应用烘焙成品到场景", "シーンへ適用", "Apply to Scene"), 22f))
                        ApplyBaked();
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("应用 HDR 环境反射", "HDR反射を適用", "Apply HDR Reflection"), 22f))
                        RefreshEnvironment();
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("在 Project 中定位", "Projectで表示", "Ping Asset"), 22f))
                        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(lastOutput));
                }
            }
            NNKCloudGuiStyle.EndCard();

            // 3. 着色器预热与调试视图
            NNKCloudGuiStyle.BeginCard(
                CloudSkyLoc.Tr("编辑器辅助工具与调试视图", "補助ツール・デバッグ表示", "Utilities & Debug Views"),
                NNKCloudGuiStyle.AccentTeal);
            DrawShaderWarmup();
            GUILayout.Space(3f);
            if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("打开地表云影评图工具", "地表の雲影プレビューツールを開く", "Open Ground Cloud Shadow Tool"), 22f))
            {
                CommitClocks();
                CloudSkyGroundShadowReview.Open(profile);
            }

            if (ExpertMode && profile.UdsSettings != null)
            {
                SerializedProperty settings = serializedProfile.FindProperty("UdsSettings");
                SerializedProperty debugProp = settings.FindPropertyRelative("DebugViewMode");
                NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("通道调试视图（仅影响编辑器预览）", "チャンネルデバッグ表示", "Channel Debug View"));
                EditorGUI.BeginChangeCheck();
                int nextDebug = GUILayout.SelectionGrid(
                    Mathf.Clamp(debugProp.intValue, 0, 7), CloudSkyLoc.DebugViewLabels(), 2);
                if (EditorGUI.EndChangeCheck())
                    debugProp.intValue = nextDebug;
            }
            NNKCloudGuiStyle.EndCard();
        }

        private void DrawBottomVrchatFooter()
        {
            Rect bar = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(bar, NNKCloudGuiStyle.BannerBg);
                EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width, 1f), NNKCloudGuiStyle.BannerBorder);
            }
            GUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(10f);
                bool texOk = profile.UdsCloudAssets != null && profile.UdsCloudAssets.IsComplete;
                bool depthOk = CloudSkyDepthVolumeSync.HasDepthVolumeInActiveScene();
                string readiness =
                    $"<color=#4ADE80>✓</color> {CloudSkyLoc.Tr("零运行时脚本", "0スクリプト", "0-Script")}   " +
                    $"<color={(texOk ? "#4ADE80" : "#F59E0B")}>{(texOk ? "✓" : "!")}</color> {CloudSkyLoc.Tr("体积贴图就绪", "3Dテクスチャ準備完了", "3D Noise Ready")}   " +
                    $"<color={(depthOk ? "#4ADE80" : "#94A3B8")}>{(depthOk ? "✓" : "○")}</color> {CloudSkyLoc.Tr("深度遮挡", "深度オクルーダー", "Depth Occluder")}";

                if (position.width >= 560f)
                    GUILayout.Label(readiness, EditorStyles.miniLabel, GUILayout.Height(26f));

                GUILayout.FlexibleSpace();
                float btnW = position.width >= 560f ? 210f : Mathf.Max(180f, position.width - 24f);
                if (NNKCloudGuiStyle.DrawAccentButton(
                    CloudSkyLoc.Tr("一键发布 VRChat 天空材质", "VRChat 空マテリアルを公開", "Publish VRChat Sky Material"),
                    NNKCloudGuiStyle.AccentPrimary, 26f, btnW))
                {
                    PublishRealtimeVrchatMaterial();
                }
                GUILayout.Space(10f);
            }
            GUILayout.Space(6f);
            EditorGUILayout.EndVertical();
        }

        private void PublishRealtimeVrchatMaterial()
        {
            try
            {
                serializedProfile?.ApplyModifiedProperties();
                CommitClocks();
                Material prePublishSky = (previewEnabled && original != null) ? original.Skybox : RenderSettings.skybox;
                solarPlaying = animationPlaying = false;
                StopPreview();

                Undo.IncrementCurrentGroup();
                int undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Publish CloudSky VRChat Sky");

                Light sun = RenderSettings.sun;
                if (sun != null)
                    Undo.RecordObjects(new Object[] { sun, sun.transform }, "Sync CloudSky Sun Light");

                Material vrcMat = CloudSkyBuilder.BakeRealtimeVRChatMaterial(profile);
                if (prePublishSky != vrcMat)
                    previousPublishedSkybox = prePublishSky;

                RenderSettings.skybox = vrcMat;
                CloudSkyLightingSnapshot.FromProfile(profile).Apply(sun);
                CloudSkyDepthVolumeSync.EnsureDepthVolumeInScene(vrcMat, markDirty: true, recordUndo: true);
                CloudSkyDepthVolumeSync.SyncSceneDepthVolume(vrcMat, allowDiskWrite: true);
                CloudSkyWeatherVolumeSync.EnsureWeatherVolumeInScene(vrcMat, markDirty: true, recordUndo: true);
                CloudSkyWeatherVolumeSync.SyncSceneWeatherVolume(vrcMat, allowDiskWrite: true);
                Undo.CollapseUndoOperations(undoGroup);

                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorGUIUtility.PingObject(vrcMat);
                SceneView.RepaintAll();
                error = null;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                Debug.LogException(exception);
            }
        }

        // =====================================================================
        // 预设、属性绘制与辅助工具方法
        // =====================================================================
        private void ApplyNnkPreset(NnkWeatherPreset preset, int coreSlotIndex = -1)
        {
            serializedProfile.ApplyModifiedProperties();
            CommitClocks();
            Undo.RecordObject(profile, "Apply CloudSky Preset");
            if (profile.UdsCloudAssets == null || !profile.UdsCloudAssets.IsComplete)
                profile.UdsCloudAssets = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
            if (profile.UdsSettings == null)
                profile.UdsSettings = new CloudSkyUdsSettings();
            profile.CloudShapeMask = CloudSkyProfile.UdsCloudMask;
            profile.CloudShape = CloudSkyCloudShape.UdsNative;
            profile.DiffusionModel = CloudSkyDiffusionModel.SourceIntegral;
            profile.InternalDiffusion = true;
            profile.AerosolScaleHeightKm = 0.80f;
            profile.AerosolSingleScatteringAlbedo = 0.972f;
            profile.SolarPhysicalOptics = 1.0f;

            bool isDaytimeClearOrCloud = preset == NnkWeatherPreset.ClearSky
                || preset == NnkWeatherPreset.FairCumulus
                || preset == NnkWeatherPreset.PartlyCloudy
                || preset == NnkWeatherPreset.CloudySea
                || preset == NnkWeatherPreset.Overcast;

            if (isDaytimeClearOrCloud)
            {
                // 从晚霞/蓝调/雨/雪切回晴朗或积云时，自动恢复明亮晴空太阳高度
                if (profile.SunMode == CloudSkySunMode.Manual)
                {
                    if (profile.ManualSunElevationDegrees < 16f || profile.ManualSunElevationDegrees > 164f)
                    {
                        profile.ManualSunElevationDegrees = 38f;
                        profile.ManualSunAzimuthDegrees = 148f;
                    }
                }
                else if (profile.GetSunDirection().y < 0.25f)
                {
                    profile.SunMode = CloudSkySunMode.UnifiedClock;
                    profile.SolarTimeHours = solarTime = trackedSolarTime = 14.5f;
                }
            }

            profile.UdsSettings.UseCloudPaint = false;
            profile.UdsSettings.ApplyPreset(preset, profile);
            profile.WeatherPresetIndex = coreSlotIndex;
            if (!isDaytimeClearOrCloud)
                solarPlaying = false;

            EditorUtility.SetDirty(profile);
            serializedProfile.Update();
            TrackSerializedClocks();
            needsRefresh = true;
        }

        private void Property(string name, string label, string tooltip = null)
        {
            SerializedProperty property = serializedProfile.FindProperty(name);
            if (property != null)
                EditorGUILayout.PropertyField(property, new GUIContent(label, tooltip ?? property.tooltip), true);
        }

        private void PropertyWithReset(string name, string label, float defaultValue)
        {
            SerializedProperty property = serializedProfile.FindProperty(name);
            if (property == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);
                if (NNKCloudGuiStyle.DrawResetButton())
                    property.floatValue = defaultValue;
            }
        }

        private static void RelativePropertyWithReset(SerializedProperty parent, string relName, string label, float defaultValue)
        {
            SerializedProperty prop = parent.FindPropertyRelative(relName);
            if (prop == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(prop, new GUIContent(label, prop.tooltip), true);
                if (NNKCloudGuiStyle.DrawResetButton())
                    prop.floatValue = defaultValue;
            }
        }

        private void EnumChoice(string name, string label, string[] choices, string tooltip)
        {
            SerializedProperty property = serializedProfile.FindProperty(name);
            if (property == null) return;
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUILayout.Popup(new GUIContent(label, tooltip), property.enumValueIndex, choices);
            if (EditorGUI.EndChangeCheck() && selected >= 0)
                property.enumValueIndex = selected;
        }

        private void DrawExposure()
        {
            CloudSkyProfile active = previewEnabled && runtimeProfile != null ? runtimeProfile : profile;
            if (profile.UsesUnifiedTime && ExpertMode)
            {
                Property("DayNightExposure", CloudSkyLoc.Tr("启用昼夜独立曝光", "昼夜別露出を有効化", "Separate Day/Night Exposure"));
                if (serializedProfile.FindProperty("DayNightExposure").boolValue)
                {
                    PropertyWithReset("Exposure", CloudSkyLoc.Tr("白天基准曝光", "昼の露出", "Day Exposure"), 0.78f);
                    PropertyWithReset("NightExposure", CloudSkyLoc.Tr("夜晚曝光", "夜の露出", "Night Exposure"), 2.2f);
                    PropertyWithReset("TwilightAutoExposure", CloudSkyLoc.Tr("晨昏自动曝光补偿", "薄明自動露出補正", "Twilight Auto Exposure"), 0.80f);
                    PropertyWithReset("TwilightBlueClarity", CloudSkyLoc.Tr("蓝调清澈通透度", "ブルーアワー透明度", "Blue Hour Clarity"), 0.55f);
                    return;
                }
            }
            PropertyWithReset("Exposure", CloudSkyLoc.Tr("显示曝光", "ベース露出", "Display Exposure"), 0.78f);
            PropertyWithReset("TwilightAutoExposure", CloudSkyLoc.Tr("晨昏自动曝光补偿", "薄明自動露出補正", "Twilight Auto Exposure"), 0.80f);
            PropertyWithReset("TwilightBlueClarity", CloudSkyLoc.Tr("蓝调清澈通透度", "ブルーアワー透明度", "Blue Hour Clarity"), 0.55f);
            if (ExpertMode)
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.FloatField(CloudSkyLoc.Tr("当前等效总曝光", "実効露出", "Effective Exposure"),
                        active.GetEffectiveDisplayExposure());
            }
        }

        private void DrawNightCloudLighting()
        {
            NNKCloudGuiStyle.DrawSubHeader(CloudSkyLoc.Tr("夜间云层受光细分", "夜間雲のライティング", "Night Cloud Lighting"));
            Property("MoonCloudIntensity", CloudSkyLoc.Tr("月光照云倍率", "月光の雲照射", "Moonlight on Clouds"));
            Property("StarCloudIntensity", CloudSkyLoc.Tr("星光与银河照云倍率", "星・銀河の雲照射", "Starlight on Clouds"));
            Property("NightCloudAmbient", CloudSkyLoc.Tr("深空环境兜底光", "夜空アンビエント", "Night Sky Ambient"));
            Property("NightCloudTopColor", CloudSkyLoc.Tr("夜空补光颜色", "夜空ライト色", "Night Top Color"));
            Property("CloudLightPollution", CloudSkyLoc.Tr("地面城市光污染补光", "地上光害ライト", "Ground Light Pollution"));
            Property("NightCloudBottomColor", CloudSkyLoc.Tr("地面补光颜色", "地上ライト色", "Ground Light Color"));
            Property("AuroraCloudIntensity", CloudSkyLoc.Tr("极光照云倍率", "オーロラの雲照射", "Aurora on Clouds"));
            Property("AirglowCloudIntensity", CloudSkyLoc.Tr("气辉照云倍率", "大気光の雲照射", "Airglow on Clouds"));
        }

        private void DrawSharedHorizontalWind()
        {
            SerializedProperty windProperty = serializedProfile.FindProperty("Wind");
            Vector4 wind = windProperty.vector4Value;
            EditorGUI.BeginChangeCheck();
            Vector2 direction = EditorGUILayout.Vector2Field(
                CloudSkyLoc.Tr("风向 X / Z", "風向 X / Z", "Wind Direction X / Z"), new Vector2(wind.x, wind.y));
            float windSpeed = EditorGUILayout.Slider(
                CloudSkyLoc.Tr("风速 (m/s)", "風速 (m/s)", "Wind Speed (m/s)"), wind.z, 0f, 60f);
            if (EditorGUI.EndChangeCheck())
                windProperty.vector4Value = new Vector4(direction.x, direction.y, windSpeed, wind.w);
        }

        private void DrawShaderWarmup()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (CloudSkyShaderWarmup.Running)
                {
                    if (NNKCloudGuiStyle.DrawSecondaryButton(new GUIContent(CloudSkyLoc.Tr("停止", "停止", "Stop")), 20f, 56f))
                        CloudSkyShaderWarmup.Cancel();
                    int done = CloudSkyShaderWarmup.Completed;
                    int total = CloudSkyShaderWarmup.Total;
                    EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(),
                        (float)done / Mathf.Max(1, total),
                        $"{CloudSkyLoc.Tr("预编译着色器", "シェーダー準備", "Warming Shaders")} · {done}/{total}");
                }
                else
                {
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                        "预热全部着色器变体", "全シェーダーを事前コンパイル", "Warm All Shader Variants"), 22f))
                    {
                        try
                        {
                            CloudSkyShaderWarmup.Start(CloudSkyShaderWarmup.BuildPlan());
                            error = null;
                        }
                        catch (Exception exception)
                        {
                            error = exception.Message;
                            Debug.LogException(exception);
                        }
                    }
                    if (!string.IsNullOrEmpty(CloudSkyShaderWarmup.Result))
                        GUILayout.Label(CloudSkyLoc.ResultTextOrRaw(CloudSkyShaderWarmup.Result), EditorStyles.miniLabel);
                }
            }
            if (!string.IsNullOrEmpty(CloudSkyShaderWarmup.Error))
                EditorGUILayout.HelpBox(CloudSkyShaderWarmup.Error, MessageType.Error);
        }

        private void DrawViewWarning()
        {
            if (PlayerSettings.colorSpace == ColorSpace.Gamma)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8f);
                    using (new EditorGUILayout.VerticalScope())
                    {
                        EditorGUILayout.HelpBox(CloudSkyLoc.Tr(
                            "检测到当前工程处于 Gamma 色彩空间！物理光谱大气与 HDR 散射推荐在 Linear（线性色彩空间）下工作，否则曝光与暮色对比度会失真。",
                            "現在のプロジェクトは Gamma カラースペースです。物理大気・HDR雲散乱には Linear カラースペースを強く推奨します。",
                            "Project is currently in Gamma Color Space! Physical spectral sky and HDR cloud scattering are calibrated for Linear Color Space."),
                            MessageType.Warning);
                        if (NNKCloudGuiStyle.DrawAccentButton(
                            CloudSkyLoc.Tr("一键切换工程为 Linear 线性色彩空间", "Linear カラースペースへ切替", "Switch Project to Linear Color Space"),
                            NNKCloudGuiStyle.AccentPrimary, 22f))
                        {
                            PlayerSettings.colorSpace = ColorSpace.Linear;
                            needsRefresh = true;
                        }
                    }
                    GUILayout.Space(8f);
                }
            }

            SceneView view = SceneView.lastActiveSceneView;
            int cloudMask = profile.EnabledCloudShapes;
            bool hasClouds = ((cloudMask & CloudSkyProfile.ProceduralCloudMask) != 0 && profile.Coverage > 0f)
                || ((cloudMask & CloudSkyProfile.UdsCloudMask) != 0 && profile.UdsSettings != null && profile.UdsSettings.HasActiveClouds())
                || (profile.CloudBodyEnabled && profile.CloudBody != null)
                || (profile.ReferenceCloudsEnabled && profile.ReferenceCloudAssets != null);
            if (!previewEnabled || view == null || view.camera == null || !hasClouds)
                return;

            Vector3 position3D = view.camera.transform.position;
            const double radius = 6360000d;
            double altitude = Math.Sqrt((double)position3D.x * position3D.x
                + (radius + position3D.y) * (radius + position3D.y)
                + (double)position3D.z * position3D.z) - radius;
            float topThickness = Math.Max(1f, profile.CloudThickness);
            if ((cloudMask & CloudSkyProfile.UdsCloudMask) != 0 && profile.UdsSettings != null && profile.UdsSettings.CbCoverage > 0.002f)
                topThickness = Math.Max(topThickness, profile.UdsSettings.CbHeight);

            if (position3D.y < -2500f)
            {
                EditorGUILayout.HelpBox(CloudSkyLoc.Tr(
                    "当前 Scene 相机位于极深地下 (< -2500m)；可点击顶栏「地面视角」一键返回标准观察高度。",
                    "Sceneカメラが地下深く (< -2500m) にあります。「地上視点」で観察位置へ戻れます。",
                    "Scene camera is deep underground (< -2500m). Click 'Ground View' in the top bar."), MessageType.Info);
            }
            else if (altitude - Math.Max(0f, profile.CloudBase) - topThickness > Math.Max(100f, profile.MaxCloudDistance))
            {
                EditorGUILayout.HelpBox(CloudSkyLoc.Tr(
                    "当前 Scene 视点超出云层最大绘制距离；可点击「地面视角」返回观察点。",
                    "Sceneカメラが雲の最大描画距離を超えています。",
                    "Scene camera exceeds Max Cloud Distance."), MessageType.Warning);
            }
        }

        private void FocusObservationPoint()
        {
            FocusObservationRotation(GroundViewRotation);
        }

        private void ReviewFullQuality()
        {
            TrackSerializedClocks();
            CloudSkyProfile snapshot = Instantiate(profile);
            snapshot.hideFlags = HideFlags.HideAndDontSave;
            CopyPreviewClocksTo(snapshot);
            SceneView view = SceneView.lastActiveSceneView;
            Camera camera = view != null && !view.orthographic && !view.in2DMode ? view.camera : null;
            try
            {
                CloudSkyQualityReviewWindow.Open(snapshot,
                    camera != null ? camera.transform.position : observationPosition,
                    camera != null ? camera.transform.rotation : GroundViewRotation,
                    camera != null ? camera.fieldOfView : 60f);
                error = null;
            }
            catch (Exception exception)
            {
                if (snapshot != null) DestroyImmediate(snapshot);
                error = exception.Message;
                Debug.LogException(exception);
            }
        }

        private void FocusCelestial(double ra, double declination)
        {
            CloudSkyProfile state = previewEnabled && runtimeProfile != null ? runtimeProfile : profile;
            Vector3 direction = CloudSkyCelestialClock.GetEquatorialToWorld(state)
                .MultiplyVector(CloudSkyCelestialClock.EquatorialDirection(ra, declination));
            if (direction.y < 0f)
            {
                error = CloudSkyLoc.Tr("目标天体在当前时刻位于地平线下。", "対象天体は現在地平線の下にあります。", "Target celestial body is currently below the horizon.");
                return;
            }
            FocusObservationRotation(Quaternion.LookRotation(direction));
        }

        private void FocusObservationRotation(Quaternion rotation)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null)
            {
                error = CloudSkyLoc.Tr("请先打开 Scene 视图。", "先に Scene ビューを開いてください。", "Please open a Scene View first.");
                return;
            }
            view.in2DMode = false;
            view.orthographic = false;
            view.rotation = rotation;
            view.size = 1f;
            Vector3 pos = observationPosition;
            pos.y = Mathf.Max(pos.y, 0.5f);
            float distance = view.size / Mathf.Sin(view.cameraSettings.fieldOfView * 0.5f * Mathf.Deg2Rad);
            view.pivot = pos + rotation * Vector3.forward * distance;
            view.sceneViewState.showSkybox = true;
            if (!previewEnabled)
                StartPreview();
            needsRefresh = true;
            error = null;
            view.Repaint();
            Repaint();
        }

        private void FocusTwilightShowcaseAngle()
        {
            if (profile == null) return;
            Vector3 sun = profile.GetSunDirection();
            if (sun.y < -0.18f)
            {
                if (profile.MoonEnabled)
                {
                    Vector3 moon = profile.GetMoonDirection();
                    float moonAz = Mathf.Repeat(Mathf.Atan2(moon.x, moon.z) * Mathf.Rad2Deg, 360f);
                    FocusObservationRotation(Quaternion.Euler(-16f, moonAz, 0f));
                    return;
                }
                if (profile.GalaxyEnabled)
                {
                    FocusCelestial(17.760333, -28.936175);
                    return;
                }
            }
            float sunAzimuth = Mathf.Repeat(Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg, 360f);
            bool lookClearBlueHour = profile.SunMode == CloudSkySunMode.Manual
                && profile.ManualSunElevationDegrees < -1.5f
                && profile.TwilightBlueClarity >= 0.88f;
            float yaw = lookClearBlueHour ? Mathf.Repeat(sunAzimuth + 106f, 360f) : sunAzimuth;
            FocusObservationRotation(Quaternion.Euler(-12f, yaw, 0f));
        }

        private void PlaceNnkSupercellInFront()
        {
            serializedProfile.ApplyModifiedProperties();
            Undo.RecordObject(profile, "Place CloudSky Supercell Anvil");
            if (profile.UdsSettings == null)
                profile.UdsSettings = new CloudSkyUdsSettings();
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 origin = observationPosition;
            Vector3 forward = GroundViewRotation * Vector3.forward;
            if (view != null && view.camera != null)
            {
                origin = view.camera.transform.position;
                forward = view.camera.transform.forward;
            }
            profile.UdsSettings.PlaceSupercellInFrontOf(origin, forward, profile, 24000f);
            EditorUtility.SetDirty(profile);
            serializedProfile.Update();
            needsRefresh = true;
        }

        private void SetClockPlayback(bool solar, bool playing)
        {
            if (!previewEnabled)
                StartPreview();
            if (solar) solarPlaying = playing; else animationPlaying = playing;
            lastTick = EditorApplication.timeSinceStartup;
            if (!playing) CommitClocks();
            needsRefresh = true;
            RememberPlayback();
            Repaint();
        }

        private void RememberPlayback()
        {
            resumeAfterReload = previewEnabled;
            resumeAnimationPlaying = animationPlaying;
            resumeSolarPlaying = solarPlaying;
        }

        private static string FormatTime(float hours)
        {
            int minutes = Mathf.RoundToInt(Mathf.Repeat(hours, 24f) * 60f) % (24 * 60);
            return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
        }

        private void SetTimeMode(CloudSkySunMode mode)
        {
            serializedProfile.ApplyModifiedProperties();
            TrackSerializedClocks();
            CommitClocks();
            Undo.RecordObject(profile, "Set CloudSky Day Night Control");
            if (mode == CloudSkySunMode.UnifiedClock)
            {
                if (profile.UsesAstronomicalTime)
                    profile.SunMode = CloudSkySunMode.UnifiedClock;
                else
                    profile.EnableUnifiedTime();
            }
            else
                profile.SunMode = mode;
            solarTime = trackedSolarTime = profile.SolarTimeHours;
            solarCalendar = trackedCalendar = CloudSkyCelestialClock.Calendar(profile);
            animationTime = trackedAnimationTime = profile.AnimationTimeSeconds;
            solarPlaying = false;
            EditorUtility.SetDirty(profile);
            serializedProfile.Update();
            needsRefresh = true;
        }

        private void InitializeCloudAmount(string name, float initialValue)
        {
            SerializedProperty property = serializedProfile.FindProperty(name);
            if (property != null && property.floatValue <= 0f)
                property.floatValue = initialValue;
        }

        private static int FirstCloudIndex(int mask)
        {
            int index = 0;
            while (index < 7 && (mask & (1 << index)) == 0)
                index++;
            return index;
        }

        private static int DrawCloudToggles(string[] labels, int mask)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    int bit = 1 << i;
                    bool on = (mask & bit) != 0;
                    if (NNKCloudGuiStyle.DrawPresetChip((on ? "✓ " : "") + labels[i], on))
                        mask = on ? (mask & ~bit) : (mask | bit);
                }
            }
            return mask;
        }

        private bool DrawCloudBody()
        {
            SerializedProperty enabled = serializedProfile.FindProperty("CloudBodyEnabled");
            SerializedProperty asset = serializedProfile.FindProperty("CloudBody");
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(asset, CloudSkyLoc.Content("三维云体资产", "3D雲アセット", "3D Cloud Body Asset"));
            bool assetChanged = EditorGUI.EndChangeCheck();
            var body = asset.objectReferenceValue as CloudSkyCloudBody;
            bool available = body != null && body.DensityTexture != null;
            if (assetChanged && !available)
                enabled.boolValue = false;
            using (new EditorGUI.DisabledScope(!available && !enabled.boolValue))
                EditorGUILayout.PropertyField(enabled, CloudSkyLoc.Content("使用独立三维云体", "独立3D雲体を使用", "Use 3D Cloud Body"));
            if (!enabled.boolValue)
                return false;
            Property("CloudBodyCenter", CloudSkyLoc.Tr("云体中心 X/Y/Z (m)", "中心座標 (m)", "Center X/Y/Z (m)"));
            Property("CloudBodyRotation", CloudSkyLoc.Tr("云体旋转 (°)", "回転 (°)", "Rotation (°)"));
            Property("CloudBodyDensity", CloudSkyLoc.Tr("密度倍率", "密度倍率", "Density Multiplier"));
            return true;
        }

        private void DrawReferenceClouds()
        {
            Property("Coverage", CloudSkyLoc.Tr("整体云量", "雲量", "Coverage"));
            Property("Density", CloudSkyLoc.Tr("整体密度", "密度", "Density"));
            Property("CloudBase", CloudSkyLoc.Tr("云底高度 (m)", "雲底高度 (m)", "Cloud Base (m)"));
            Property("CloudThickness", CloudSkyLoc.Tr("高度范围 (m)", "雲層の厚さ (m)", "Thickness (m)"));
            SerializedProperty settings = serializedProfile.FindProperty("ReferenceSettings");
            if (settings != null)
            {
                EditorGUILayout.PropertyField(settings.FindPropertyRelative("Anvil"), CloudSkyLoc.Content("砧顶展开", "かなとこ展開", "Anvil Spread"));
                EditorGUILayout.PropertyField(settings.FindPropertyRelative("StormBodyStrength"), CloudSkyLoc.Content("风暴塔体密度", "塔状雲の密度", "Tower Strength"));
            }
        }

        private void DrawHighClouds(bool referenceAssetsShown, bool showSharedLayout, int mask)
        {
            SerializedProperty settings = serializedProfile.FindProperty("ReferenceSettings");
            if (!referenceAssetsShown)
                Property("ReferenceCloudAssets", CloudSkyLoc.Tr("背景薄云图集资产", "背景薄雲アセット", "Backdrop Cloud Asset"));
            var assets = serializedProfile.FindProperty("ReferenceCloudAssets").objectReferenceValue as CloudSkyReferenceClouds;
            if (assets != null && assets.BackgroundMap != null && settings != null)
            {
                BoundedVector(settings.FindPropertyRelative("BackgroundLayers"),
                    CloudSkyLoc.Tr("薄云通道 A/B/C 权重", "薄雲チャンネル A/B/C", "Backdrop Channels A/B/C"), 0f, 1f, "");
                EditorGUILayout.PropertyField(settings.FindPropertyRelative("BackgroundIntensity"),
                    CloudSkyLoc.Content("薄云亮度", "薄雲の明るさ", "Backdrop Intensity"));
                EditorGUILayout.PropertyField(settings.FindPropertyRelative("BackgroundContrast"),
                    CloudSkyLoc.Content("边缘对比度", "エッジコントラスト", "Backdrop Contrast"));
                EditorGUILayout.PropertyField(settings.FindPropertyRelative("BackgroundOpticalDepth"),
                    CloudSkyLoc.Content("遮光厚度", "光学的厚さ", "Optical Depth"));
            }
        }

        private void ApplyHighCloudRecommended(CloudSkyHighCloudShape shape, int currentMask)
        {
            serializedProfile.ApplyModifiedProperties();
            Undo.RecordObject(profile, "Apply High Cloud Preset");
            int bit = CloudSkyProfile.HighCloudShapeBit(shape);
            int nextMask = currentMask | bit;
            profile.ApplyHighCloudPreset(shape);
            profile.HighCloudShapeMask = nextMask;
            profile.HighClouds = nextMask != 0;
            EditorUtility.SetDirty(profile);
            serializedProfile.Update();
            needsRefresh = true;
        }

        private static void BoundedVector(SerializedProperty field, string label, float min, float max,
            string tooltip, bool slider = true)
        {
            if (field == null) return;
            Vector3 value = field.vector3Value;
            EditorGUI.BeginChangeCheck();
            if (slider)
            {
                EditorGUILayout.LabelField(new GUIContent(label, tooltip), EditorStyles.boldLabel);
                for (int axis = 0; axis < 3; ++axis)
                    value[axis] = EditorGUILayout.Slider(new GUIContent("ABC"[axis].ToString(), tooltip), value[axis], min, max);
            }
            else value = EditorGUILayout.Vector3Field(new GUIContent(label, tooltip), value);
            if (EditorGUI.EndChangeCheck())
            {
                for (int axis = 0; axis < 3; ++axis) value[axis] = Mathf.Clamp(value[axis], min, max);
                field.vector3Value = value;
            }
        }

        private void DrawAuroraArtControls()
        {
            var enabled = serializedProfile.FindProperty("AuroraArtControls");
            bool value = EditorGUILayout.Toggle(CloudSkyLoc.Tr("启用独立分层呼吸动态", "独立レイヤー・呼吸アニメ", "Independent Motion & Breathing"), enabled.boolValue);
            if (value != enabled.boolValue)
            {
                serializedProfile.ApplyModifiedProperties();
                Undo.RecordObject(profile, "Set Aurora Independent Controls");
                if (value) profile.EnableAuroraArtControls(animationTime);
                else profile.AuroraArtControls = false;
                EditorUtility.SetDirty(profile);
                serializedProfile.Update();
                needsRefresh = true;
            }
            if (!value) return;
            Property("AuroraSwayAmount", CloudSkyLoc.Tr("大幕摆动幅度", "大カーテンの揺れ", "Curtain Sway"));
            Property("AuroraFoldAmount", CloudSkyLoc.Tr("细褶皱幅度", "ひだの振幅", "Fold Amount"));
            Property("AuroraBreathStrength", CloudSkyLoc.Tr("明暗呼吸强度", "呼吸変化の強さ", "Breathing Strength"));
            Property("AuroraBreathPeriod", CloudSkyLoc.Tr("呼吸周期 (秒)", "呼吸周期 (秒)", "Breathing Period (s)"));
            Property("AuroraRimGain", CloudSkyLoc.Tr("底缘高亮增益", "下部エッジ輝度", "Lower Rim Gain"));
            Property("AuroraBodyGain", CloudSkyLoc.Tr("主体柔光增益", "本体輝度", "Body Gain"));
            Property("AuroraTailGain", CloudSkyLoc.Tr("顶尾细束增益", "上部光条輝度", "Upper Tail Gain"));
        }

        private void DrawIceHalos()
        {
            Vector3 sun = previewEnabled && renderer?.Material != null
                ? (Vector3)renderer.Material.GetVector("_SunDirection") : profile.GetSunDirection();
            float elevation = CloudSkyIceHalos.Elevation(sun);
            int height = CloudSkyIceHalos.RareHeight(elevation);
            SerializedProperty freeProp = serializedProfile.FindProperty(nameof(CloudSkyProfile.IceHaloFreeElevation));
            bool freeElevation = freeProp != null && freeProp.boolValue;

            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (float angle in CloudSkyIceHalos.Elevations)
                {
                    bool aligned = Mathf.Abs(elevation - angle) <= 0.05f;
                    if (NNKCloudGuiStyle.DrawPresetChip($"{angle:0.#}°", aligned))
                        SetIceHaloSunElevation(angle);
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("日弧预览窗", "ハロ図鑑", "Halo Study"), 20f))
                    CloudSkyIceHaloStudyWindow.Open();
            }

            if (freeProp != null)
            {
                EditorGUILayout.PropertyField(freeProp,
                    CloudSkyLoc.Content("任意太阳仰角近似投影", "任意の太陽高度で近似投影", "Free Sun Elevation Projection"));
                freeElevation = freeProp.boolValue;
            }

            SerializedProperty mask = serializedProfile.FindProperty(nameof(CloudSkyProfile.IceHaloMask));
            SerializedProperty strengths = serializedProfile.FindProperty(nameof(CloudSkyProfile.IceHaloStrengths));
            if (strengths.arraySize != CloudSkyIceHalos.Count)
            {
                int previousSize = strengths.arraySize;
                strengths.arraySize = CloudSkyIceHalos.Count;
                for (int arc = previousSize; arc < strengths.arraySize; arc++)
                    strengths.GetArrayElementAtIndex(arc).floatValue = CloudSkyIceHalos.DefaultStrength;
            }
            int effectiveHeight = height >= 0 ? height : (freeElevation && elevation >= 0f ? (elevation < 29.4f ? 0 : 1) : -1);
            for (int arc = 0; arc < CloudSkyIceHalos.Count; arc++)
            {
                int flag = 1 << arc;
                bool available = elevation >= 0f && CloudSkyIceHalos.Available(arc, effectiveHeight);
                SerializedProperty strength = strengths.GetArrayElementAtIndex(arc);
                using (new EditorGUI.DisabledScope(!available))
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool active = EditorGUILayout.ToggleLeft(
                        $"{CloudSkyIceHalos.Names[arc]} [{CloudSkyIceHalos.DirectionHints[arc]}]",
                        (mask.intValue & flag) != 0, GUILayout.Width(EditorGUIUtility.labelWidth + 32f));
                    int updatedMask = active ? mask.intValue | flag : mask.intValue & ~flag;
                    if (updatedMask != mask.intValue)
                        mask.intValue = updatedMask;
                    using (new EditorGUI.DisabledScope(!active))
                    {
                        EditorGUI.BeginChangeCheck();
                        float value = EditorGUILayout.Slider(strength.floatValue, 0f, 2f);
                        if (EditorGUI.EndChangeCheck())
                            strength.floatValue = value;
                    }
                }
            }
        }

        private void SetIceHaloSunElevation(float elevation)
        {
            serializedProfile.ApplyModifiedProperties();
            TrackSerializedClocks();
            CommitClocks();
            Vector3 sun = profile.GetSunDirection();
            Undo.RecordObject(profile, "Align Sun for Ice Halos");
            profile.SunMode = CloudSkySunMode.Manual;
            profile.ManualSunAzimuthDegrees = Mathf.Repeat(Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg, 360f);
            profile.ManualSunElevationDegrees = elevation;
            solarPlaying = false;
            EditorUtility.SetDirty(profile);
            serializedProfile.Update();
            needsRefresh = true;
        }

        // =====================================================================
        // 预览质量配置与实时渲染循环 (与自动化测试严格保持一致)
        // =====================================================================
        private static int ScenePreviewQuality => Mathf.Clamp(EditorPrefs.GetInt(PreviewQualityKey + "Mode", 1), 0, 4);

        private static Vector3Int ScenePreviewSettings(int quality)
        {
            switch (quality)
            {
                case 0: return new Vector3Int(PreviewViewSamples, PreviewSunSamples, 1);
                case 1: return new Vector3Int(112, 16, 1);
                case 2: return new Vector3Int(192, 24, 1);
                case FollowProfileQuality: return Vector3Int.zero;
                default:
                    int scattering = Mathf.Clamp(EditorPrefs.GetInt(PreviewQualityKey + "Scattering", 1), 0, 2);
                    if (scattering == (int)CloudSkyDiffusionModel.SpatialScattering
                        && !EditorPrefs.HasKey(SpatialBudgetKey))
                        return CustomPreviewSettings(new Vector3Int(0, 0, scattering), -1);
                    return new Vector3Int(
                        Mathf.Clamp(EditorPrefs.GetInt(PreviewQualityKey + "View", 128), 16, 512),
                        Mathf.Clamp(EditorPrefs.GetInt(PreviewQualityKey + "Sun", 16), 2, 64),
                        scattering);
            }
        }

        internal static Vector3Int CustomPreviewSettings(Vector3Int requested, int previousScattering)
        {
            return requested.z == (int)CloudSkyDiffusionModel.SpatialScattering && requested.z != previousScattering
                ? new Vector3Int(16, 2, requested.z) : requested;
        }

        private static int PreviewSpatialBudget => Mathf.Clamp(EditorPrefs.GetInt(SpatialBudgetKey, 1), 1, 4);

        internal static void ApplyScenePreviewQuality(CloudSkyProfile snapshot, int quality)
        {
            Vector3Int settings = ScenePreviewSettings(quality);
            if (settings.x != 0)
            {
                snapshot.ViewSamples = quality == 0 ? Mathf.Min(settings.x, snapshot.ViewSamples) : settings.x;
                snapshot.SunSamples = quality == 0 ? Mathf.Min(settings.y, snapshot.SunSamples) : settings.y;
            }
            snapshot.DiffusionModel = CloudSkyDiffusionModel.SourceIntegral;
            snapshot.InternalDiffusion = true;
        }

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (!previewEnabled || profile == null || EditorApplication.isCompiling
                || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                lastTick = now;
                return;
            }
            if (original == null || original.Scene != SceneManager.GetActiveScene()
                || original.Sun != RenderSettings.sun)
            {
                CommitClocks();
                solarPlaying = animationPlaying = false;
                StopPreview();
                error = CloudSkyLoc.Tr("场景或太阳绑定已变化，实时预览已安全暂停。",
                    "シーンまたは太陽ライトが変更されたため、プレビューを一時停止しました。",
                    "Active scene or bound Sun light changed; live preview paused.");
                Repaint();
                return;
            }
            if (now - lastRender < 0.05d)
                return;
            double elapsed = Math.Max(now - lastTick, 0d);
            double delta = Math.Min(elapsed, 0.2d);
            lastTick = now;
            BindProfile();
            TrackSerializedClocks();
            string cloudFamilySource = CloudSkyCloudFamilyProfile.Encode(profile.CloudFamilyProfile);
            if (cloudFamilySource != trackedCloudFamilySource)
            {
                trackedCloudFamilySource = cloudFamilySource;
                needsRefresh = true;
            }
            if (solarPlaying)
            {
                float advancedTime = solarTime + (float)(delta * hoursPerSecond);
                if (profile.UsesAstronomicalTime)
                    solarCalendar = CloudSkyCelestialClock.AdvanceCalendar(solarCalendar,
                        Mathf.FloorToInt(advancedTime / 24f));
                solarTime = Mathf.Repeat(advancedTime, 24f);
                needsRefresh = true;
            }
            if (animationPlaying)
            {
                animationTime += elapsed;
                needsRefresh = true;
            }
            if (solarPlaying || animationPlaying)
            {
                CloudSkyTacticalMapWindow.RepaintIfOpen();
            }
            bool wasWaitingForNightEffects = compilation.NightEffectsPending;
            bool wasWaitingForNightLighting = compilation.NightLightingPending;
            if (!needsRefresh && !wasWaitingForNightEffects && !wasWaitingForNightLighting
                && liveShadows?.Pending != true)
                return;
            try
            {
                EditorUtility.CopySerialized(profile, runtimeProfile);
                runtimeProfile.hideFlags = HideFlags.HideAndDontSave;
                CopyPreviewClocksTo(runtimeProfile);
                ApplyScenePreviewQuality(runtimeProfile, ScenePreviewQuality);
                if (!compilation.Prepare(runtimeProfile, allowPartialNight: true))
                {
                    needsRefresh = true;
                    lastRender = now;
                    Repaint();
                    return;
                }
                bool nightEffectsPending = compilation.NightEffectsPending;
                bool nightLightingPending = compilation.NightLightingPending;
                if (!needsRefresh && nightEffectsPending == wasWaitingForNightEffects
                    && nightLightingPending == wasWaitingForNightLighting && liveShadows?.Pending != true)
                {
                    lastRender = now;
                    return;
                }
                if (renderer == null) renderer = new CloudSkyPreviewRenderer();
                Material skybox = renderer.Update(runtimeProfile, solarPlaying || animationPlaying,
                    observationPosition, runtimeProfile.EffectiveAtmosphereSamples,
                    includeNightLighting: !nightLightingPending, includeNightEffects: !nightEffectsPending);
                skybox.SetFloat("_SpatialPreviewBudget",
                    ScenePreviewQuality == CustomPreviewQuality ? PreviewSpatialBudget : 4);
                if (syncLighting)
                {
                    ApplyPreviewLighting(runtimeProfile);
                }
                if (RenderSettings.skybox != skybox)
                    RenderSettings.skybox = skybox;
                CloudSkyDepthVolumeSync.EnsureAutoInstalledForInteractiveScene(skybox);
                CloudSkyDepthVolumeSync.SyncSceneDepthVolume(skybox, allowDiskWrite: false);
                CloudSkyWeatherVolumeSync.EnsureAutoInstalledForInteractiveScene(skybox);
                CloudSkyWeatherVolumeSync.SyncSceneWeatherVolume(skybox, allowDiskWrite: false);
                if (liveShadows == null)
                    liveShadows = new CloudSkyLiveShadows(CloudSkyGroundShadowReview.FindReceiver());
                liveShadows.Update(skybox, observationPosition, liveGroundShadow ? liveGroundStrength : 0f, liveVolume,
                    liveSceneShadow ? liveGroundStrength : 0f, liveSceneShadowWidth, liveShaftHaze);
                needsRefresh = false;
                lastRender = now;
                error = null;
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
                Repaint();
            }
            catch (Exception exception)
            {
                error = exception.Message;
                StopPreview();
                Debug.LogException(exception);
            }
        }

        private void CopyPreviewClocksTo(CloudSkyProfile target)
        {
            target.SolarTimeHours = solarTime;
            if (target.UsesAstronomicalTime)
            {
                target.CalendarYear = solarCalendar.x;
                target.CalendarMonth = solarCalendar.y;
                target.CalendarDay = solarCalendar.z;
            }
            target.AnimationTimeSeconds = animationTime;
        }

        private void TrackSerializedClocks()
        {
            if (profile == null) return;
            if (Math.Abs(profile.SolarTimeHours - trackedSolarTime) > 0.00001f)
                solarTime = trackedSolarTime = profile.SolarTimeHours;
            Vector3Int calendar = CloudSkyCelestialClock.Calendar(profile);
            if (calendar != trackedCalendar)
                solarCalendar = trackedCalendar = calendar;
            if (Math.Abs(profile.AnimationTimeSeconds - trackedAnimationTime) > 0.00001d)
                animationTime = trackedAnimationTime = profile.AnimationTimeSeconds;
        }

        private void CommitClocks()
        {
            if (profile == null || boundProfile != profile)
                return;
            if (Math.Abs(profile.SolarTimeHours - solarTime) < 0.00001f
                && Math.Abs(profile.AnimationTimeSeconds - animationTime) < 0.00001d
                && (!profile.UsesAstronomicalTime || solarCalendar == trackedCalendar))
                return;
            Undo.RecordObject(profile, "Freeze CloudSky Clocks");
            profile.SolarTimeHours = trackedSolarTime = solarTime;
            if (profile.UsesAstronomicalTime)
            {
                profile.CalendarYear = solarCalendar.x;
                profile.CalendarMonth = solarCalendar.y;
                profile.CalendarDay = solarCalendar.z;
                trackedCalendar = solarCalendar;
            }
            profile.AnimationTimeSeconds = trackedAnimationTime = animationTime;
            EditorUtility.SetDirty(profile);
        }

        private void StartPreview()
        {
            if (profile == null || previewEnabled || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            BindProfile();
            original = ScenePreviewState.Capture();
            previewGeneration++;
            previewEnabled = true;
            RememberPlayback();
            lastTick = EditorApplication.timeSinceStartup;
            needsRefresh = true;
        }

        private void StopPreview()
        {
            ReleasePreview(false);
        }

        private void ReleasePreview(bool preservePlayback)
        {
            if (!preservePlayback)
                resumeAfterReload = false;
            resumeAfterSave = false;
            previewGeneration++;
            if (previewEnabled && original != null && !restoringSceneState)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                bool switchedScene = false;
                restoringSceneState = true;
                try
                {
                    if (original.Scene.IsValid() && original.Scene.isLoaded)
                    {
                        switchedScene = activeScene != original.Scene
                            && SceneManager.SetActiveScene(original.Scene);
                        if (SceneManager.GetActiveScene() == original.Scene)
                        {
                            if (renderer != null && RenderSettings.skybox == renderer.Material
                                && RenderSettings.skybox != original.Skybox)
                                RenderSettings.skybox = original.Skybox;
                            original.RestoreLighting();
                        }
                        else
                        {
                            original.RestoreSun();
                        }
                    }
                    else
                    {
                        original.RestoreSun();
                    }
                }
                finally
                {
                    if (switchedScene && activeScene.IsValid() && activeScene.isLoaded)
                        SceneManager.SetActiveScene(activeScene);
                    restoringSceneState = false;
                }
            }
            previewEnabled = false;
            compilation.Dispose();
            liveShadows?.Dispose();
            liveShadows = null;
            if (renderer != null) renderer.Dispose();
            renderer = null;
            original = null;
            CloudSkyDepthVolumeSync.ReleasePreviewMaterial();
            CloudSkyWeatherVolumeSync.ReleasePreviewMaterial();
            if (CloudSkyDepthVolumeSync.IsSceneReady())
            {
                CloudSkyDepthVolumeSync.SyncSceneDepthVolume(RenderSettings.skybox, allowDiskWrite: false);
                CloudSkyWeatherVolumeSync.SyncSceneWeatherVolume(RenderSettings.skybox, allowDiskWrite: false);
                SceneView.RepaintAll();
            }
        }

        private static void ApplyPreviewLighting(CloudSkyProfile state)
        {
            CloudSkyLightingSnapshot.FromProfile(state).Apply(RenderSettings.sun);
        }

        private void CreateProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                CloudSkyLoc.Tr("新建天空配置", "新規スカイ設定", "New Sky Profile"), "Sky Profile", "asset", "");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                CommitClocks();
                CloudSkyProfile created = CloudSkyProfile.CreateFromMaterial(source, path);
                created.EnableUnifiedTime();
                EditorUtility.SetDirty(created);
                profile = created;
                BindProfile();
                StartPreview();
                SaveProfile();
                error = null;
            }
            catch (Exception exception) { error = exception.Message; }
        }

        private void SaveProfile()
        {
            CommitClocks();
            if (profile == null) return;
            AssetDatabase.SaveAssetIfDirty(profile);
            if (profile.CloudFamilyProfile != null && EditorUtility.IsPersistent(profile.CloudFamilyProfile))
                AssetDatabase.SaveAssetIfDirty(profile.CloudFamilyProfile);
            if (profile.UdsCloudAssets != null && EditorUtility.IsPersistent(profile.UdsCloudAssets))
            {
                AssetDatabase.SaveAssetIfDirty(profile.UdsCloudAssets);
                if (profile.UdsCloudAssets.ProfileData != null && EditorUtility.IsPersistent(profile.UdsCloudAssets.ProfileData))
                    AssetDatabase.SaveAssetIfDirty(profile.UdsCloudAssets.ProfileData);
                if (profile.UdsCloudAssets.Profile != null && EditorUtility.IsPersistent(profile.UdsCloudAssets.Profile))
                    AssetDatabase.SaveAssetIfDirty(profile.UdsCloudAssets.Profile);
                if (profile.UdsCloudAssets.CloudPaint != null && EditorUtility.IsPersistent(profile.UdsCloudAssets.CloudPaint))
                    AssetDatabase.SaveAssetIfDirty(profile.UdsCloudAssets.CloudPaint);
            }
        }

        private void DuplicateProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                CloudSkyLoc.Tr("另存天空配置", "別名で保存", "Save Profile Copy"), profile.name + " Copy", "asset", "");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                CommitClocks();
                profile = profile.DuplicateToAsset(path);
                BindProfile();
            }
            catch (Exception exception) { error = exception.Message; }
        }

        private void Bake()
        {
            CommitClocks();
            solarPlaying = animationPlaying = false;
            try
            {
                using (var capture = new CloudSkyPreviewRenderer())
                {
                    int atmosphereSamples = profile.EffectiveAtmosphereSamples;
                    Material snapshot = capture.Update(profile, false, observationPosition, atmosphereSamples);
                    var settings = new CloudSkyBakeSettings
                    {
                        FaceSize = faceSize,
                        ViewSamples = bakeViewSamples,
                        SunSamples = bakeSunSamples,
                        ObservationPosition = observationPosition,
                        AtmosphereSamples = atmosphereSamples,
                        ProfilePath = AssetDatabase.GetAssetPath(profile),
                        ConfigurationJson = EditorJsonUtility.ToJson(profile),
                        Lighting = CloudSkyLightingSnapshot.FromProfile(profile)
                    };
                    CloudSkyBakeResult result = CloudSkyCubemapBaker.Bake(snapshot, settings, outputFolder, outputName);
                    if (!result.Cancelled)
                    {
                        lastOutput = result.Folder;
                        EditorGUIUtility.PingObject(result.Material);
                        error = null;
                    }
                }
            }
            catch (Exception exception) { error = exception.Message; Debug.LogException(exception); }
            finally { needsRefresh = true; }
        }

        private void ApplyBaked()
        {
            try
            {
                CommitClocks();
                solarPlaying = animationPlaying = false;
                StopPreview();
                Material material = AssetDatabase.LoadAssetAtPath<Material>(lastOutput + "/Sky.mat");
                if (material == null)
                    throw new InvalidOperationException(CloudSkyLoc.Tr("找不到烘焙成品材质。", "ベイク済みマテリアルが見つかりません。", "Baked sky material not found."));
                CloudSkyLightingSnapshot lighting = JsonUtility.FromJson<CloudSkyLightingSnapshot>(
                    File.ReadAllText(lastOutput + "/Lighting.json"));
                if (RenderSettings.sun != null)
                    Undo.RecordObjects(new Object[] { RenderSettings.sun, RenderSettings.sun.transform }, "Apply Baked Sky Light");
                lighting.Apply(RenderSettings.sun);
                RenderSettings.skybox = material;
                RenderSettings.customReflectionTexture = material.GetTexture("_Tex");
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                SceneView.RepaintAll();
            }
            catch (Exception exception) { error = exception.Message; }
        }

        private void RefreshEnvironment()
        {
            Cubemap cubemap = string.IsNullOrEmpty(lastOutput) ? null
                : AssetDatabase.LoadAssetAtPath<Cubemap>(lastOutput + "/SkyHDR.asset");
            if (cubemap == null)
            {
                error = CloudSkyLoc.Tr("请先烘焙 HDR 天空盒，再应用环境反射。",
                    "先にHDRスカイボックスをベイクしてください。",
                    "Bake an HDR sky cubemap first before applying reflection.");
                return;
            }
            RenderSettings.customReflectionTexture = cubemap;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            if (previewEnabled && original != null)
            {
                original.CustomReflection = cubemap;
                original.DefaultReflectionMode = DefaultReflectionMode.Custom;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            error = null;
            SceneView.RepaintAll();
        }

        private void OnUndoRedo()
        {
            if (serializedProfile != null)
                serializedProfile.Update();
            if (profile != null && profile.UdsCloudAssets != null
                && profile.UdsCloudAssets.ProfileData != null && profile.UdsCloudAssets.Profile != null)
                profile.UdsCloudAssets.ProfileData.BakeToTexture(profile.UdsCloudAssets.Profile, 64, 256);
            TrackSerializedClocks();
            RememberPlayback();
            needsRefresh = true;
            Repaint();
        }
    }
}
