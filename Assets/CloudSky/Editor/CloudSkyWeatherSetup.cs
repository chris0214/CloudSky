using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static CloudSky.Editor.CloudSkyWeatherCheck;
using static CloudSky.Editor.CloudSkyLoc;

namespace CloudSky.Editor
{
    // One scan per review, never per repaint. No dependency on the Worlds SDK or other packages.
    internal sealed class CloudSkyWeatherSetup
    {
        internal readonly List<MonoBehaviour> Rain = new List<MonoBehaviour>();
        internal readonly List<MonoBehaviour> Snow = new List<MonoBehaviour>();
        internal readonly Dictionary<Material, string> Materials = new Dictionary<Material, string>();
        internal readonly HashSet<Material> Skip = new HashSet<Material>();
        internal readonly Material Sky = RenderSettings.skybox;
        internal readonly Scene Scene = SceneManager.GetActiveScene();
        internal readonly bool HasLite = Shader.Find("CloudSkyLite/BIRP/Physical 2.5D Sky");
        internal readonly bool HasGlass = Shader.Find("VRChat/RainWindow/TransparentGrabPass") ||
                                         Shader.Find("VRChat/RainWindow/LiteNoGrab");
        internal readonly bool HasWater = Shader.Find("VRCWater/Surface");
        internal readonly bool HasRain, HasSnow;
        internal readonly GameObject RainRig, SnowRig;
        internal bool AddRain, AddSnow;
        internal bool LimitCloudSamples;
        internal int WrongLayer;
        const string Action = "CloudSky Weather";

        internal CloudSkyWeatherSetup()
        {
            foreach (var type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (type.FullName == RainType) HasRain = true;
                if (type.FullName == SnowType) HasSnow = true;
            }
            foreach (var obj in Object.FindObjectsOfType<MonoBehaviour>(true))
            {
                if (!obj || obj.gameObject.scene != Scene) continue;
                if (obj.GetType().FullName == RainType) Rain.Add(obj);
                if (obj.GetType().FullName == SnowType) Snow.Add(obj);
            }
            if (HasRain && Rain.Count == 0) RainRig = FindRig("VRCRainWeatherRig", RainType);
            if (HasSnow && Snow.Count == 0) SnowRig = FindRig("VRCSnowWeatherRig", SnowType);
            foreach (var renderer in Object.FindObjectsOfType<Renderer>())
            {
                if (!renderer.enabled || renderer.gameObject.scene != Scene) continue;
                foreach (var mat in renderer.sharedMaterials)
                {
                    string key = LinkProperty(mat);
                    if (key == null) continue;
                    Materials[mat] = key;
                    if (renderer.gameObject.layer != (key == GlassKey ? 1 : 4)) WrongLayer++;
                }
            }
        }

        static GameObject FindRig(string name, string type)
        {
            var paths = AssetDatabase.FindAssets(name + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("/" + name + ".prefab", StringComparison.Ordinal)).ToArray();
            if (paths.Length != 1) return null;
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
            return root && root.GetComponents<MonoBehaviour>().Any(c => c && c.GetType().FullName == type) ? root : null;
        }

        internal bool WithRain => Rain.Count == 1 || (AddRain && RainRig);
        internal bool WithSnow => Snow.Count == 1 || (AddSnow && SnowRig);
        internal static bool CanLimit(Material sky) => IsFull(sky) && sky.HasProperty("_ViewSteps") &&
            sky.HasProperty("_LightSteps") && (sky.GetFloat("_ViewSteps") > 80 || sky.GetFloat("_LightSteps") > 8 ||
            (sky.HasProperty("_HighCloudLayers") && sky.GetFloat("_HighCloudLayers") > 16));

        internal static void LimitSamples(Material sky)
        {
            if (!CanLimit(sky)) return;
            sky.SetFloat("_ViewSteps", Mathf.Min(sky.GetFloat("_ViewSteps"), 80));
            sky.SetFloat("_LightSteps", Mathf.Min(sky.GetFloat("_LightSteps"), 8));
            if (sky.HasProperty("_HighCloudLayers"))
                sky.SetFloat("_HighCloudLayers", Mathf.Min(sky.GetFloat("_HighCloudLayers"), 16));
        }

        internal string Blocker()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null ||
                SceneManager.sceneCount != 1 || Scene != SceneManager.GetActiveScene())
                return Tr("请停止播放并单独打开要配置的场景。", "再生を停止し対象シーンだけを開いてください。", "Stop playback and open only the target scene.");
            if (Sky != RenderSettings.skybox || !Sky || !EditorUtility.IsPersistent(Sky) || (!IsFull(Sky) && !IsLite(Sky)))
                return Tr("请结束预览，使用已发布的实时天空材质后刷新。", "プレビューを終了し、保存したリアルタイム空を設定して更新してください。", "Stop preview, assign a saved realtime sky and refresh.");
            if (Rain.Count > 1 || Snow.Count > 1 || Rain.Concat(Snow).Any(c => !c || !c.gameObject.activeInHierarchy))
                return Tr("同类控制器重复或未激活，请先检查场景。", "重複または非アクティブの制御を確認してください。", "Resolve duplicate or inactive controllers first.");
            if (!WithRain && !WithSnow)
                return Tr("请添加心雨或凛冬控制器。", "雨または雪の制御を追加してください。", "Add a rain or snow controller.");
            if (WithRain && WithSnow && IsLegacy(Sky))
                return Tr("请在 Lite 打开「独立设置雨雪量」，避免按云量同时触发雨雪。", "Lite で雨雪量の個別設定を有効にしてください。", "Enable separate rain and snow in Lite first.");
            if (LimitCloudSamples && CanLimit(Sky) && !AssetDatabase.IsOpenForEdit(Sky))
                return Tr("天空材质只读。", "空のマテリアルは読み取り専用です。", "Sky material is read-only.");
            foreach (var item in Materials)
            {
                if (!Selected(item)) continue;
                if (!item.Key || !item.Key.HasProperty(item.Value) || !AssetDatabase.IsOpenForEdit(item.Key))
                    return Tr("请更新插件，或取消勾选只读及不兼容材质。", "読取専用または非対応の項目を外してください。", "Update plugins or deselect read-only or incompatible materials.");
            }
            return null;
        }

        internal bool Selected(KeyValuePair<Material, string> item) =>
            !Skip.Contains(item.Key) && (item.Value == WaterKey || WithRain);

        // Re-read object lists immediately before writing. A stale selection must never
        // cause a new shared material to be enrolled or a second prefab to be created.
        internal int Apply()
        {
            var current = new CloudSkyWeatherSetup();
            if (Scene != current.Scene || Sky != current.Sky || !Rain.SequenceEqual(current.Rain) ||
                !Snow.SequenceEqual(current.Snow) || RainRig != current.RainRig || SnowRig != current.SnowRig ||
                Materials.Count != current.Materials.Count ||
                Materials.Any(m => !current.Materials.TryGetValue(m.Key, out string key) || key != m.Value))
                throw new InvalidOperationException(Tr("场景已变化，请刷新。", "シーンを更新してください。", "Scene changed. Refresh first."));
            string reason = Blocker();
            if (reason != null) throw new InvalidOperationException(reason);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            int changes = 0;
            try
            {
                if (LimitCloudSamples && CanLimit(Sky))
                {
                    Undo.RegisterCompleteObjectUndo(Sky, Action);
                    LimitSamples(Sky);
                    EditorUtility.SetDirty(Sky);
                    changes++;
                }
                int exclude = 0;
                foreach (var item in Materials)
                {
                    if (!Selected(item)) continue;
                    exclude |= 1 << (item.Value == GlassKey ? 1 : 4);
                    if (item.Key.GetFloat(item.Value) > 0.5f) continue;
                    Undo.RegisterCompleteObjectUndo(item.Key, Action);
                    item.Key.SetFloat(item.Value, 1);
                    EditorUtility.SetDirty(item.Key);
                    changes++;
                }
                foreach (var controller in Rain.Concat(Snow)) changes += Bind(controller, exclude);
                if (AddRain && RainRig) changes += Spawn(RainRig, RainType, exclude);
                if (AddSnow && SnowRig) changes += Spawn(SnowRig, SnowType, exclude);
                if (changes > 0)
                {
                    Undo.SetCurrentGroupName(Action);
                    Undo.FlushUndoRecordObjects();
                    Undo.CollapseUndoOperations(group);
                }
                return changes;
            }
            catch
            {
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(group);
                throw;
            }
            finally { Undo.IncrementCurrentGroup(); }
        }

        int Spawn(GameObject prefab, string type, int exclude)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Scene);
            Undo.RegisterCreatedObjectUndo(go, Action);
            return 1 + Bind(go.GetComponents<MonoBehaviour>().Single(c => c && c.GetType().FullName == type), exclude);
        }

        static int Bind(MonoBehaviour controller, int exclude)
        {
            using var data = new SerializedObject(controller);
            var mode = data.FindProperty("cloudSkySyncMode");
            var link = data.FindProperty("linkedSkyMaterial");
            if (mode == null || link == null) throw new InvalidOperationException(controller.name + " / CloudSky Sync Mode");
            int edits = 0;
            if (mode.intValue != 2 || link.objectReferenceValue != null)
            {
                // Resolve only the 1-argument public SDK overloads. Unity serializes the
                // proxy; the backing behaviour carries its public fields in the world.
                var sdk = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("UdonSharpEditor.UdonSharpEditorUtility")).FirstOrDefault(t => t != null);
                var args = new object[] { controller };
                var methodTypes = new[] { controller.GetType() };
                var backing = sdk?.GetMethod("GetBackingUdonBehaviour", methodTypes)?.Invoke(null, args) as Object;
                var copy = sdk?.GetMethod("CopyProxyToUdon", methodTypes);
                if (!backing || copy == null) throw new InvalidOperationException(controller.name + " / UdonSharp");
                Undo.RegisterCompleteObjectUndo(new Object[] { controller, backing }, Action);
                mode.intValue = 2;
                link.objectReferenceValue = null;
                data.ApplyModifiedPropertiesWithoutUndo();
                copy.Invoke(null, args);
                Persist(controller);
                Persist(backing);
                edits++;
            }
            var camera = data.FindProperty("occlusionDepthCamera")?.objectReferenceValue as Camera;
            if (camera && data.FindProperty("useOverheadOcclusion")?.boolValue == true &&
                (camera.cullingMask & exclude) != 0 && camera.transform.IsChildOf(controller.transform) &&
                !camera.CompareTag("MainCamera"))
            {
                Undo.RegisterCompleteObjectUndo(camera, Action);
                camera.cullingMask &= ~exclude;
                Persist(camera);
                edits++;
            }
            return edits;
        }

        static void Persist(Object obj)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
            EditorUtility.SetDirty(obj);
        }
    }
}
