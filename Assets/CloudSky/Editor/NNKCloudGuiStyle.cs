using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    public enum CloudSkyLanguage
    {
        ZhCN = 0,
        JaJP = 1,
        EnUS = 2
    }

    internal static class CloudSkyLoc
    {
        private const string PrefKey = "CloudSky.Studio.Language";
        private static int s_cachedLang = -1;

        public static CloudSkyLanguage Language
        {
            get
            {
                if (s_cachedLang < 0)
                    s_cachedLang = Mathf.Clamp(EditorPrefs.GetInt(PrefKey, 0), 0, 2);
                return (CloudSkyLanguage)s_cachedLang;
            }
            set
            {
                int next = Mathf.Clamp((int)value, 0, 2);
                if (s_cachedLang == next)
                    return;
                s_cachedLang = next;
                EditorPrefs.SetInt(PrefKey, next);
            }
        }

        public static readonly string[] LanguageShortLabels = { "中", "日", "EN" };

        public static string Tr(string zh, string ja, string en)
        {
            switch (Language)
            {
                case CloudSkyLanguage.JaJP:
                    return string.IsNullOrEmpty(ja) ? zh : ja;
                case CloudSkyLanguage.EnUS:
                    return string.IsNullOrEmpty(en) ? zh : en;
                default:
                    return zh;
            }
        }

        public static GUIContent Content(string zh, string ja, string en,
            string tipZh = null, string tipJa = null, string tipEn = null)
        {
            string label = Tr(zh, ja, en);
            string tip = tipZh == null ? string.Empty : Tr(tipZh, tipJa, tipEn);
            return string.IsNullOrEmpty(tip) ? new GUIContent(label) : new GUIContent(label, tip);
        }

        public static readonly NnkWeatherPreset[] CorePresets =
        {
            NnkWeatherPreset.ClearSky,
            NnkWeatherPreset.PartlyCloudy,
            NnkWeatherPreset.CrimsonAfterglow,
            NnkWeatherPreset.ClearBlueHour,
            NnkWeatherPreset.ThunderstormDownpour,
            NnkWeatherPreset.WinterSnowfall
        };

        public static string CorePresetTitle(int index)
        {
            switch (index)
            {
                case 0: return Tr("晴朗蓝天", "快晴", "Clear Sky");
                case 1: return Tr("晴空积云", "晴天積雲", "Cumulus");
                case 2: return Tr("绯红晚霞", "夕焼け", "Afterglow");
                case 3: return Tr("清澈蓝调", "ブルーアワー", "Blue Hour");
                case 4: return Tr("阴雨雷暴", "雨雲・雷雨", "Rain Storm");
                case 5: return Tr("寒冬雪云", "雪雲・冬空", "Snowy Sky");
                default: return Tr("自定义", "カスタム", "Custom");
            }
        }

        public static string CorePresetSubtitle(int index)
        {
            switch (index)
            {
                case 0: return Tr("纯净光谱晴空", "澄んだ青空", "Pure spectral sky");
                case 1: return Tr("经典立体云海", "立体的な夏雲", "3D cumulus sea");
                case 2: return Tr("落日余晖火烧云", "茜色の残照", "Crimson sunset");
                case 3: return Tr("宝蓝暮色与微星", "群青の薄明", "Cobalt twilight");
                case 4: return Tr("乌云闪电与雨幡", "稲妻と遠景雨筋", "Storm & virga");
                case 5: return Tr("铅灰雪云与寒霭", "鉛色の冬雲", "Winter overcast");
                default: return string.Empty;
            }
        }

        public static string[] FilterTabLabels() => new[]
        {
            Tr("全部", "すべて", "All"),
            Tr("三维云层", "3D雲層", "3D Clouds"),
            Tr("大气与雾", "大気と霧", "Atmosphere"),
            Tr("日月星夜", "太陽・月・星", "Celestial"),
            Tr("天象雷电", "気象・光学", "Weather"),
            Tr("发布与工坊", "公開・工房", "Publish & Lab")
        };

        public static string[] ModePillLabels() => new[]
        {
            Tr("常用", "基本", "Basic"),
            Tr("专家", "詳細", "Expert")
        };

        public static string[] MainCloudModeLabels() => new[]
        {
            Tr("标准立体积云", "標準立体積雲", "Standard Cumulus"),
            Tr("多层气团云", "多層気団雲", "Layered Air-Mass"),
            Tr("复合双层云系", "複合クラウド", "Composite Cloud")
        };

        public static string[] HighCloudLabels() => new[]
        {
            Tr("卷云", "巻雲", "Cirrus"),
            Tr("高积云", "高積雲", "Altocumulus"),
            Tr("高层云", "高層雲", "Altostratus"),
            Tr("夜光云", "夜光雲", "Noctilucent")
        };

        public static string[] PreviewQualityLabels() => new[]
        {
            Tr("流畅", "軽量", "Fast"),
            Tr("均衡", "標準", "Balanced"),
            Tr("精细", "高精細", "High"),
            Tr("跟随配置", "設定準拠", "Profile"),
            Tr("自定义", "カスタム", "Custom")
        };

        public static string[] SunModeLabels() => new[]
        {
            Tr("手动太阳角度", "手動太陽角度", "Manual Angles"),
            Tr("24h 太阳时钟", "24h 太陽時計", "Solar Clock"),
            Tr("24h 统一日月时钟", "24h 太陽・月連動", "Unified 24h Clock"),
            Tr("真实天文经纬度", "天文・経緯度", "Astronomical")
        };

        public static string[] GalaxyModeLabels() => new[]
        {
            Tr("经典全景银河", "標準パノラマ銀河", "Classic Panorama"),
            Tr("NASA 无星斑纯净银河 (HDR)", "NASA 高精細HDR銀河", "NASA Clean HDR")
        };

        public static string[] PublishSubTabLabels() => new[]
        {
            Tr("VRChat 发布与 HDR 烘焙", "VRChat公開・HDRベイク", "VRChat Publish & Bake"),
            Tr("3D 噪声烘焙工坊", "3Dノイズ生成工房", "3D Noise Baker"),
            Tr("云层剖面曲线", "雲断面カーブ", "Profile Curves"),
            Tr("俯视手绘云图", "手描き雲マップ", "Cloud Painter")
        };

        public static string ResultTextOrRaw(string raw) => raw ?? string.Empty;

        public static string[] DebugViewLabels() => new[]
        {
            Tr("0 正常渲染", "0 通常描画", "0 Final Render"),
            Tr("1 云体不透明度", "1 雲不透明度", "1 Cloud Opacity"),
            Tr("2 步进热力图", "2 ステップ負荷", "2 Step Heatmap"),
            Tr("3 高空薄云遮罩", "3 高層雲マスク", "3 High Cloud Mask"),
            Tr("4 纵向轮廓 R", "4 輪郭 R", "4 Profile R"),
            Tr("5 高度场 G", "5 高度 G", "5 Height G"),
            Tr("6 局地密度 B", "6 密度 B", "6 Density B"),
            Tr("7 砧状云独立视图", "7 かなとこ雲単体", "7 Anvil Isolated")
        };
    }

    /// <summary>
    /// CloudSky Studio 圆角深色极简设计系统（兼容 Unity Dark / Light 皮肤）：
    /// 采用硬件抗锯齿圆角矩形（8px 卡片圆角、1px 微边框、胶囊切换器、程序化天气缩略图与 24h 日月轨迹曲线）。
    /// </summary>
    internal static class NNKCloudGuiStyle
    {
        // --- 柔和现代工作室色板 ---
        public static readonly Color AccentPrimary = new Color(0.231f, 0.510f, 0.965f, 1f); // #3B82F6 工作室主蓝
        public static readonly Color AccentSky     = new Color(0.275f, 0.580f, 0.945f, 1f); // 晴空蓝
        public static readonly Color AccentGold    = new Color(0.945f, 0.655f, 0.235f, 1f); // 晨昏暖金
        public static readonly Color AccentStorm   = new Color(0.545f, 0.460f, 0.925f, 1f); // 天象靛紫
        public static readonly Color AccentNight   = new Color(0.380f, 0.545f, 0.945f, 1f); // 夜空星蓝
        public static readonly Color AccentEmerald = new Color(0.145f, 0.635f, 0.435f, 1f); // 就绪翠绿
        public static readonly Color AccentTeal    = new Color(0.180f, 0.680f, 0.660f, 1f); // 工坊青绿
        public static readonly Color AccentWarn    = new Color(0.920f, 0.540f, 0.220f, 1f); // 提醒琥珀

        private static bool IsDark => EditorGUIUtility.isProSkin;

        public static Color CanvasBg     => IsDark ? new Color(0.110f, 0.118f, 0.133f, 1f) : new Color(0.910f, 0.922f, 0.941f, 1f); // #1C1E22
        public static Color BannerBg     => IsDark ? new Color(0.125f, 0.135f, 0.155f, 1f) : new Color(0.875f, 0.892f, 0.920f, 1f);
        public static Color BannerBorder => IsDark ? new Color(0.205f, 0.225f, 0.260f, 1f) : new Color(0.740f, 0.768f, 0.812f, 1f);
        public static Color CardBg       => IsDark ? new Color(0.145f, 0.157f, 0.180f, 1f) : new Color(0.965f, 0.972f, 0.982f, 1f); // #25282E
        public static Color CardSubBg    => IsDark ? new Color(0.118f, 0.129f, 0.151f, 1f) : new Color(0.890f, 0.904f, 0.926f, 1f); // #1E2127
        public static Color CardBorder   => IsDark ? new Color(0.212f, 0.231f, 0.267f, 1f) : new Color(0.780f, 0.804f, 0.840f, 1f); // #363B44
        public static Color TextPrimary  => IsDark ? new Color(0.925f, 0.941f, 0.965f, 1f) : new Color(0.110f, 0.135f, 0.180f, 1f);
        public static Color TextMuted    => IsDark ? new Color(0.585f, 0.635f, 0.705f, 1f) : new Color(0.360f, 0.405f, 0.475f, 1f);
        public static Color TabActiveBg  => IsDark ? new Color(0.196f, 0.435f, 0.835f, 1f) : new Color(0.231f, 0.510f, 0.965f, 1f);
        public static Color TabIdleBg    => IsDark ? new Color(0.135f, 0.148f, 0.172f, 1f) : new Color(0.875f, 0.892f, 0.918f, 1f);
        public static Color ChipBg       => IsDark ? new Color(0.188f, 0.206f, 0.238f, 1f) : new Color(0.855f, 0.878f, 0.914f, 1f);
        public static Color ChipHoverBg  => IsDark ? new Color(0.235f, 0.258f, 0.298f, 1f) : new Color(0.805f, 0.838f, 0.890f, 1f);

        private static readonly Dictionary<Color32, Texture2D> SolidTexCache = new Dictionary<Color32, Texture2D>();
        private static readonly Texture2D[] PresetThumbCache = new Texture2D[6];

        private static GUIStyle s_bannerTitle;
        private static GUIStyle s_bannerSub;
        private static GUIStyle s_badgeLabel;
        private static GUIStyle s_cardTitle;
        private static GUIStyle s_subHeader;
        private static GUIStyle s_mutedMini;
        private static GUIStyle s_pillLabel;
        private static GUIStyle s_pillLabelActive;
        private static GUIStyle s_presetCardTitle;
        private static GUIStyle s_presetCardSub;
        private static GUIStyle s_primaryBtnLabel;
        private static GUIStyle s_secondaryBtnLabel;
        private static GUIStyle s_searchFieldStyle;
        private static GUIStyle s_searchPlaceholder;
        private static GUIStyle s_telemetryText;
        private static GUIStyle s_cloudIconStyle;
        private static GUIStyle s_resetIconStyle;
        private static bool s_cachedSkin;

        private static void EnsureStyles()
        {
            if (s_bannerTitle != null && s_pillLabel != null && s_cachedSkin == IsDark)
                return;
            s_cachedSkin = IsDark;

            s_bannerTitle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                richText = true,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_bannerTitle.normal.textColor = TextPrimary;

            s_bannerSub = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                richText = true,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_bannerSub.normal.textColor = TextMuted;

            s_badgeLabel = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(7, 7, 2, 2),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_badgeLabel.normal.textColor = Color.white;

            s_cardTitle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                richText = true,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(2, 2, 1, 1),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_cardTitle.normal.textColor = TextPrimary;

            s_subHeader = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                richText = true,
                padding = new RectOffset(0, 0, 4, 2)
            };
            s_subHeader.normal.textColor = IsDark ? new Color(0.74f, 0.84f, 0.96f, 1f) : new Color(0.16f, 0.36f, 0.62f, 1f);

            s_mutedMini = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                wordWrap = true,
                richText = true
            };
            s_mutedMini.normal.textColor = TextMuted;

            s_pillLabel = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(6, 6, 2, 2)
            };
            s_pillLabel.normal.textColor = TextMuted;

            s_pillLabelActive = new GUIStyle(s_pillLabel)
            {
                fontStyle = FontStyle.Bold
            };
            s_pillLabelActive.normal.textColor = Color.white;

            s_presetCardTitle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
            s_presetCardTitle.normal.textColor = TextPrimary;

            s_presetCardSub = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
            s_presetCardSub.normal.textColor = TextMuted;

            s_primaryBtnLabel = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 2, 2)
            };
            s_primaryBtnLabel.normal.textColor = Color.white;

            s_secondaryBtnLabel = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(6, 6, 2, 2)
            };
            s_secondaryBtnLabel.normal.textColor = TextPrimary;

            s_searchFieldStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(22, 18, 2, 2)
            };
            s_searchFieldStyle.normal.textColor = TextPrimary;
            s_searchFieldStyle.focused.textColor = TextPrimary;

            s_searchPlaceholder = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(22, 6, 2, 2)
            };
            s_searchPlaceholder.normal.textColor = TextMuted;

            s_telemetryText = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                richText = true,
                alignment = TextAnchor.MiddleLeft
            };
            s_telemetryText.normal.textColor = TextMuted;

            s_cloudIconStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 14,
                normal = { textColor = Color.white }
            };

            s_resetIconStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                normal = { textColor = TextMuted }
            };
        }

        public static Texture2D GetSolidTex(Color color)
        {
            Color32 key = color;
            if (SolidTexCache.TryGetValue(key, out Texture2D existing) && existing != null)
                return existing;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, color);
            tex.Apply(false, false);
            SolidTexCache[key] = tex;
            return tex;
        }

        // =====================================================================
        // 硬件抗锯齿圆角绘制核心 (Unity 2022.3 SDF Rounded Rect)
        // =====================================================================
        public static void DrawRoundedRect(Rect rect, Color fill, float radius = 8f)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
                return;
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                fill, Vector4.zero, new Vector4(r, r, r, r));
        }

        public static void DrawRoundedRect(Rect rect, Color fill, Vector4 cornerRadii)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
                return;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                fill, Vector4.zero, cornerRadii);
        }

        public static void DrawRoundedBorder(Rect rect, Color border, float radius = 8f, float borderWidth = 1f)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
                return;
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                border, new Vector4(borderWidth, borderWidth, borderWidth, borderWidth), new Vector4(r, r, r, r));
        }

        public static void DrawRoundedBox(Rect rect, Color fill, Color border, float radius = 8f, float borderWidth = 1f)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
                return;
            DrawRoundedRect(rect, fill, radius);
            if (border.a > 0.001f && borderWidth > 0f)
                DrawRoundedBorder(rect, border, radius, borderWidth);
        }

        public static void DrawCanvasBackground(Rect windowRect)
        {
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(windowRect, CanvasBg);
        }

        // =====================================================================
        // 工作室顶栏：品牌图标 + 实时状态胶囊 + 圆角搜索框 + [中|日|EN] 语言胶囊
        // =====================================================================
        public static void DrawStudioTopBar(
            string title,
            bool previewActive,
            string statusText,
            Color statusColor,
            Action onTogglePreview,
            ref string searchQuery,
            bool showSearch = true)
        {
            EnsureStyles();
            Rect bar = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(bar, BannerBg);
                EditorGUI.DrawRect(new Rect(bar.x, bar.yMax - 1f, bar.width, 1f), BannerBorder);
            }

            GUILayout.Space(7f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(10f);

                // 圆角云朵徽标
                Rect iconRect = GUILayoutUtility.GetRect(24f, 24f, GUILayout.Width(24f), GUILayout.Height(24f));
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRoundedRect(iconRect, AccentPrimary, 6f);
                    GUI.Label(iconRect, "☁", s_cloudIconStyle);
                }

                GUILayout.Space(7f);
                GUILayout.Label(title, s_bannerTitle, GUILayout.Height(24f), GUILayout.ExpandWidth(false));

                if (!string.IsNullOrEmpty(statusText))
                {
                    GUILayout.Space(8f);
                    Vector2 pillSize = s_badgeLabel.CalcSize(new GUIContent(statusText));
                    Rect pillRect = GUILayoutUtility.GetRect(pillSize.x + 12f, 20f,
                        GUILayout.Width(pillSize.x + 12f), GUILayout.Height(20f));
                    pillRect.y += 2f;
                    bool hover = pillRect.Contains(Event.current.mousePosition);
                    if (onTogglePreview != null)
                        EditorGUIUtility.AddCursorRect(pillRect, MouseCursor.Link);
                    if (Event.current.type == EventType.Repaint)
                    {
                        Color bg = previewActive
                            ? new Color(statusColor.r, statusColor.g, statusColor.b, hover ? 0.95f : 0.82f)
                            : (hover ? ChipHoverBg : ChipBg);
                        DrawRoundedBox(pillRect, bg, previewActive ? Color.clear : CardBorder, 10f, 1f);
                        GUI.Label(pillRect, statusText, s_badgeLabel);
                    }
                    if (onTogglePreview != null && Event.current.type == EventType.MouseDown
                        && Event.current.button == 0 && pillRect.Contains(Event.current.mousePosition))
                    {
                        onTogglePreview.Invoke();
                        Event.current.Use();
                    }
                }

                GUILayout.FlexibleSpace();

                // 圆角搜索框
                if (showSearch && EditorGUIUtility.currentViewWidth >= 500f)
                {
                    float searchW = Mathf.Clamp(EditorGUIUtility.currentViewWidth * 0.24f, 128f, 210f);
                    Rect sRect = GUILayoutUtility.GetRect(searchW, 22f, GUILayout.Width(searchW), GUILayout.Height(22f));
                    sRect.y += 1f;
                    DrawRoundedSearchBox(sRect, ref searchQuery);
                    GUILayout.Space(6f);
                }

                // [ 中 | 日 | EN ] 语言切换胶囊
                DrawLanguageSwitcher();
                GUILayout.Space(10f);
            }
            GUILayout.Space(7f);
            EditorGUILayout.EndVertical();
        }

        public static void DrawRoundedSearchBox(Rect rect, ref string query)
        {
            EnsureStyles();
            bool hasFocus = GUI.GetNameOfFocusedControl() == "CloudSkySearchField";
            if (Event.current.type == EventType.Repaint)
            {
                DrawRoundedBox(rect, CardSubBg, hasFocus ? AccentPrimary : CardBorder, 11f, 1f);
                Rect iconR = new Rect(rect.x + 6f, rect.y + 3f, 14f, 16f);
                Texture searchIcon = EditorGUIUtility.IconContent("Search Icon")?.image;
                if (searchIcon != null)
                    GUI.DrawTexture(iconR, searchIcon, ScaleMode.ScaleToFit, true, 0f, TextMuted, 0f, 0f);
            }

            Rect clearRect = new Rect(rect.xMax - 18f, rect.y + 2f, 16f, 18f);
            if (!string.IsNullOrEmpty(query))
            {
                EditorGUIUtility.AddCursorRect(clearRect, MouseCursor.Link);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && clearRect.Contains(Event.current.mousePosition))
                {
                    query = string.Empty;
                    GUI.FocusControl(null);
                    GUI.changed = true;
                    Event.current.Use();
                }
            }

            GUI.SetNextControlName("CloudSkySearchField");
            string next = GUI.TextField(rect, query ?? string.Empty, s_searchFieldStyle);
            if (next != (query ?? string.Empty))
                query = next;

            if (Event.current.type == EventType.Repaint)
            {
                if (string.IsNullOrEmpty(query) && !hasFocus)
                {
                    GUI.Label(rect, CloudSkyLoc.Tr("搜索参数...", "パラメータ検索...", "Search..."), s_searchPlaceholder);
                }
                else if (!string.IsNullOrEmpty(query))
                {
                    GUI.Label(clearRect, "×", s_resetIconStyle);
                }
            }
        }

        public static void DrawLanguageSwitcher()
        {
            EnsureStyles();
            int cur = (int)CloudSkyLoc.Language;
            Rect outer = GUILayoutUtility.GetRect(78f, 22f, GUILayout.Width(78f), GUILayout.Height(22f));
            outer.y += 1f;
            if (Event.current.type == EventType.Repaint)
                DrawRoundedBox(outer, CardSubBg, CardBorder, 11f, 1f);

            float cellW = (outer.width - 4f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                Rect cell = new Rect(outer.x + 2f + i * cellW, outer.y + 2f, cellW, outer.height - 4f);
                bool active = i == cur;
                EditorGUIUtility.AddCursorRect(cell, MouseCursor.Link);
                if (Event.current.type == EventType.Repaint)
                {
                    if (active)
                        DrawRoundedRect(cell, AccentPrimary, 9f);
                    GUI.Label(cell, CloudSkyLoc.LanguageShortLabels[i], active ? s_pillLabelActive : s_pillLabel);
                }
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && cell.Contains(Event.current.mousePosition))
                {
                    CloudSkyLoc.Language = (CloudSkyLanguage)i;
                    GUI.changed = true;
                    Event.current.Use();
                }
            }
        }

        /// <summary>
        /// 兼容子窗口与材质面板的圆角品牌顶栏。
        /// </summary>
        public static void DrawBrandHeader(string subtitle, string statusText, Color statusColor, string versionTag = "Studio")
        {
            EnsureStyles();
            Rect rect = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, BannerBg);
                EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), BannerBorder);
            }

            GUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8f);
                Rect iconRect = GUILayoutUtility.GetRect(24f, 24f, GUILayout.Width(24f), GUILayout.Height(24f));
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRoundedRect(iconRect, AccentPrimary, 6f);
                    GUI.Label(iconRect, "☁", s_cloudIconStyle);
                }

                GUILayout.Space(6f);
                using (new EditorGUILayout.VerticalScope())
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label("CloudSky", s_bannerTitle, GUILayout.ExpandWidth(false));
                        if (!string.IsNullOrEmpty(versionTag))
                        {
                            GUILayout.Space(5f);
                            DrawPill(versionTag, new Color(AccentPrimary.r, AccentPrimary.g, AccentPrimary.b, 0.85f));
                        }
                    }
                    if (!string.IsNullOrEmpty(subtitle))
                        GUILayout.Label(subtitle, s_bannerSub);
                }

                GUILayout.FlexibleSpace();
                if (!string.IsNullOrEmpty(statusText))
                {
                    using (new EditorGUILayout.VerticalScope())
                    {
                        GUILayout.Space(3f);
                        DrawPill(statusText, statusColor);
                    }
                    GUILayout.Space(6f);
                }
                DrawLanguageSwitcher();
                GUILayout.Space(8f);
            }
            GUILayout.Space(6f);
            EditorGUILayout.EndVertical();
            GUILayout.Space(4f);
        }

        public static void DrawPill(string text, Color bgColor)
        {
            EnsureStyles();
            GUIContent content = new GUIContent(text);
            Vector2 size = s_badgeLabel.CalcSize(content);
            Rect r = GUILayoutUtility.GetRect(size.x + 8f, 18f, GUILayout.Width(size.x + 8f), GUILayout.Height(18f));
            if (Event.current.type == EventType.Repaint)
            {
                DrawRoundedRect(r, bgColor, 9f);
                GUI.Label(r, content, s_badgeLabel);
            }
        }

        // =====================================================================
        // 圆角分段胶囊导航栏 & [常用|专家] 模式胶囊
        // =====================================================================
        public static int DrawSegmentedPills(int current, string[] labels, float height = 26f, float fixedWidth = 0f)
        {
            EnsureStyles();
            int next = current;
            Rect outer = fixedWidth > 0f
                ? GUILayoutUtility.GetRect(fixedWidth, height, GUILayout.Width(fixedWidth), GUILayout.Height(height))
                : GUILayoutUtility.GetRect(100f, height, GUILayout.ExpandWidth(true), GUILayout.Height(height));

            if (Event.current.type == EventType.Repaint)
                DrawRoundedBox(outer, CardSubBg, CardBorder, 7f, 1f);

            int count = Mathf.Max(1, labels.Length);
            float innerW = Mathf.Max(1f, outer.width - 6f);
            float itemW = innerW / count;
            for (int i = 0; i < count; i++)
            {
                Rect cell = new Rect(outer.x + 3f + i * itemW, outer.y + 3f, itemW, outer.height - 6f);
                bool active = i == current;
                bool hover = cell.Contains(Event.current.mousePosition);
                EditorGUIUtility.AddCursorRect(cell, MouseCursor.Link);
                if (Event.current.type == EventType.Repaint)
                {
                    if (active)
                        DrawRoundedRect(cell, TabActiveBg, 5f);
                    else if (hover)
                        DrawRoundedRect(cell, ChipHoverBg, 5f);
                    GUI.Label(cell, labels[i], active ? s_pillLabelActive : s_pillLabel);
                }
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && cell.Contains(Event.current.mousePosition))
                {
                    next = i;
                    GUI.changed = true;
                    Event.current.Use();
                }
            }
            return next;
        }

        public static int DrawTabBar(int current, string[] labels, Color[] accents = null)
        {
            int next = DrawSegmentedPills(current, labels, 27f);
            GUILayout.Space(4f);
            return next;
        }

        // =====================================================================
        // 6 套核心天气视觉预设卡片 (晴 / 云 / 晚霞 / 蓝调 / 雨 / 雪)
        // =====================================================================
        public static bool DrawPresetCard(Rect rect, int presetIndex, string title, string subtitle, bool selected)
        {
            EnsureStyles();
            bool hover = rect.Contains(Event.current.mousePosition);
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);

            if (Event.current.type == EventType.Repaint)
            {
                Color bg = selected
                    ? (IsDark ? new Color(0.175f, 0.215f, 0.285f, 1f) : new Color(0.88f, 0.93f, 1.0f, 1f))
                    : (hover ? ChipHoverBg : CardBg);
                Color border = selected ? AccentPrimary : (hover ? new Color(0.32f, 0.36f, 0.43f, 1f) : CardBorder);
                DrawRoundedBox(rect, bg, border, 7f, selected ? 1.8f : 1f);

                float thumbH = Mathf.Clamp(rect.height - 22f, 22f, 44f);
                Rect thumbRect = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, thumbH);
                Texture2D thumb = GetPresetThumbnail(presetIndex);
                if (thumb != null)
                {
                    GUI.DrawTexture(thumbRect, thumb, ScaleMode.ScaleAndCrop, true, 0f,
                        Color.white, Vector4.zero, new Vector4(5f, 5f, 2f, 2f));
                }

                Rect labelRow = new Rect(rect.x + 6f, thumbRect.yMax + 2f, rect.width - 12f, 17f);
                if (selected)
                {
                    Rect dot = new Rect(labelRow.x, labelRow.y + 5f, 6f, 6f);
                    DrawRoundedRect(dot, AccentPrimary, 3f);
                    labelRow.x += 9f;
                    labelRow.width -= 9f;
                }
                GUI.Label(labelRow, new GUIContent(title, subtitle), s_presetCardTitle);
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && rect.Contains(Event.current.mousePosition))
            {
                GUI.changed = true;
                Event.current.Use();
                return true;
            }
            return false;
        }

        public static Texture2D GetPresetThumbnail(int index)
        {
            int idx = Mathf.Clamp(index, 0, 5);
            if (PresetThumbCache[idx] != null)
                return PresetThumbCache[idx];

            const int w = 96;
            const int h = 44;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 bottom -> 1 top
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    Color col = EvaluatePresetThumbPixel(idx, u, v);
                    // 底部压一层柔和地面剪影线增加天空景深感
                    if (v < 0.08f)
                        col = Color.Lerp(new Color(0.06f, 0.07f, 0.09f, 1f), col, v / 0.08f);
                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            PresetThumbCache[idx] = tex;
            return tex;
        }

        private static Color EvaluatePresetThumbPixel(int idx, float u, float v)
        {
            float n1 = Mathf.PerlinNoise(u * 4.2f + idx * 3.1f, v * 3.6f + 1.7f);
            float n2 = Mathf.PerlinNoise(u * 9.5f + 5.2f, v * 7.8f + idx * 2.3f);
            float fbm = n1 * 0.68f + n2 * 0.32f;

            switch (idx)
            {
                case 0: // 晴朗蓝天 Clear Sky
                {
                    Color sky = Color.Lerp(new Color(0.56f, 0.80f, 0.98f), new Color(0.14f, 0.42f, 0.82f), Mathf.Pow(v, 0.72f));
                    float sunDist = Vector2.Distance(new Vector2(u, v), new Vector2(0.76f, 0.66f));
                    float sunGlow = Mathf.Exp(-sunDist * 7.5f) * 0.42f + Mathf.SmoothStep(0.08f, 0.02f, sunDist) * 0.65f;
                    return sky + new Color(1.0f, 0.95f, 0.82f) * sunGlow;
                }
                case 1: // 晴空积云 Cumulus
                {
                    Color sky = Color.Lerp(new Color(0.54f, 0.78f, 0.97f), new Color(0.17f, 0.46f, 0.85f), Mathf.Pow(v, 0.75f));
                    float dome = Mathf.Sin(u * Mathf.PI) * 0.18f;
                    float heightMask = 1f - Mathf.Abs(v - (0.38f + dome * 0.5f)) * 2.5f;
                    float cloud = Mathf.SmoothStep(0.42f, 0.68f, fbm * 0.85f + heightMask * 0.48f);
                    Color cloudCol = Color.Lerp(new Color(0.56f, 0.68f, 0.84f), new Color(0.99f, 0.99f, 1.00f),
                        Mathf.Clamp01((v - 0.25f) * 2.4f + n2 * 0.25f));
                    return Color.Lerp(sky, cloudCol, cloud);
                }
                case 2: // 绯红晚霞 Afterglow
                {
                    Color zenith = new Color(0.11f, 0.18f, 0.38f);
                    Color mid = new Color(0.68f, 0.25f, 0.30f);
                    Color horiz = new Color(0.98f, 0.56f, 0.20f);
                    Color sky = v < 0.42f ? Color.Lerp(horiz, mid, v / 0.42f) : Color.Lerp(mid, zenith, (v - 0.42f) / 0.58f);
                    float sunGlow = Mathf.Exp(-Vector2.Distance(new Vector2(u, v), new Vector2(0.52f, 0.14f)) * 5.2f) * 0.45f;
                    sky += new Color(1.0f, 0.65f, 0.22f) * sunGlow;
                    // 高空微弱暖霞卷云丝 + 低空暗紫红积云剪影
                    float cirrus = Mathf.SmoothStep(0.62f, 0.82f, Mathf.PerlinNoise(u * 6.5f + v * 2.2f, v * 9.0f)) * Mathf.SmoothStep(0.45f, 0.85f, v) * 0.32f;
                    sky = Color.Lerp(sky, new Color(0.98f, 0.68f, 0.48f), cirrus);
                    float lowCloud = Mathf.SmoothStep(0.48f, 0.70f, fbm + (1f - Mathf.Abs(v - 0.28f) * 4.2f) * 0.35f);
                    Color lowCol = Color.Lerp(new Color(0.18f, 0.11f, 0.16f), new Color(0.88f, 0.42f, 0.22f), Mathf.Clamp01((0.30f - v) * 3.5f));
                    return Color.Lerp(sky, lowCol, lowCloud * 0.88f);
                }
                case 3: // 清澈蓝调 Blue Hour
                {
                    Color horiz = new Color(0.32f, 0.66f, 0.92f);
                    Color mid = new Color(0.10f, 0.28f, 0.62f);
                    Color zenith = new Color(0.05f, 0.12f, 0.32f);
                    Color sky = v < 0.38f ? Color.Lerp(horiz, mid, v / 0.38f) : Color.Lerp(mid, zenith, (v - 0.38f) / 0.62f);
                    float wisp = Mathf.SmoothStep(0.56f, 0.78f, fbm) * Mathf.SmoothStep(0.55f, 0.18f, v) * 0.45f;
                    sky = Color.Lerp(sky, new Color(0.42f, 0.74f, 0.96f), wisp);
                    float star = Mathf.SmoothStep(0.032f, 0.005f, Vector2.Distance(new Vector2(u, v), new Vector2(0.78f, 0.78f)));
                    return sky + new Color(0.85f, 0.93f, 1.0f) * (star * 0.75f);
                }
                case 4: // 阴雨雷暴 Rain Storm
                {
                    Color sky = Color.Lerp(new Color(0.24f, 0.28f, 0.35f), new Color(0.10f, 0.13f, 0.19f), v);
                    float storm = Mathf.SmoothStep(0.30f, 0.66f, fbm + (v > 0.35f ? 0.22f : 0f));
                    Color stormCol = Color.Lerp(new Color(0.11f, 0.14f, 0.20f), new Color(0.26f, 0.31f, 0.40f), n2);
                    Color col = Color.Lerp(sky, stormCol, storm);
                    // 闪电云内蓝白亮核 + 细电弧 + 斜雨幡
                    float flashDist = Vector2.Distance(new Vector2(u, v), new Vector2(0.60f, 0.52f));
                    col += new Color(0.52f, 0.70f, 1.0f) * (Mathf.Exp(-flashDist * 6.5f) * 0.62f);
                    float boltX = 0.60f + Mathf.Sin(v * 26f) * 0.022f - (0.55f - v) * 0.08f;
                    if (v > 0.12f && v < 0.56f && Mathf.Abs(u - boltX) < 0.014f)
                        col = Color.Lerp(col, new Color(0.85f, 0.93f, 1.0f), 0.85f);
                    float rainStreak = Mathf.PerlinNoise((u - v * 0.22f) * 28f, v * 4f);
                    if (v < 0.48f)
                        col = Color.Lerp(col, new Color(0.45f, 0.53f, 0.65f), Mathf.SmoothStep(0.62f, 0.85f, rainStreak) * 0.22f);
                    return col;
                }
                default: // 寒冬雪云 Snowy Sky
                {
                    Color sky = Color.Lerp(new Color(0.74f, 0.80f, 0.87f), new Color(0.42f, 0.49f, 0.59f), Mathf.Pow(v, 0.8f));
                    float snowCloud = Mathf.SmoothStep(0.36f, 0.72f, fbm + 0.12f);
                    Color cloudCol = Color.Lerp(new Color(0.48f, 0.55f, 0.65f), new Color(0.84f, 0.88f, 0.94f), n1);
                    Color col = Color.Lerp(sky, cloudCol, snowCloud * 0.78f);
                    float mist = Mathf.SmoothStep(0.36f, 0.05f, v) * 0.42f;
                    return Color.Lerp(col, new Color(0.84f, 0.88f, 0.93f), mist);
                }
            }
        }

        // =====================================================================
        // 圆角卡片容器（无花哨彩虹边条，采用 8px 柔和圆角 + 1px 微边框）
        // =====================================================================
        public static void BeginCard(string title, Color accent, string rightHint = null)
        {
            EnsureStyles();
            GUILayout.Space(4f);
            Rect outer = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint)
                DrawRoundedBox(outer, CardBg, CardBorder, 8f, 1f);

            GUILayout.Space(7f);
            if (!string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(rightHint))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(10f);
                    if (!string.IsNullOrEmpty(title))
                        GUILayout.Label(title, s_cardTitle);
                    if (!string.IsNullOrEmpty(rightHint))
                    {
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(rightHint, s_mutedMini, GUILayout.ExpandWidth(false));
                    }
                    GUILayout.Space(10f);
                }
                GUILayout.Space(3f);
                Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(new Rect(line.x + 10f, line.y, Mathf.Max(0f, line.width - 20f), 1f),
                        new Color(CardBorder.r, CardBorder.g, CardBorder.b, 0.65f));
                }
                GUILayout.Space(5f);
            }
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(10f);
            EditorGUILayout.BeginVertical();
        }

        public static void EndCard()
        {
            EditorGUILayout.EndVertical();
            GUILayout.Space(10f);
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(8f);
            EditorGUILayout.EndVertical();
        }

        public static bool BeginFoldoutCard(string title, Color accent, ref bool expanded, string rightHint = null)
        {
            EnsureStyles();
            GUILayout.Space(4f);
            Rect outer = EditorGUILayout.BeginVertical();
            if (Event.current.type == EventType.Repaint)
                DrawRoundedBox(outer, CardBg, CardBorder, 8f, 1f);

            bool wasExpanded = expanded;
            Rect headerRect = GUILayoutUtility.GetRect(100f, 28f, GUILayout.ExpandWidth(true));
            EditorGUIUtility.AddCursorRect(headerRect, MouseCursor.Link);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && headerRect.Contains(Event.current.mousePosition))
            {
                expanded = !expanded;
                GUI.changed = true;
                Event.current.Use();
            }
            if (Event.current.type == EventType.Repaint)
            {
                // 柔和圆点指示器 + 折叠箭头
                Rect dotRect = new Rect(headerRect.x + 10f, headerRect.y + 11f, 6f, 6f);
                DrawRoundedRect(dotRect, new Color(accent.r, accent.g, accent.b, wasExpanded ? 0.95f : 0.55f), 3f);
                string arrow = wasExpanded ? "▾ " : "▸ ";
                GUI.Label(new Rect(headerRect.x + 20f, headerRect.y + 5f, headerRect.width - 32f, 18f),
                    arrow + title, s_cardTitle);
                if (!string.IsNullOrEmpty(rightHint))
                {
                    Vector2 hintSize = s_mutedMini.CalcSize(new GUIContent(rightHint));
                    Rect chipR = new Rect(headerRect.xMax - hintSize.x - 18f, headerRect.y + 5f, hintSize.x + 8f, 18f);
                    DrawRoundedRect(chipR, CardSubBg, 5f);
                    GUI.Label(new Rect(chipR.x + 4f, chipR.y + 1f, hintSize.x + 2f, 16f), rightHint, s_mutedMini);
                }
            }

            if (!wasExpanded)
            {
                EditorGUILayout.EndVertical();
                return false;
            }

            Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(new Rect(line.x + 10f, line.y, Mathf.Max(0f, line.width - 20f), 1f),
                    new Color(CardBorder.r, CardBorder.g, CardBorder.b, 0.65f));
            }
            GUILayout.Space(5f);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(10f);
            EditorGUILayout.BeginVertical();
            return true;
        }

        public static void EndFoldoutCard()
        {
            EndCard();
        }

        public static void DrawSectionBanner(string label, Color accent)
        {
            EnsureStyles();
            GUILayout.Space(6f);
            Rect rect = GUILayoutUtility.GetRect(100f, 22f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                DrawRoundedRect(rect, CardSubBg, 5f);
                DrawRoundedRect(new Rect(rect.x + 6f, rect.y + 8f, 5f, 5f), accent, 2.5f);
                GUI.Label(new Rect(rect.x + 16f, rect.y + 2f, rect.width - 20f, rect.height - 4f), label, s_cardTitle);
            }
            GUILayout.Space(3f);
        }

        public static void DrawSubHeader(string text)
        {
            EnsureStyles();
            GUILayout.Space(4f);
            GUILayout.Label(text, s_subHeader);
        }

        public static void DrawMutedNote(string text)
        {
            EnsureStyles();
            GUILayout.Label(text, s_mutedMini);
        }

        public static void DrawTelemetryStrip(string leftInfo, string rightInfo = null)
        {
            EnsureStyles();
            Rect rect = EditorGUILayout.BeginHorizontal();
            if (Event.current.type == EventType.Repaint)
                DrawRoundedBox(rect, CardSubBg, CardBorder, 6f, 1f);
            GUILayout.Space(8f);
            GUILayout.Label(leftInfo, s_telemetryText, GUILayout.Height(20f));
            if (!string.IsNullOrEmpty(rightInfo))
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label(rightInfo, s_telemetryText, GUILayout.Height(20f));
            }
            GUILayout.Space(8f);
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(3f);
        }

        // =====================================================================
        // 圆角按钮、重置小按钮与芯片
        // =====================================================================
        public static bool DrawAccentButton(string label, Color bgColor, float height = 28f, float width = 0f)
        {
            EnsureStyles();
            GUIContent content = new GUIContent(label);
            Rect r = width > 0f
                ? GUILayoutUtility.GetRect(content, s_primaryBtnLabel, GUILayout.Height(height), GUILayout.Width(width))
                : GUILayoutUtility.GetRect(content, s_primaryBtnLabel, GUILayout.Height(height), GUILayout.ExpandWidth(true));
            bool hover = r.Contains(Event.current.mousePosition);
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (Event.current.type == EventType.Repaint)
            {
                Color fill = GUI.enabled
                    ? (hover ? Color.Lerp(bgColor, Color.white, 0.12f) : bgColor)
                    : new Color(bgColor.r * 0.45f, bgColor.g * 0.45f, bgColor.b * 0.45f, 0.55f);
                DrawRoundedRect(r, fill, 6f);
                GUI.Label(r, content, height >= 28f ? s_primaryBtnLabel : s_badgeLabel);
            }
            if (GUI.enabled && Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                GUI.changed = true;
                Event.current.Use();
                return true;
            }
            return false;
        }

        public static bool DrawSecondaryButton(GUIContent content, float height = 22f, float width = 0f)
        {
            EnsureStyles();
            Rect r = width > 0f
                ? GUILayoutUtility.GetRect(content, s_secondaryBtnLabel, GUILayout.Height(height), GUILayout.Width(width))
                : GUILayoutUtility.GetRect(content, s_secondaryBtnLabel, GUILayout.Height(height));
            bool hover = r.Contains(Event.current.mousePosition);
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (Event.current.type == EventType.Repaint)
            {
                DrawRoundedBox(r, hover && GUI.enabled ? ChipHoverBg : ChipBg, CardBorder, 5f, 1f);
                GUI.Label(r, content, s_secondaryBtnLabel);
            }
            if (GUI.enabled && Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                GUI.changed = true;
                Event.current.Use();
                return true;
            }
            return false;
        }

        public static bool DrawPresetChip(string label, bool selected = false)
        {
            EnsureStyles();
            GUIContent content = new GUIContent(label);
            Rect r = GUILayoutUtility.GetRect(content, s_pillLabel, GUILayout.Height(22f), GUILayout.ExpandWidth(true));
            bool hover = r.Contains(Event.current.mousePosition);
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (Event.current.type == EventType.Repaint)
            {
                Color bg = selected ? TabActiveBg : (hover ? ChipHoverBg : ChipBg);
                DrawRoundedBox(r, bg, selected ? AccentPrimary : CardBorder, 5f, 1f);
                GUI.Label(r, content, selected ? s_pillLabelActive : s_pillLabel);
            }
            if (GUI.enabled && Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                GUI.changed = true;
                Event.current.Use();
                return true;
            }
            return false;
        }

        public static bool DrawResetButton(string tooltip = null)
        {
            EnsureStyles();
            string tip = tooltip ?? CloudSkyLoc.Tr("恢复默认值", "初期値に戻す", "Reset to default");
            Rect r = GUILayoutUtility.GetRect(20f, 18f, GUILayout.Width(20f), GUILayout.Height(18f));
            bool hover = r.Contains(Event.current.mousePosition);
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (Event.current.type == EventType.Repaint)
            {
                if (hover)
                    DrawRoundedRect(r, ChipHoverBg, 4f);
                GUI.Label(r, new GUIContent("↺", tip), s_resetIconStyle);
            }
            if (GUI.enabled && Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                GUI.FocusControl(null);
                GUI.changed = true;
                Event.current.Use();
                return true;
            }
            return false;
        }

        // =====================================================================
        // 24h 日月仰角轨迹交互曲线组件 (Ref2 Celestial Curve)
        // =====================================================================
        public static bool DrawCelestialElevationGraph(CloudSkyProfile profile, float currentHours, out float nextHours)
        {
            EnsureStyles();
            nextHours = currentHours;
            if (profile == null)
                return false;

            Rect rect = GUILayoutUtility.GetRect(120f, 76f, GUILayout.ExpandWidth(true), GUILayout.Height(76f));
            Rect plot = new Rect(rect.x + 28f, rect.y + 8f, Mathf.Max(40f, rect.width - 36f), rect.height - 20f);

            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            Event ev = Event.current;
            bool scrubbed = false;
            if (profile.SunMode != CloudSkySunMode.Manual)
            {
                EditorGUIUtility.AddCursorRect(plot, MouseCursor.SlideArrow);
                if ((ev.type == EventType.MouseDown && plot.Contains(ev.mousePosition) && ev.button == 0)
                    || (ev.type == EventType.MouseDrag && GUIUtility.hotControl == controlId))
                {
                    if (ev.type == EventType.MouseDown)
                        GUIUtility.hotControl = controlId;
                    float t01 = Mathf.Clamp01((ev.mousePosition.x - plot.x) / Mathf.Max(1f, plot.width));
                    nextHours = t01 * 24f;
                    scrubbed = true;
                    GUI.changed = true;
                    ev.Use();
                }
                else if (ev.type == EventType.MouseUp && GUIUtility.hotControl == controlId)
                {
                    GUIUtility.hotControl = 0;
                    ev.Use();
                }
            }

            if (ev.type == EventType.Repaint)
            {
                DrawRoundedBox(rect, CardSubBg, CardBorder, 6f, 1f);

                float MapY(float elevDeg)
                {
                    float norm = Mathf.InverseLerp(-45f, 90f, Mathf.Clamp(elevDeg, -45f, 90f));
                    return Mathf.Lerp(plot.yMax, plot.y, norm);
                }

                // 0° 地平线与 -6° 民用暮光/蓝调带
                float yZero = MapY(0f);
                float yBlue = MapY(-8f);
                EditorGUI.DrawRect(new Rect(plot.x, yZero, plot.width, Mathf.Max(1f, yBlue - yZero)),
                    new Color(0.18f, 0.42f, 0.85f, 0.16f));
                EditorGUI.DrawRect(new Rect(plot.x, yZero, plot.width, 1f),
                    new Color(0.55f, 0.62f, 0.72f, 0.35f));

                GUI.Label(new Rect(rect.x + 4f, MapY(65f) - 7f, 24f, 14f), "+65°", s_presetCardSub);
                GUI.Label(new Rect(rect.x + 6f, yZero - 7f, 22f, 14f), " 0°", s_presetCardSub);
                GUI.Label(new Rect(plot.x, rect.yMax - 13f, 34f, 12f), "00:00", s_presetCardSub);
                GUI.Label(new Rect(plot.center.x - 14f, rect.yMax - 13f, 34f, 12f), "12:00", s_presetCardSub);
                GUI.Label(new Rect(plot.xMax - 28f, rect.yMax - 13f, 32f, 12f), "24:00", s_presetCardSub);

                const int samples = 49;
                Vector3[] sunPts = new Vector3[samples];
                Vector3[] moonPts = new Vector3[samples];
                float savedSolar = profile.SolarTimeHours;
                CloudSkySunMode savedMode = profile.SunMode;
                if (savedMode == CloudSkySunMode.Manual)
                    profile.SunMode = CloudSkySunMode.UnifiedClock;

                for (int i = 0; i < samples; i++)
                {
                    float h = (i / (float)(samples - 1)) * 24f;
                    profile.SolarTimeHours = h;
                    Vector3 sDir = profile.GetSunDirection();
                    Vector3 mDir = profile.GetMoonDirection();
                    float sDeg = Mathf.Asin(Mathf.Clamp(sDir.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float mDeg = Mathf.Asin(Mathf.Clamp(mDir.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float px = Mathf.Lerp(plot.x, plot.xMax, i / (float)(samples - 1));
                    sunPts[i] = new Vector3(px, MapY(sDeg), 0f);
                    moonPts[i] = new Vector3(px, MapY(mDeg), 0f);
                }
                profile.SolarTimeHours = savedSolar;
                profile.SunMode = savedMode;

                Color prevHandle = Handles.color;
                if (profile.MoonEnabled)
                {
                    Handles.color = new Color(0.45f, 0.68f, 0.98f, 0.65f);
                    Handles.DrawAAPolyLine(1.8f, moonPts);
                }
                Handles.color = new Color(0.96f, 0.68f, 0.22f, 0.95f);
                Handles.DrawAAPolyLine(2.2f, sunPts);
                Handles.color = prevHandle;

                // 当前时刻/仰角指示竖线与圆点
                if (profile.SunMode != CloudSkySunMode.Manual)
                {
                    float curX = Mathf.Lerp(plot.x, plot.xMax, Mathf.Repeat(currentHours, 24f) / 24f);
                    EditorGUI.DrawRect(new Rect(curX - 0.5f, plot.y, 1f, plot.height), new Color(1f, 1f, 1f, 0.35f));
                    Vector3 curSun = profile.GetSunDirection();
                    float curDeg = Mathf.Asin(Mathf.Clamp(curSun.y, -1f, 1f)) * Mathf.Rad2Deg;
                    DrawRoundedRect(new Rect(curX - 4f, MapY(curDeg) - 4f, 8f, 8f), AccentGold, 4f);
                }
                else
                {
                    Vector3 curSun = profile.GetSunDirection();
                    float curDeg = Mathf.Asin(Mathf.Clamp(curSun.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float yManual = MapY(curDeg);
                    EditorGUI.DrawRect(new Rect(plot.x, yManual, plot.width, 1f), new Color(0.96f, 0.68f, 0.22f, 0.45f));
                    DrawRoundedRect(new Rect(plot.center.x - 4f, yManual - 4f, 8f, 8f), AccentGold, 4f);
                }
            }

            return scrubbed;
        }
    }
}
