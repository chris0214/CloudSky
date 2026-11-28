using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    internal static class CloudSkyShaderWarmup
    {
        private const string ToneMap = "_CLOUDSKY_TONEMAP";
        private const string DetailWarp = "_CLOUDSKY_DETAIL_WARP";
        private const string MediumRecess = "_CLOUDSKY_MEDIUM_RECESS";

        // These options can vary independently of the cloud density path.
        private static readonly string[] SkyOptions =
        {
            ToneMap, "_CLOUDSKY_HIGH", "_CLOUDSKY_STAR_BACKGROUND",
            CloudSkyPreviewCompilation.NightEffectsKeyword
        };

        internal readonly struct Variant
        {
            internal readonly Shader Shader;
            internal readonly int Pass;
            internal readonly string[] Keywords;

            internal Variant(Shader shader, int pass, params string[] keywords)
            {
                Shader = shader;
                Pass = pass;
                Keywords = keywords;
            }

            public override string ToString() =>
                Shader.name + " pass " + Pass + " [" + string.Join(", ", Keywords) + "]";
        }

        private static readonly List<(Variant Variant, Material Material)> active =
            new List<(Variant, Material)>();
        private static IReadOnlyList<Variant> plan;
        private static int next;
        private static double started;
        private static double lastProgress;

        internal static event Action Changed;
        internal static bool Running => plan != null;
        internal static int Completed { get; private set; }
        internal static int Total { get; private set; }
        internal static int Parallelism => Mathf.Max(1, SystemInfo.processorCount);
        internal static string Result { get; private set; }
        internal static string Error { get; private set; }

        internal static List<Variant> BuildPlan()
        {
            Shader sky = RequireShader(CloudSkyBuilder.ShaderName);
            Shader night = RequireShader(CloudSkyNightCloudLighting.ShaderName);
            Shader baked = RequireShader(CloudSkyCubemapBaker.DisplayShaderName);
            var result = new List<Variant>
            {
                new Variant(RequireShader(CloudSkyPreviewRenderer.SkyViewShaderName), 0),
                new Variant(RequireShader(CloudSkyPreviewRenderer.SpectralShaderName), 0),
                new Variant(RequireShader(CloudSkyPreviewRenderer.SpectralMultiScatteringShaderName), 0),
                new Variant(night, 0),
                new Variant(night, 0, CloudSkyNightCloudLighting.AuroraIncidentKeyword),
                new Variant(night, 1),
                new Variant(night, 1, CloudSkyNightCloudLighting.AuroraIncidentKeyword),
                new Variant(baked, 0),
                new Variant(baked, 0, ToneMap)
            };
            Shader shadowBake = Shader.Find("Hidden/CloudSky/Ground Shadow Bake");
            if (shadowBake != null && shadowBake.isSupported)
            {
                for (int pass = 0; pass < shadowBake.passCount; pass++)
                    result.Add(new Variant(shadowBake, pass));
            }

            // Warm active NNK-Cloud V11 & clear sky paths (48 total sky variants instead of 2000+).
            var cloudPaths = new List<string[]>
            {
                new[] { CloudSkyUdsClouds.Keyword },
                Array.Empty<string>()
            };

            // Studio supplies a sky-view LUT for scene preview, snapshots and HDR baking.
            for (int mask = 0; mask < (1 << SkyOptions.Length); mask++)
            {
                foreach (string[] cloudPath in cloudPaths)
                {
                    var keywords = new List<string>(cloudPath);
                    for (int bit = 0; bit < SkyOptions.Length; bit++)
                        if ((mask & (1 << bit)) != 0)
                            keywords.Add(SkyOptions[bit]);
                    result.Add(new Variant(sky, 0, keywords.ToArray()));
                }
            }
            return result;
        }

        private static Shader RequireShader(string name)
        {
            Shader shader = Shader.Find(name);
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("找不到可用的着色器 " + name);
            return shader;
        }

        internal static void Start(IReadOnlyList<Variant> variants)
        {
            if (Running)
                return;
            plan = variants;
            next = Completed = 0;
            Total = variants.Count;
            Error = Result = null;
            started = lastProgress = EditorApplication.timeSinceStartup;
            EditorApplication.update += Update;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            Changed?.Invoke();
        }

        internal static void Cancel()
        {
            if (Running)
                Finish("已停止 · " + Completed + "/" + Total);
        }

        private static void Update()
        {
            try
            {
                int previousCompleted = Completed;
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var job = active[i];
                    CheckShader(job.Variant);
                    if (!ShaderUtil.IsPassCompiled(job.Material, job.Variant.Pass))
                        continue;
                    Object.DestroyImmediate(job.Material);
                    active.RemoveAt(i);
                    Completed++;
                }

                bool previousAsync = ShaderUtil.allowAsyncCompilation;
                try
                {
                    ShaderUtil.allowAsyncCompilation = true;
                    // Limit the queued work so stopping does not leave the entire batch running.
                    int slots = Parallelism - active.Count;
                    for (int i = 0; i < slots && next < Total; i++)
                    {
                        Variant variant = plan[next++];
                        var material = new Material(variant.Shader) { hideFlags = HideFlags.HideAndDontSave };
                        active.Add((variant, material));
                        material.shaderKeywords = variant.Keywords;
                        CheckShader(variant);
                        if (!ShaderUtil.IsPassCompiled(material, variant.Pass))
                            ShaderUtil.CompilePass(material, variant.Pass, false);
                    }
                }
                finally { ShaderUtil.allowAsyncCompilation = previousAsync; }

                double now = EditorApplication.timeSinceStartup;
                if (Completed == Total)
                    Finish($"已完成 · {Total}/{Total} · {TimeSpan.FromSeconds(Math.Round(now - started)):g}");
                else if (Completed != previousCompleted)
                {
                    lastProgress = now;
                    Changed?.Invoke();
                }
                else if (now - lastProgress > 600.0)
                    throw new TimeoutException("十分钟内没有新的编译结果。当前任务 " + active[0].Variant);
            }
            catch (Exception exception)
            {
                Error = "统一编译中断 · " + exception.Message;
                Finish(null);
                Debug.LogException(exception);
            }
        }

        private static void CheckShader(Variant variant)
        {
            if (!ShaderUtil.ShaderHasError(variant.Shader))
                return;
            foreach (var message in ShaderUtil.GetShaderMessages(variant.Shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    Debug.LogError($"{variant.Shader.name} {message.file}:{message.line} {message.message}\n{message.messageDetails}");
            throw new InvalidOperationException("Unity 报告着色器错误。请查看 Console。正在编译 " + variant.Shader.name);
        }

        private static void Finish(string result)
        {
            EditorApplication.update -= Update;
            AssemblyReloadEvents.beforeAssemblyReload -= Cancel;
            foreach (var job in active)
                Object.DestroyImmediate(job.Material);
            active.Clear();
            plan = null;
            Result = result;
            Changed?.Invoke();
        }
    }
}
