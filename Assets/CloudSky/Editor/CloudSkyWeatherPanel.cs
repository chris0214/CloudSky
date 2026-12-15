using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static CloudSky.Editor.CloudSkyLoc;
using static CloudSky.Editor.CloudSkyWeatherCheck;

namespace CloudSky.Editor
{
    internal sealed class CloudSkyWeatherPanel
    {
        bool expanded;
        CloudSkyWeatherSetup setup;
        string status;
        MessageType severity;

        static string State(bool installed, int count) => !installed
            ? Tr("未安装", "未導入", "Missing")
            : Tr("已安装 · 场景中 ", "導入済み · シーン内 ", "Installed · in scene ") + count;

        internal void Draw(bool preview)
        {
            using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            bool open = EditorGUILayout.Foldout(expanded,
                Tr("环境联动  ·  天空、雨雪、雨窗与水体", "環境連携  ·  空・雨雪・窓・水面", "Environment  ·  Sky, rain, snow, windows and water"), true);
            if (open && (!expanded || setup.Scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene() ||
                setup.Sky != RenderSettings.skybox)) Refresh();
            expanded = open;
            if (!expanded) return;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(Tr("当前天空", "現在の空", "Current sky"),
                    setup.Sky ? setup.Sky.name : "—", EditorStyles.boldLabel);
                if (GUILayout.Button(Tr("刷新", "更新", "Refresh"), GUILayout.Width(78))) Refresh();
            }
            EditorGUILayout.LabelField("CloudSky", State(true, IsFull(setup.Sky) ? 1 : 0));
            EditorGUILayout.LabelField("CloudSky Lite", State(setup.HasLite, IsLite(setup.Sky) ? 1 : 0));
            EditorGUILayout.LabelField(Tr("心雨", "心雨", "XinYu"), State(setup.HasRain, setup.Rain.Count));
            EditorGUILayout.LabelField(Tr("凛冬", "凛冬", "LinDong"), State(setup.HasSnow, setup.Snow.Count));
            EditorGUILayout.LabelField("Rain-Window", State(setup.HasGlass, setup.Materials.Values.Count(k => k == GlassKey)));
            EditorGUILayout.LabelField("VrcOceanShader", State(setup.HasWater, setup.Materials.Values.Count(k => k == WaterKey)));

            if (setup.RainRig) setup.AddRain = EditorGUILayout.ToggleLeft(
                Tr("添加心雨预制体", "心雨を追加", "Add XinYu prefab"), setup.AddRain);
            if (setup.SnowRig) setup.AddSnow = EditorGUILayout.ToggleLeft(
                Tr("添加凛冬预制体", "凛冬を追加", "Add LinDong prefab"), setup.AddSnow);
            EditorGUILayout.HelpBox(Tr(
                "雨雪将跟随当前天空，清空原绑定。勾选的共享材质会开启联动，其他场景也会受影响。取消勾选会保留原值。",
                "雨雪は個別指定を解除し、現在の空を追従します。選択した共有マテリアルは他シーンにも反映されます。未選択の項目は変更しません。",
                "Clear fixed sky links and follow the active sky. Enable selected shared materials across scenes. Unchecked items stay unchanged."), MessageType.Info);
            foreach (var pair in setup.Materials)
            {
                if (!pair.Key) continue;
                using var row = new EditorGUILayout.HorizontalScope();
                using var disabled = new EditorGUI.DisabledScope(pair.Value == GlassKey && !setup.WithRain);
                bool selected = EditorGUILayout.Toggle(setup.Selected(pair), GUILayout.Width(16));
                if (selected) setup.Skip.Remove(pair.Key);
                else if (GUI.enabled) setup.Skip.Add(pair.Key);
                EditorGUILayout.LabelField(pair.Value == GlassKey ? Tr("雨窗", "窓", "Glass") : Tr("水体", "水面", "Water"), GUILayout.Width(50));
                if (GUILayout.Button(pair.Key.name, EditorStyles.linkLabel)) EditorGUIUtility.PingObject(pair.Key);
                GUILayout.FlexibleSpace();
                bool linked = pair.Key.HasProperty(pair.Value) && pair.Key.GetFloat(pair.Value) > 0.5f;
                GUILayout.Label(linked ? Tr("已联动", "連携中", "Linked") : Tr("未联动", "未連携", "Off"));
            }
            if (setup.WrongLayer > 0)
                EditorGUILayout.HelpBox(Tr("建议雨窗放到 TransparentFX 层，水面放到 Water 层。不会自动移动物体。",
                    "窓は TransparentFX、水面は Water を推奨します。レイヤーは変更しません。",
                    "Use TransparentFX for windows and Water for surfaces. Layers will not be changed."), MessageType.Warning);
            if (CloudSkyWeatherSetup.CanLimit(setup.Sky))
                setup.LimitCloudSamples = EditorGUILayout.ToggleLeft(Tr(
                    "当前天空采样上限 · 视线 80、光照 8、高云 16", "空の上限 · 視線 80、光 8、上層雲 16",
                    "Current sky cap · 80 view / 8 sun / 16 high clouds"), setup.LimitCloudSamples);
            string reason = preview ? Tr("请先停止天空预览。", "空のプレビューを停止してください。", "Stop the sky preview first.") : setup.Blocker();
            if (reason != null) EditorGUILayout.HelpBox(reason, MessageType.Warning);
            using (new EditorGUI.DisabledScope(reason != null))
            {
                if (NNKCloudGuiStyle.DrawAccentButton(Tr("一键关联当前场景", "シーンを連携", "Connect current scene"),
                    NNKCloudGuiStyle.AccentPrimary, 28))
                {
                    try
                    {
                        int edits = setup.Apply();
                        int issues = Validate();
                        Refresh();
                        severity = issues > 0 ? MessageType.Warning : MessageType.Info;
                        status = Tr($"改动 {edits} 项，检查提示 {issues} 项。可撤销，请确认后保存。",
                            $"変更 {edits}、注意 {issues}。確認後に保存してください。",
                            $"{edits} edits, {issues} warnings. Undo available. Review and save.");
                    }
                    catch (Exception e)
                    {
                        status = e.GetBaseException().Message;
                        severity = MessageType.Error;
                        Debug.LogException(e);
                    }
                }
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, severity);
        }

        void Refresh()
        {
            var fresh = new CloudSkyWeatherSetup();
            if (setup != null && setup.Scene == fresh.Scene)
                fresh.Skip.UnionWith(setup.Skip.Where(m => m && fresh.Materials.ContainsKey(m)));
            setup = fresh;
            status = null;
        }
    }
}
