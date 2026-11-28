using System;
using System.Collections.Generic;
using UnityEngine;

namespace CloudSky.Editor
{
    /// <summary>
    /// NNK-Cloud V11 净室二维纵向剖面查找表资产（64×256 线性 RGBA）：
    /// 横轴 U = 局部云量密度 (0 稀云 → 1 浓阴)，纵轴 V = 云层内归一化高度 (0 云底 → 1 云顶)。
    ///   R 通道 (taperCurve)       : 轮廓宽度保留率（减法削形核心：底宽平切，顶窄收出自然圆拱）
    ///   G 通道 (extinctionCurve)  : 内部光学消光基底（着色器内计算 G³）
    ///   B 通道 (erosionNoiseCurve): 3D 晶胞侵蚀允许权重（保护平底不被啃碎，专雕中上腰部）
    /// </summary>
    [CreateAssetMenu(fileName = "DA_NNK_CloudProfile", menuName = "NNK-Cloud/Cloud Profile Data")]
    public sealed class NNKCloudProfileAsset : ScriptableObject
    {
        [Serializable]
        public sealed class CoverageKey
        {
            public string label = "Coverage Key";
            [Range(0f, 1f)]
            public float coveragePosition = 0.5f;

            [Tooltip("云层高度缩放倍率：稀云时压缩为低平淡积云 (0.217/0.379)，多云及以上展开至 1.00 全层高度。")]
            [Range(0.15f, 1f)]
            public float layerHeightMultiplier = 1.0f;

            [Tooltip("R 通道：高度 0(云底) → 1(云顶) 的水平轮廓保留宽度。")]
            public AnimationCurve taperCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

            [Tooltip("G 通道：高度 0(云底) → 1(云顶) 的消光密度基底（着色器中取 G³）。")]
            public AnimationCurve extinctionCurve = AnimationCurve.Linear(0f, 0.2f, 1f, 0f);

            [Tooltip("B 通道：高度 0(云底) → 1(云顶) 的 3D 晶胞侵蚀权重（云底给低值可保护平底齐整）。")]
            public AnimationCurve erosionNoiseCurve = AnimationCurve.Linear(0f, 0.2f, 1f, 1f);
        }

        public List<CoverageKey> coverageKeys = new List<CoverageKey>();

        private void OnEnable()
        {
            if (coverageKeys == null || coverageKeys.Count == 0)
                ResetToV11Default();
        }

        [ContextMenu("恢复 NNK-Cloud V11 推荐五档剖面曲线")]
        public void ResetToV11Default()
        {
            coverageKeys = new List<CoverageKey>
            {
                new CoverageKey
                {
                    label = "0.00 - 稀云淡丝 (Sparse Wisps)",
                    coveragePosition = 0.000f,
                    layerHeightMultiplier = 0.480f,
                    taperCurve = MakeSmoothCurve(
                        (0.000f, 0.930f), (0.050f, 0.930f), (0.220f, 0.840f),
                        (0.450f, 0.720f), (0.670f, 0.520f), (0.840f, 0.240f), (0.999f, 0.000f), (1.000f, 0.000f)),
                    extinctionCurve = MakeSmoothCurve(
                        (0.000f, 0.000f), (0.055f, 0.125f), (0.150f, 0.150f),
                        (0.780f, 0.135f), (1.000f, 0.000f)),
                    erosionNoiseCurve = MakeSmoothCurve(
                        (0.000f, 0.340f), (0.220f, 0.620f), (0.500f, 1.000f), (1.000f, 1.000f))
                },
                new CoverageKey
                {
                    label = "0.23 - 晴朗淡积云 (Fair Cumulus)",
                    coveragePosition = 0.229f,
                    layerHeightMultiplier = 0.680f,
                    taperCurve = MakeSmoothCurve(
                        (0.000f, 0.945f), (0.050f, 0.945f), (0.220f, 0.860f),
                        (0.450f, 0.750f), (0.670f, 0.555f), (0.840f, 0.260f), (0.999f, 0.000f), (1.000f, 0.000f)),
                    extinctionCurve = MakeSmoothCurve(
                        (0.000f, 0.000f), (0.065f, 0.175f), (0.180f, 0.300f),
                        (0.790f, 0.295f), (1.000f, 0.000f)),
                    erosionNoiseCurve = MakeSmoothCurve(
                        (0.000f, 0.340f), (0.220f, 0.600f), (0.500f, 1.000f), (1.000f, 1.000f))
                },
                new CoverageKey
                {
                    label = "0.45 - 经典连片晴云 (Partly Cloudy)",
                    coveragePosition = 0.450f,
                    layerHeightMultiplier = 1.000f,
                    taperCurve = MakeSmoothCurve(
                        (0.000f, 0.955f), (0.045f, 0.955f), (0.210f, 0.870f),
                        (0.440f, 0.760f), (0.660f, 0.565f), (0.840f, 0.265f), (0.999f, 0.000f), (1.000f, 0.000f)),
                    extinctionCurve = MakeSmoothCurve(
                        (0.000f, 0.000f), (0.065f, 0.225f), (0.175f, 0.435f),
                        (0.300f, 0.500f), (0.800f, 0.485f), (1.000f, 0.000f)),
                    erosionNoiseCurve = MakeSmoothCurve(
                        (0.000f, 0.340f), (0.220f, 0.580f), (0.480f, 1.000f), (1.000f, 1.000f))
                },
                new CoverageKey
                {
                    label = "0.73 - 浓云云海 (Cloudy Sea)",
                    coveragePosition = 0.726f,
                    layerHeightMultiplier = 1.000f,
                    taperCurve = MakeSmoothCurve(
                        (0.000f, 0.980f), (0.080f, 0.980f), (0.420f, 0.940f),
                        (0.720f, 0.720f), (0.885f, 0.320f), (0.999f, 0.000f), (1.000f, 0.000f)),
                    extinctionCurve = MakeSmoothCurve(
                        (0.000f, 0.000f), (0.065f, 0.380f), (0.240f, 0.580f),
                        (0.760f, 0.260f), (0.940f, 0.000f), (1.000f, 0.000f)),
                    erosionNoiseCurve = MakeSmoothCurve(
                        (0.000f, 0.180f), (0.200f, 0.380f), (0.820f, 0.680f), (1.000f, 0.680f))
                },
                new CoverageKey
                {
                    label = "1.00 - 满天层阴云 (Overcast)",
                    coveragePosition = 1.000f,
                    layerHeightMultiplier = 1.000f,
                    taperCurve = MakeSmoothCurve(
                        (0.000f, 1.000f), (0.582f, 1.000f), (0.816f, 0.800f),
                        (0.996f, 0.631f), (1.000f, 0.000f)),
                    extinctionCurve = MakeSmoothCurve(
                        (0.000f, 0.000f), (0.251f, 0.549f), (0.816f, 0.212f),
                        (0.946f, 0.000f), (1.000f, 0.000f)),
                    erosionNoiseCurve = MakeSmoothCurve(
                        (0.000f, 0.000f), (0.094f, 0.000f), (0.826f, 0.700f), (1.000f, 0.700f))
                }
            };
        }

        private static AnimationCurve MakeSmoothCurve(params (float t, float v)[] pts)
        {
            var keys = new Keyframe[pts.Length];
            for (int i = 0; i < pts.Length; i++)
                keys[i] = new Keyframe(pts[i].t, pts[i].v);

            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++)
            {
                float prevT = i > 0 ? pts[i - 1].t : pts[i].t;
                float prevV = i > 0 ? pts[i - 1].v : pts[i].v;
                float nextT = i < pts.Length - 1 ? pts[i + 1].t : pts[i].t;
                float nextV = i < pts.Length - 1 ? pts[i + 1].v : pts[i].v;
                float dt = nextT - prevT;
                float slope = dt > 1e-4f ? (nextV - prevV) / dt : 0f;
                if (i == 0 || i == pts.Length - 1 || (pts[i].v - prevV) * (nextV - pts[i].v) <= 0f)
                    slope = 0f;
                Keyframe k = curve[i];
                k.inTangent = slope;
                k.outTangent = slope;
                curve.MoveKey(i, k);
            }
            return curve;
        }

        /// <summary>
        /// 将当前所有关键帧曲线横向插值烘焙至 64×256 线性 Texture2D（y=0 为云底，y=height-1 为云顶）。
        /// </summary>
        public Texture2D BakeToTexture(Texture2D existing = null, int width = 64, int height = 256)
        {
            if (coverageKeys == null || coverageKeys.Count == 0)
                ResetToV11Default();

            var sorted = new List<CoverageKey>(coverageKeys);
            sorted.Sort((a, b) => a.coveragePosition.CompareTo(b.coveragePosition));

            Texture2D tex = existing;
            if (tex == null || tex.width != width || tex.height != height)
            {
                tex = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                {
                    name = "T2D_NNK_CloudProfileLUT",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 0
                };
            }

            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float u = width > 1 ? (float)x / (width - 1) : 0f;
                CoverageKey k0 = sorted[0];
                CoverageKey k1 = sorted[sorted.Count - 1];
                float alpha = 0f;

                if (u <= k0.coveragePosition)
                {
                    k1 = k0;
                    alpha = 0f;
                }
                else if (u >= k1.coveragePosition)
                {
                    k0 = k1;
                    alpha = 0f;
                }
                else
                {
                    for (int i = 0; i < sorted.Count - 1; i++)
                    {
                        if (u >= sorted[i].coveragePosition && u <= sorted[i + 1].coveragePosition)
                        {
                            k0 = sorted[i];
                            k1 = sorted[i + 1];
                            float span = Mathf.Max(k1.coveragePosition - k0.coveragePosition, 1e-4f);
                            float t = Mathf.Clamp01((u - k0.coveragePosition) / span);
                            alpha = t * t * (3f - 2f * t);
                            break;
                        }
                    }
                }

                float hm0 = k0.layerHeightMultiplier > 0.05f ? k0.layerHeightMultiplier : 1.0f;
                float hm1 = k1.layerHeightMultiplier > 0.05f ? k1.layerHeightMultiplier : 1.0f;
                float heightMult = Mathf.Clamp(Mathf.Lerp(hm0, hm1, alpha), 0.15f, 1.0f);

                for (int y = 0; y < height; y++)
                {
                    float h = height > 1 ? (float)y / (height - 1) : 0f;
                    float hLocal = h / heightMult;
                    float r = 0f, g = 0f, b = 1f;
                    if (hLocal <= 1.0f)
                    {
                        r = Mathf.Lerp(k0.taperCurve.Evaluate(hLocal), k1.taperCurve.Evaluate(hLocal), alpha);
                        g = Mathf.Lerp(k0.extinctionCurve.Evaluate(hLocal), k1.extinctionCurve.Evaluate(hLocal), alpha);
                        b = Mathf.Lerp(k0.erosionNoiseCurve.Evaluate(hLocal), k1.erosionNoiseCurve.Evaluate(hLocal), alpha);
                    }
                    pixels[y * width + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                        255);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
