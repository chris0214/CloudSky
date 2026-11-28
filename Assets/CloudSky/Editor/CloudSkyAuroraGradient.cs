using System;
using UnityEngine;

namespace CloudSky.Editor
{
    internal static class CloudSkyAuroraGradient
    {
        internal const string Tag = "CloudSkyAuroraGradient";
        internal const int Resolution = 512;

        [Serializable] private sealed class Data
        {
            public ColorStop[] colors;
            public AlphaStop[] alphas;
            public GradientMode mode;
            public ColorSpace colorSpace;
        }

        [Serializable] private struct ColorStop
        {
            public Color color;
            public float time;
        }

        [Serializable] private struct AlphaStop
        {
            public float alpha;
            public float time;
        }

        internal static Gradient Default()
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] {
                new GradientColorKey(new Color(0.3f, 1f, 0.24f), 0f),
                new GradientColorKey(new Color(0.06f, 0.85f, 0.38f), 0.32f),
                new GradientColorKey(new Color(0.04f, 0.66f, 0.95f), 0.62f),
                new GradientColorKey(new Color(0.12f, 0.22f, 0.7f), 1f)
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.4f, 1f) });
            return gradient;
        }

        internal static string Encode(Gradient gradient)
        {
            if (gradient == null) gradient = Default();
            var colorKeys = gradient.colorKeys;
            var alphaKeys = gradient.alphaKeys;
            var data = new Data { colors = new ColorStop[colorKeys.Length],
                alphas = new AlphaStop[alphaKeys.Length], mode = gradient.mode,
                colorSpace = gradient.colorSpace };
            for (int i = 0; i < colorKeys.Length; ++i)
                data.colors[i] = new ColorStop { color = colorKeys[i].color, time = colorKeys[i].time };
            for (int i = 0; i < alphaKeys.Length; ++i)
                data.alphas[i] = new AlphaStop { alpha = alphaKeys[i].alpha, time = alphaKeys[i].time };
            return JsonUtility.ToJson(data);
        }

        internal static Gradient Decode(string json)
        {
            if (string.IsNullOrEmpty(json)) return Default();
            var data = JsonUtility.FromJson<Data>(json);
            if (data == null || data.colors == null || data.colors.Length < 2
                || data.alphas == null || data.alphas.Length < 2)
                throw new ArgumentException("Invalid CloudSky aurora gradient data.");
            var colors = new GradientColorKey[data.colors.Length];
            var alphas = new GradientAlphaKey[data.alphas.Length];
            for (int i = 0; i < colors.Length; ++i)
                colors[i] = new GradientColorKey(data.colors[i].color, data.colors[i].time);
            for (int i = 0; i < alphas.Length; ++i)
                alphas[i] = new GradientAlphaKey(data.alphas[i].alpha, data.alphas[i].time);
            var gradient = new Gradient { mode = data.mode, colorSpace = data.colorSpace };
            gradient.SetKeys(colors, alphas);
            return gradient;
        }

        internal static Texture2D Build(Gradient gradient)
        {
            if (gradient == null) gradient = Default();
            var texture = new Texture2D(Resolution, 1, TextureFormat.RGBAHalf, false, true) {
                name = "CloudSky Aurora Height Gradient",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = gradient.mode == GradientMode.Fixed ? FilterMode.Point : FilterMode.Bilinear
            };
            var colors = new Color[Resolution];
            for (int index = 0; index < colors.Length; ++index)
            {
                Color value = gradient.Evaluate(index / (float)(Resolution - 1));
                // Convert display-space keys once; the emission integral uses linear light.
                Color linear = gradient.colorSpace == ColorSpace.Linear ? value : value.linear;
                linear.a = value.a;
                colors[index] = linear;
            }
            texture.SetPixels(colors);
            texture.Apply(false, true);
            return texture;
        }
    }
}
