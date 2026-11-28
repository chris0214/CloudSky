using System;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    [CreateAssetMenu(fileName = "CloudFamily", menuName = "CloudSky/Cloud Family Profile")]
    public sealed class CloudSkyCloudFamilyProfile : ScriptableObject
    {
        public const string DataTag = "CloudSkyCloudFamilyCurves";
        public const string AssetTag = "CloudSkyCloudFamilyAsset";
        public const int TextureWidth = 64;
        public const int TextureHeight = 256;

        [Tooltip("横轴为云底到云顶，纵轴为外形保留量；0 清空，1 保留。")]
        public AnimationCurve HeightShape = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [Tooltip("横轴为云底到云顶，纵轴为相对密度。")]
        public AnimationCurve HeightDensity = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [Tooltip("横轴为云底到云顶，纵轴为细节侵蚀强度。")]
        public AnimationCurve HeightErosion = AnimationCurve.Linear(0f, 0.2f, 1f, 0.8f);
        [Tooltip("横轴为局部覆盖率，纵轴为允许达到的云层高度比例。")]
        public AnimationCurve CoverageHeight = AnimationCurve.Linear(0f, 0.5f, 1f, 1f);

        [Serializable]
        private sealed class CurveData
        {
            public AnimationCurve HeightShape;
            public AnimationCurve HeightDensity;
            public AnimationCurve HeightErosion;
            public AnimationCurve CoverageHeight;
        }

        public void ResetToFamily(CloudSkyCloudShape shape)
        {
            CurveData data = Defaults(shape);
            HeightShape = data.HeightShape;
            HeightDensity = data.HeightDensity;
            HeightErosion = data.HeightErosion;
            CoverageHeight = data.CoverageHeight;
        }

        public static string Encode(CloudSkyCloudFamilyProfile source)
        {
            if (source == null) return "";
            return JsonUtility.ToJson(new CurveData
            {
                HeightShape = source.HeightShape,
                HeightDensity = source.HeightDensity,
                HeightErosion = source.HeightErosion,
                CoverageHeight = source.CoverageHeight
            });
        }

        public static string EncodeForFamily(CloudSkyCloudShape shape)
        {
            return JsonUtility.ToJson(Defaults(shape));
        }

        public static bool HasValidData(string encoded)
        {
            return Decode(encoded) != null;
        }

        public static Texture2D BuildTexture(CloudSkyCloudFamilyProfile source,
            CloudSkyCloudShape shape, string capturedData = null)
        {
            CurveData data = source != null ? Decode(Encode(source)) : Decode(capturedData);
            if (data == null) data = Defaults(shape);
            var texture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false, true)
            {
                name = "CloudSky " + shape + " Height Profile",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[TextureWidth * TextureHeight];
            FillPixels(pixels, TextureWidth, 0, data);
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }

        internal static Texture2D BuildMixedTexture(string capturedData)
        {
            const int familyCount = 5;
            int width = TextureWidth * familyCount;
            var texture = new Texture2D(width, TextureHeight, TextureFormat.RGBA32, false, true)
            {
                name = "CloudSky Mixed Height Profiles",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * TextureHeight];
            CurveData custom = Decode(capturedData);
            for (int family = 0; family < familyCount; family++)
                FillPixels(pixels, width, family * TextureWidth,
                    custom ?? Defaults((CloudSkyCloudShape)(7 + family)));
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static void FillPixels(Color[] pixels, int stride, int offset, CurveData data)
        {
            for (int y = 0; y < TextureHeight; y++)
            {
                float height = y / (float)(TextureHeight - 1);
                for (int x = 0; x < TextureWidth; x++)
                {
                    float coverage = x / (float)(TextureWidth - 1);
                    float maximumHeight = Mathf.Clamp(SafeEvaluate(data.CoverageHeight, coverage, 1f), 0.05f, 1f);
                    float fadeStart = Mathf.Max(0f, maximumHeight - 0.10f);
                    float topFade = 1f - Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(fadeStart, maximumHeight, height));
                    pixels[y * stride + offset + x] = new Color(
                        Mathf.Clamp01(SafeEvaluate(data.HeightShape, height, 0f)) * topFade,
                        Mathf.Clamp01(SafeEvaluate(data.HeightDensity, height, 0f)) * topFade,
                        Mathf.Clamp01(SafeEvaluate(data.HeightErosion, height, 0f)), 1f);
                }
            }
        }

        public static void ClearMaterial(Material material)
        {
            if (material == null) return;
            if (material.HasProperty("_CloudFamilyProfileValid"))
                material.SetFloat("_CloudFamilyProfileValid", 0f);
            if (material.HasProperty("_CloudFamilyProfileTex"))
                material.SetTexture("_CloudFamilyProfileTex", null);
        }

        public static Texture2D FreezeTexture(Material material)
        {
            if (material == null || !material.HasProperty("_CloudFamilyProfileTex")
                || !material.HasProperty("_CloudFamilyProfileValid")
                || material.GetFloat("_CloudFamilyProfileValid") < 0.5f)
                return null;
            var source = material.GetTexture("_CloudFamilyProfileTex") as Texture2D;
            if (source == null) return null;
            var frozen = Instantiate(source);
            frozen.name = source.name + " Frozen";
            frozen.hideFlags = HideFlags.HideAndDontSave;
            material.SetTexture("_CloudFamilyProfileTex", frozen);
            return frozen;
        }

        public static CloudSkyCloudFamilyProfile FindSourceAsset(Material material)
        {
            string guid = material.GetTag(AssetTag, false, "");
            return string.IsNullOrEmpty(guid) ? null
                : AssetDatabase.LoadAssetAtPath<CloudSkyCloudFamilyProfile>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private static CurveData Decode(string encoded)
        {
            if (string.IsNullOrEmpty(encoded)) return null;
            try
            {
                CurveData data = JsonUtility.FromJson<CurveData>(encoded);
                return data != null && HasKeys(data.HeightShape) && HasKeys(data.HeightDensity)
                    && HasKeys(data.HeightErosion) && HasKeys(data.CoverageHeight) ? data : null;
            }
            catch (ArgumentException) { return null; }
        }

        private static bool HasKeys(AnimationCurve curve)
        {
            return curve != null && curve.length > 0;
        }

        private static float SafeEvaluate(AnimationCurve curve, float time, float fallback)
        {
            float value = curve != null && curve.length > 0 ? curve.Evaluate(time) : fallback;
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        }

        private static AnimationCurve Curve(params float[] points)
        {
            var keys = new Keyframe[points.Length / 2];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new Keyframe(points[i * 2], points[i * 2 + 1]);
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++)
                curve.SmoothTangents(i, 0f);
            curve.preWrapMode = curve.postWrapMode = WrapMode.ClampForever;
            return curve;
        }

        private static CurveData Defaults(CloudSkyCloudShape shape)
        {
            switch (shape)
            {
                case CloudSkyCloudShape.Stratus:
                    return new CurveData
                    {
                        HeightShape = Curve(0f, 0f, 0.05f, 0.8f, 0.14f, 1f, 0.62f, 1f, 0.87f, 0.65f, 1f, 0f),
                        HeightDensity = Curve(0f, 0.05f, 0.12f, 0.85f, 0.65f, 0.7f, 0.9f, 0.32f, 1f, 0f),
                        HeightErosion = Curve(0f, 0.12f, 0.3f, 0.2f, 0.8f, 0.45f, 1f, 0.65f),
                        CoverageHeight = Curve(0f, 0.45f, 0.4f, 0.65f, 1f, 1f)
                    };
                case CloudSkyCloudShape.Stratocumulus:
                    return new CurveData
                    {
                        HeightShape = Curve(0f, 0f, 0.06f, 0.9f, 0.2f, 1f, 0.55f, 0.95f, 0.85f, 0.4f, 1f, 0f),
                        HeightDensity = Curve(0f, 0.04f, 0.12f, 0.85f, 0.6f, 0.8f, 0.9f, 0.2f, 1f, 0f),
                        HeightErosion = Curve(0f, 0.15f, 0.25f, 0.25f, 0.8f, 0.65f, 1f, 0.85f),
                        CoverageHeight = Curve(0f, 0.45f, 0.5f, 0.75f, 1f, 1f)
                    };
                case CloudSkyCloudShape.Nimbostratus:
                    return new CurveData
                    {
                        HeightShape = Curve(0f, 0f, 0.025f, 0.8f, 0.14f, 1f, 0.7f, 1f, 0.95f, 0.7f, 1f, 0f),
                        HeightDensity = Curve(0f, 0.25f, 0.1f, 1f, 0.8f, 0.9f, 1f, 0.1f),
                        HeightErosion = Curve(0f, 0.15f, 0.5f, 0.22f, 1f, 0.5f),
                        CoverageHeight = Curve(0f, 0.55f, 0.5f, 0.85f, 1f, 1f)
                    };
                case CloudSkyCloudShape.Cumulonimbus:
                    return new CurveData
                    {
                        HeightShape = Curve(0f, 0f, 0.04f, 0.9f, 0.2f, 0.88f, 0.55f, 0.85f, 0.72f, 1f, 0.94f, 0.95f, 1f, 0f),
                        HeightDensity = Curve(0f, 0.15f, 0.14f, 0.85f, 0.6f, 1f, 0.94f, 0.8f, 1f, 0f),
                        HeightErosion = Curve(0f, 0.25f, 0.2f, 0.4f, 0.6f, 0.62f, 1f, 0.78f),
                        CoverageHeight = Curve(0f, 0.7f, 0.5f, 0.92f, 1f, 1f)
                    };
                default:
                    return new CurveData
                    {
                        HeightShape = Curve(0f, 0f, 0.04f, 0.9f, 0.15f, 0.88f, 0.42f, 0.86f, 0.75f, 1f, 0.94f, 0.72f, 1f, 0f),
                        HeightDensity = Curve(0f, 0.15f, 0.14f, 0.85f, 0.6f, 1f, 0.94f, 0.65f, 1f, 0f),
                        HeightErosion = Curve(0f, 0.25f, 0.2f, 0.4f, 0.6f, 0.62f, 1f, 0.78f),
                        CoverageHeight = Curve(0f, 0.65f, 0.5f, 0.9f, 1f, 1f)
                    };
            }
        }
    }
}
