using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    public static class CloudSkyRealSkyAssets
    {
        public const string CatalogPath = "Assets/CloudSky/Textures/Celestial/hyg_v44_mag75.json";
        public const string DataPath = "Assets/CloudSky/Generated/RealSky/HygStarData.asset";
        public const string GalaxyPath = "Assets/CloudSky/Textures/Celestial/ESO-MilkyWay-Diffuse.png";
        public const string GalaxyHighPath = "Assets/CloudSky/Textures/Celestial/ESO-MilkyWay-Diffuse6K.png";
        public const string NasaGalaxyPath = "Assets/CloudSky/Textures/Celestial/NASA-SVS2020-MilkyWay.exr";
        public const string MoonAlbedoPath = "Assets/CloudSky/Textures/Celestial/lroc_color_poles_1k.jpg";
        public const int Cells = 32;
        public const int DataWidth = 1024;
        public const float SearchMargin = 0.025f;

        [Serializable] public sealed class Star
        {
            public int id, hip;
            public string name;
            public float ra, dec, mag, bv;
            public Vector3 Direction { get { return CloudSkyCelestialClock.EquatorialDirection(ra, dec); } }
        }

        [Serializable] public sealed class Catalog
        {
            public string version, epoch, license, source, sourceSha256;
            public float limitingMagnitude;
            public Star[] stars;
        }

        public static Catalog ReadCatalog()
        {
            Catalog catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(CatalogPath));
            if (catalog == null || catalog.stars == null || catalog.stars.Length < 5000)
                throw new InvalidDataException("The HYG catalog is missing or incomplete.");
            return catalog;
        }

        public static Vector3 CellDirection(int face, float u, float v)
        {
            switch (face)
            {
                case 0: return new Vector3(1, v, u).normalized;
                case 1: return new Vector3(-1, v, u).normalized;
                case 2: return new Vector3(u, 1, v).normalized;
                case 3: return new Vector3(u, -1, v).normalized;
                case 4: return new Vector3(u, v, 1).normalized;
                default: return new Vector3(u, v, -1).normalized;
            }
        }

        public static Texture2D BuildCatalogData()
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(DataPath);
            if (existing != null)
                return existing;
            Catalog catalog = ReadCatalog();
            int headers = 6 * Cells * Cells;
            var pixels = new List<Color>(new Color[headers]);
            var directions = new Vector3[catalog.stars.Length];
            for (int i = 0; i < directions.Length; ++i)
                directions[i] = catalog.stars[i].Direction;
            int maxCount = 0;
            for (int face = 0; face < 6; ++face)
                for (int y = 0; y < Cells; ++y)
                    for (int x = 0; x < Cells; ++x)
                    {
                        float u = (x + 0.5f) * 2f / Cells - 1f;
                        float v = (y + 0.5f) * 2f / Cells - 1f;
                        Vector3 center = CellDirection(face, u, v);
                        float minDot = 1f;
                        for (int dy = -1; dy <= 1; dy += 2)
                            for (int dx = -1; dx <= 1; dx += 2)
                                minDot = Mathf.Min(minDot, Vector3.Dot(center,
                                    CellDirection(face, u + dx / (float)Cells, v + dy / (float)Cells)));
                        float threshold = Mathf.Cos(Mathf.Acos(minDot) + SearchMargin);
                        int offset = pixels.Count;
                        int count = 0;
                        for (int index = 0; index < directions.Length; ++index)
                        {
                            if (Vector3.Dot(center, directions[index]) < threshold)
                                continue;
                            Star star = catalog.stars[index];
                            Vector3 direction = directions[index];
                            pixels.Add(new Color(direction.x, direction.y, direction.z, star.mag));
                            Color color = StarColor(star.bv);
                            pixels.Add(new Color(color.r, color.g, color.b, star.id));
                            count++;
                        }
                        if (count > 512)
                            throw new InvalidDataException("A HYG search bucket exceeded the shader bound.");
                        pixels[face * Cells * Cells + y * Cells + x] = new Color(offset, count, 0f, 0f);
                        maxCount = Mathf.Max(maxCount, count);
                    }
            int height = Mathf.NextPowerOfTwo((pixels.Count + DataWidth - 1) / DataWidth);
            pixels.AddRange(new Color[DataWidth * height - pixels.Count]);
            var texture = new Texture2D(DataWidth, height, TextureFormat.RGBAFloat, false, true)
            {
                name = "HYG v4.4 Real Star Buckets",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels(pixels.ToArray());
            texture.Apply(false, false);
            CloudSkyBuilder.EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(texture, DataPath);
            Debug.Log("HYG: " + catalog.stars.Length + " stars, max bucket " + maxCount
                + ", data " + DataWidth + "x" + height);
            return texture;
        }

        private static Color StarColor(float bv)
        {
            // A restrained B-V colour approximation, with unit photopic luminance.
            Color color = bv < 0.35f
                ? Color.Lerp(new Color(0.68f, 0.80f, 1f), new Color(1f, 0.97f, 0.9f),
                    Mathf.InverseLerp(-0.3f, 0.35f, bv))
                : Color.Lerp(new Color(1f, 0.97f, 0.9f), new Color(1f, 0.60f, 0.35f),
                    Mathf.InverseLerp(0.35f, 1.8f, bv));
            float luminance = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
            return color / luminance;
        }

        public static Texture2D BuildGalaxy(bool rebuild = false, bool highResolution = false)
        {
            string targetPath = highResolution ? GalaxyHighPath : GalaxyPath;
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(targetPath);
            if (existing != null && !rebuild)
                return existing;
            string sourcePath = Path.GetFullPath("../RealSkySources/eso0932a.jpg");
            // The validation project and the main project share this bounded source cache.
            if (!File.Exists(sourcePath))
                sourcePath = Path.GetFullPath(".analysis/RealSkySources/eso0932a.jpg");
            if (!File.Exists(sourcePath))
                throw new FileNotFoundException("The ESO source panorama is unavailable.", sourcePath);
            Texture2D source = null, saved = null;
            RenderTexture first = null, second = null;
            Material processor = null;
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                source = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                if (!ImageConversion.LoadImage(source, File.ReadAllBytes(sourcePath)))
                    throw new InvalidDataException("ESO panorama decoding failed.");
                source.wrapModeU = TextureWrapMode.Repeat;
                source.wrapModeV = TextureWrapMode.Clamp;
                source.filterMode = FilterMode.Bilinear;
                int width = highResolution ? source.width : 4096;
                int height = highResolution ? source.height : 2048;
                if (width > 8192 || height > 4096)
                    throw new InvalidDataException("Galaxy input exceeds the bounded processing size.");
                processor = new Material(Shader.Find("Hidden/CloudSky/PrepareGalaxy"));
                ShaderUtil.CompilePass(processor, 0, true);
                if (ShaderUtil.ShaderHasError(processor.shader))
                    throw new InvalidOperationException("Galaxy preprocessing shader failed to compile.");
                first = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                second = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                GL.sRGBWrite = true;
                Graphics.Blit(source, first);
                // Median luminance clipping retains diffuse structure; a narrow
                // reconstruction filter avoids hard edits around removed points.
                for (int pass = 0; pass < 3; ++pass)
                {
                    processor.SetFloat("_Blur", pass >= 1 ? 1f : 0f);
                    processor.SetVector("_Axis", pass == 1
                        ? new Vector4(1f / width, 0f, 0f, 0f)
                        : new Vector4(0f, 1f / height, 0f, 0f));
                    Graphics.Blit(first, second, processor);
                    RenderTexture swap = first; first = second; second = swap;
                }
                RenderTexture.active = first;
                saved = new Texture2D(width, height, TextureFormat.RGB24, false, false);
                saved.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                saved.Apply(false, false);
                Color32[] check = saved.GetPixels32();
                byte minimum = 255, maximum = 0;
                foreach (Color32 pixel in check)
                {
                    minimum = Math.Min(minimum, pixel.r);
                    maximum = Math.Max(maximum, pixel.r);
                }
                if (maximum - minimum < 30)
                    throw new InvalidDataException("Galaxy preprocessing lost the image content.");
                File.WriteAllBytes(targetPath, saved.EncodeToPNG());
                AssetDatabase.ImportAsset(targetPath, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(targetPath);
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = highResolution ? 8192 : 4096;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(targetPath);
            }
            finally
            {
                GL.sRGBWrite = previousSrgb;
                RenderTexture.active = previous;
                if (first != null) RenderTexture.ReleaseTemporary(first);
                if (second != null) RenderTexture.ReleaseTemporary(second);
                if (source != null) Object.DestroyImmediate(source);
                if (saved != null) Object.DestroyImmediate(saved);
                if (processor != null) Object.DestroyImmediate(processor);
            }
        }

        public static Texture2D EnsureNasaGalaxyImported()
        {
            if (!File.Exists(NasaGalaxyPath))
                return null;
            var importer = AssetImporter.GetAtPath(NasaGalaxyPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(NasaGalaxyPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(NasaGalaxyPath) as TextureImporter;
            }
            if (importer != null)
            {
                bool dirty = false;
                if (importer.sRGBTexture) { importer.sRGBTexture = false; dirty = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
                if (importer.wrapModeU != TextureWrapMode.Repeat) { importer.wrapModeU = TextureWrapMode.Repeat; dirty = true; }
                if (importer.wrapModeV != TextureWrapMode.Clamp) { importer.wrapModeV = TextureWrapMode.Clamp; dirty = true; }
                if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; dirty = true; }
                if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    dirty = true;
                }
                if (dirty)
                    importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(NasaGalaxyPath);
        }

        public static void EnsureNightSkyDefaults(CloudSkyProfile profile, bool enableMoon = true)
        {
            if (profile == null)
                return;
            if (profile.MoonAlbedo == null)
                profile.MoonAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(MoonAlbedoPath);
            if (profile.RealStarData == null)
            {
                Texture2D existingStars = AssetDatabase.LoadAssetAtPath<Texture2D>(DataPath);
                profile.RealStarData = existingStars != null ? existingStars : (File.Exists(CatalogPath) ? BuildCatalogData() : null);
            }
            if (profile.GalaxyPanorama == null)
                profile.GalaxyPanorama = AssetDatabase.LoadAssetAtPath<Texture2D>(GalaxyPath);
            EnsureNasaGalaxyImported();

            profile.StarsEnabled = true;
            profile.RealStars = profile.RealStarData != null;
            profile.StarLimitMagnitude = 6.5f;
            profile.StarIntensity = 1.15f;
            profile.StarSize = 0.020f;
            profile.StarScintillation = 0.15f;
            profile.StarsAutomaticVisibility = true;

            profile.GalaxyEnabled = true;
            profile.ObservedGalaxy = true;
            profile.GalaxyIntensity = 1.35f;
            profile.GalaxySaturation = 0.86f;
            profile.GalaxyContrast = 1.05f;
            profile.GalaxyFineDetail = 0.0f;

            // Keep _CLOUDSKY_NIGHT_EFFECTS (heavy 192x4 Aurora + Airglow raymarcher) off unless explicitly requested,
            // so _CLOUDSKY_STAR_BACKGROUND (HYG Constellations + Milky Way + Moon + Night Cloud Dyeing) compiles fast with zero fxc timeout!
            if (!profile.AuroraEnabled)
                profile.NightAtmosphere = false;
            profile.StarCloudIntensity = 1.05f;

            profile.MoonEnabled = enableMoon;
            if (enableMoon)
            {
                profile.MoonColor = new Color(0.76f, 0.86f, 1.00f);
                profile.MoonIntensity = 0.065f;
                profile.MoonDiskIntensity = 3.2f;
                profile.MoonAngularRadius = 0.34f;
                profile.MoonCloudIntensity = 1.65f;
                profile.MoonCycle = 0.48f;
                profile.MoonElevation = 28f;
                profile.MoonAzimuth = 232f;
                profile.MoonPhaseFromSun = false;
                profile.MoonPhaseAngle = 20f;
            }
        }

        public static void Apply(CloudSkyProfile profile, Material material)
        {
            material.SetFloat("_StarSource", profile.RealStars ? 1f : 0f);
            material.SetTexture("_RealStarData", profile.RealStarData);
            material.SetFloat("_StarLimitMagnitude", Mathf.Clamp(profile.StarLimitMagnitude, 0f, 7.5f));
            bool useNasaCleanHdr = profile.GalaxyMapMode == CloudSkyGalaxyMapMode.NasaSvs2020CleanHdr;
            Texture2D nasaTex = useNasaCleanHdr ? EnsureNasaGalaxyImported() : null;
            Texture2D esoTex = profile.GalaxyPanorama != null
                ? profile.GalaxyPanorama
                : AssetDatabase.LoadAssetAtPath<Texture2D>(GalaxyPath);
            if (useNasaCleanHdr && nasaTex != null)
            {
                material.SetFloat("_GalaxySource", 2f);
                material.SetTexture("_ObservedGalaxyTex", nasaTex);
            }
            else
            {
                material.SetFloat("_GalaxySource", 1f);
                material.SetTexture("_ObservedGalaxyTex", esoTex);
            }
            material.SetFloat("_GalaxySaturation", Mathf.Clamp(profile.GalaxySaturation, 0f, 2f));
            material.SetFloat("_GalaxyContrast", Mathf.Clamp(profile.GalaxyContrast, 0.5f, 2f));
            Matrix4x4 equatorial = CloudSkyCelestialClock.GetEquatorialToWorld(profile);
            for (int axis = 0; axis < 3; ++axis)
                material.SetVector("_WorldToEquatorial" + axis, equatorial.GetColumn(axis));
            material.SetFloat("_CelestialMode", (int)profile.SunMode);
            material.SetVector("_CelestialDate", new Vector4(profile.CalendarYear, profile.CalendarMonth,
                profile.CalendarDay, profile.SolarTimeHours));
            material.SetVector("_CelestialObserver", new Vector4(profile.Latitude, profile.Longitude,
                profile.UtcOffsetHours, profile.WorldNorthDegrees));
            material.SetVector("_CelestialExposure", new Vector4(profile.Exposure,
                profile.NightExposure, profile.DayNightExposure ? 1f : 0f, 0f));
        }
    }
}
