using System;
using System.Threading.Tasks;
using UnityEngine;

namespace CloudSky.Editor
{
    public sealed class AtmosphereLuts
    {
        public Texture2D Transmittance;
        public Texture2D MultipleScattering;

        internal Vector3[] TransmittancePixels;
        internal Vector3[] MultipleScatteringPixels;
    }

    public static class AtmosphereBaker
    {
        public const int TransmittanceWidth = 256;
        public const int TransmittanceHeight = 128;
        public const int MultipleScatteringWidth = 32;
        public const int MultipleScatteringHeight = 32;
        public const int SkyViewWidth = 256;
        public const int SkyViewHeight = 128;

        private const float PlanetRadius = 6360f;
        private const float AtmosphereRadius = 6460f;
        private const float AtmosphereHeight = AtmosphereRadius - PlanetRadius;
        private const float MieScattering = 0.003996f;
        private const float MieExtinction = 0.004440f;
        private const int TransmittanceSteps = 96;
        private const int MultipleScatteringDirections = 16;
        private const int MultipleScatteringSteps = 24;
        private const int SkyViewSteps = 40;
        private const float IsotropicPhase = 1f / (4f * Mathf.PI);
        private static readonly Vector3 Rayleigh = new Vector3(0.005802f, 0.013558f, 0.033100f);
        private static readonly Vector3 Ozone = new Vector3(0.000650f, 0.001881f, 0.000085f);
        private static readonly Vector3 MultipleScatteringGroundAlbedo = new Vector3(0.1f, 0.1f, 0.1f);

        private struct Medium
        {
            public Vector3 Scattering;
            public Vector3 Extinction;
            public Vector3 Rayleigh;
            public float Mie;
        }

        public static AtmosphereLuts Bake()
        {
            var transmittance = new Vector3[TransmittanceWidth * TransmittanceHeight];
            Parallel.For(0, TransmittanceHeight, y =>
            {
                float height = AtmosphereHeight * y / (TransmittanceHeight - 1f);
                for (int x = 0; x < TransmittanceWidth; ++x)
                {
                    float mu = 2f * x / (TransmittanceWidth - 1f) - 1f;
                    transmittance[y * TransmittanceWidth + x] = IntegrateTransmittance(height, mu);
                }
            });

            var multipleScattering = new Vector3[MultipleScatteringWidth * MultipleScatteringHeight];
            Parallel.For(0, MultipleScatteringHeight, y =>
            {
                float height = AtmosphereHeight * y / (MultipleScatteringHeight - 1f);
                height = Mathf.Clamp(height, 0.001f, 99.999f);
                for (int x = 0; x < MultipleScatteringWidth; ++x)
                {
                    float sunMu = 2f * x / (MultipleScatteringWidth - 1f) - 1f;
                    multipleScattering[y * MultipleScatteringWidth + x] =
                        IntegrateMultipleScattering(height, sunMu, transmittance);
                }
            });

            return new AtmosphereLuts
            {
                Transmittance = CreateTexture("Atmosphere_Transmittance",
                    TransmittanceWidth, TransmittanceHeight, transmittance),
                MultipleScattering = CreateTexture("Atmosphere_MultipleScattering",
                    MultipleScatteringWidth, MultipleScatteringHeight, multipleScattering),
                TransmittancePixels = transmittance,
                MultipleScatteringPixels = multipleScattering
            };
        }

        public static Texture2D BakeSkyView(AtmosphereLuts luts, Vector3 sunDirection,
            float observerHeightKm, Color groundAlbedo)
        {
            if (luts == null || luts.Transmittance == null || luts.MultipleScattering == null)
                throw new ArgumentException("Bake atmosphere transmittance and multiple scattering first.", nameof(luts));

            // Unity texture access stays on the editor thread. Worker threads only
            // read arrays and perform independent numerical integration.
            Vector3[] transmittance = luts.TransmittancePixels
                ?? ReadTexture(luts.Transmittance);
            Vector3[] multipleScattering = luts.MultipleScatteringPixels
                ?? ReadTexture(luts.MultipleScattering);
            int transmittanceWidth = luts.Transmittance.width;
            int transmittanceHeight = luts.Transmittance.height;
            int multipleWidth = luts.MultipleScattering.width;
            int multipleHeight = luts.MultipleScattering.height;
            sunDirection = sunDirection.sqrMagnitude > 1e-8f
                ? sunDirection.normalized : new Vector3(0f, 0.5f, 0.8660254f);
            observerHeightKm = Mathf.Clamp(observerHeightKm, 0.001f, 99f);
            var albedo = new Vector3(Mathf.Clamp01(groundAlbedo.r),
                Mathf.Clamp01(groundAlbedo.g), Mathf.Clamp01(groundAlbedo.b));
            var sunHorizontal = new Vector3(sunDirection.x, 0f, sunDirection.z);
            sunHorizontal = sunHorizontal.sqrMagnitude > 1e-8f
                ? sunHorizontal.normalized : Vector3.forward;
            var horizontalRight = new Vector3(sunHorizontal.z, 0f, -sunHorizontal.x);
            var sky = new Vector3[SkyViewWidth * SkyViewHeight];
            int skyRows = SkyViewHeight / 2;
            float observerRadius = PlanetRadius + observerHeightKm;
            float horizonMu = -Mathf.Sqrt(observerHeightKm * (2f * PlanetRadius + observerHeightKm))
                / observerRadius;
            float horizonZenith = Mathf.Acos(horizonMu);

            Parallel.For(0, SkyViewHeight, y =>
            {
                bool groundRay = y >= skyRows;
                float coordinate = groundRay
                    ? (float)(y - skyRows) / (SkyViewHeight - skyRows - 1)
                    : (float)y / (skyRows - 1);
                float zenith = groundRay
                    ? horizonZenith + (Mathf.PI - horizonZenith) * coordinate * coordinate
                    : horizonZenith * (1f - (1f - coordinate) * (1f - coordinate));
                float horizontalLength = Mathf.Sin(zenith);
                float vertical = Mathf.Cos(zenith);
                for (int x = 0; x < SkyViewWidth; ++x)
                {
                    float azimuth = Mathf.PI * x / (SkyViewWidth - 1f);
                    Vector3 horizontal = sunHorizontal * Mathf.Cos(azimuth)
                        + horizontalRight * Mathf.Sin(azimuth);
                    Vector3 direction = horizontal * horizontalLength + Vector3.up * vertical;
                    sky[y * SkyViewWidth + x] = IntegrateSky(direction, sunDirection,
                        observerHeightKm, groundRay, albedo, transmittance, transmittanceWidth,
                        transmittanceHeight, multipleScattering, multipleWidth, multipleHeight);
                }
            });

            return CreateTexture("Atmosphere_SkyView", SkyViewWidth, SkyViewHeight, sky);
        }

        private static Texture2D CreateTexture(string name, int width, int height, Vector3[] source)
        {
            var pixels = new Color[source.Length];
            for (int i = 0; i < pixels.Length; ++i)
                pixels[i] = new Color(source[i].x, source[i].y, source[i].z, 1f);
            var texture = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0
            };
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Vector3[] ReadTexture(Texture2D texture)
        {
            Color[] colors = texture.GetPixels();
            var pixels = new Vector3[colors.Length];
            for (int i = 0; i < pixels.Length; ++i)
                pixels[i] = new Vector3(colors[i].r, colors[i].g, colors[i].b);
            return pixels;
        }

        private static Vector3 IntegrateTransmittance(float heightKm, float mu)
        {
            if (PlanetOccludes(heightKm, mu))
                return Vector3.zero;
            var origin = new Vector3(0f, PlanetRadius + Mathf.Max(heightKm, 0.001f), 0f);
            var direction = new Vector3(Mathf.Sqrt(Mathf.Max(1f - mu * mu, 0f)), mu, 0f);
            float distance = RayExit(origin, direction, AtmosphereRadius);
            float stepLength = distance / TransmittanceSteps;
            Vector3 opticalDepth = Vector3.zero;
            for (int i = 0; i < TransmittanceSteps; ++i)
            {
                Vector3 position = origin + direction * ((i + 0.5f) * stepLength);
                Medium medium = EvaluateMedium(position.magnitude - PlanetRadius);
                opticalDepth += medium.Extinction * stepLength;
            }
            return ExpNegative(opticalDepth);
        }

        private static Vector3 IntegrateMultipleScattering(float heightKm, float sunMu,
            Vector3[] transmittance)
        {
            var origin = new Vector3(0f, PlanetRadius + heightKm, 0f);
            var sunDirection = new Vector3(Mathf.Sqrt(Mathf.Max(1f - sunMu * sunMu, 0f)), sunMu, 0f);
            Vector3 meanLuminance = Vector3.zero;
            Vector3 meanFeedback = Vector3.zero;
            const float goldenAngle = 2.39996322972865332f;

            for (int sample = 0; sample < MultipleScatteringDirections; ++sample)
            {
                float y = 1f - 2f * (sample + 0.5f) / MultipleScatteringDirections;
                float radial = Mathf.Sqrt(Mathf.Max(1f - y * y, 0f));
                float phi = sample * goldenAngle;
                var direction = new Vector3(radial * Mathf.Cos(phi), y, radial * Mathf.Sin(phi));
                float rayLength = RayExit(origin, direction, AtmosphereRadius);
                float groundDistance;
                bool hitsGround = GroundDistance(origin, direction, out groundDistance);
                if (hitsGround)
                    rayLength = Mathf.Min(rayLength, groundDistance);
                float stepLength = rayLength / MultipleScatteringSteps;
                Vector3 viewTransmittance = Vector3.one;
                Vector3 luminance = Vector3.zero;
                Vector3 feedback = Vector3.zero;

                for (int step = 0; step < MultipleScatteringSteps; ++step)
                {
                    Vector3 position = origin + direction * ((step + 0.5f) * stepLength);
                    float radius = position.magnitude;
                    float height = Mathf.Max(radius - PlanetRadius, 0f);
                    float localSunMu = Vector3.Dot(position / radius, sunDirection);
                    Medium medium = EvaluateMedium(height);
                    Vector3 sunTransmittance = SunTransmittance(height, localSunMu,
                        transmittance, TransmittanceWidth, TransmittanceHeight);
                    Vector3 segmentTransmittance = ExpNegative(medium.Extinction * stepLength);
                    Vector3 segmentIntegral = Divide(Vector3.one - segmentTransmittance,
                        Max(medium.Extinction, 1e-7f));
                    Vector3 scatteringIntegral = Multiply(medium.Scattering, segmentIntegral);
                    feedback += Multiply(viewTransmittance, scatteringIntegral);
                    luminance += Multiply(Multiply(viewTransmittance, scatteringIntegral),
                        sunTransmittance) * IsotropicPhase;
                    viewTransmittance = Multiply(viewTransmittance, segmentTransmittance);
                }

                if (hitsGround)
                {
                    Vector3 normal = (origin + direction * rayLength).normalized;
                    float groundSunMu = Vector3.Dot(normal, sunDirection);
                    Vector3 groundDirect = SunTransmittance(0.001f, groundSunMu,
                        transmittance, TransmittanceWidth, TransmittanceHeight)
                        * (Mathf.Max(groundSunMu, 0f) / Mathf.PI);
                    luminance += Multiply(Multiply(viewTransmittance,
                        MultipleScatteringGroundAlbedo), groundDirect);
                    feedback += Multiply(viewTransmittance, MultipleScatteringGroundAlbedo);
                }

                meanLuminance += luminance / MultipleScatteringDirections;
                meanFeedback += feedback / MultipleScatteringDirections;
            }

            // Isotropic higher orders form a geometric series. A lower bound on
            // the denominator keeps the finite quadrature stable near the ground.
            Vector3 denominator = Max(Vector3.one - meanFeedback, 0.02f);
            return Max(Divide(meanLuminance, denominator), 0f);
        }

        private static Vector3 IntegrateSky(Vector3 direction, Vector3 sunDirection,
            float observerHeightKm, bool hitsGround, Vector3 groundAlbedo, Vector3[] transmittance,
            int transmittanceWidth, int transmittanceHeight, Vector3[] multipleScattering,
            int multipleWidth, int multipleHeight)
        {
            var origin = new Vector3(0f, PlanetRadius + observerHeightKm, 0f);
            float rayLength = RayExit(origin, direction, AtmosphereRadius);
            if (hitsGround)
            {
                float groundDistance;
                // The LUT half fixes the tangent ray's side despite floating-point rounding.
                if (!GroundDistance(origin, direction, out groundDistance))
                    groundDistance = Mathf.Max(-Vector3.Dot(origin, direction), 0f);
                rayLength = Mathf.Min(rayLength, groundDistance);
            }
            float cosine = Mathf.Clamp(Vector3.Dot(direction, sunDirection), -1f, 1f);
            float phaseRayleigh = 3f * (1f + cosine * cosine) / (16f * Mathf.PI);
            const float g = 0.8f;
            float phaseMie = 3f * (1f - g * g) * (1f + cosine * cosine)
                / (8f * Mathf.PI * (2f + g * g)
                * Mathf.Pow(Mathf.Max(1f + g * g - 2f * g * cosine, 1e-4f), 1.5f));
            Vector3 radiance = Vector3.zero;
            Vector3 viewTransmittance = Vector3.one;

            for (int step = 0; step < SkyViewSteps; ++step)
            {
                float t0 = (float)step / SkyViewSteps;
                float t1 = (step + 1f) / SkyViewSteps;
                float segmentStart = rayLength * t0 * t0;
                float segmentEnd = rayLength * t1 * t1;
                float stepLength = segmentEnd - segmentStart;
                Vector3 position = origin + direction * ((segmentStart + segmentEnd) * 0.5f);
                float radius = position.magnitude;
                float height = Mathf.Max(radius - PlanetRadius, 0f);
                float sunMu = Vector3.Dot(position / radius, sunDirection);
                Medium medium = EvaluateMedium(height);
                Vector3 sunTransmittance = SunTransmittance(height, sunMu,
                    transmittance, transmittanceWidth, transmittanceHeight);
                Vector3 multiple = SampleLut(multipleScattering, multipleWidth, multipleHeight,
                    sunMu * 0.5f + 0.5f, height / AtmosphereHeight);
                Vector3 directPhase = medium.Rayleigh * phaseRayleigh + Vector3.one * (medium.Mie * phaseMie);
                Vector3 source = Multiply(directPhase, sunTransmittance)
                    + Multiply(medium.Scattering, multiple);
                Vector3 segmentTransmittance = ExpNegative(medium.Extinction * stepLength);
                Vector3 segmentIntegral = Divide(Vector3.one - segmentTransmittance,
                    Max(medium.Extinction, 1e-7f));
                radiance += Multiply(Multiply(viewTransmittance, source), segmentIntegral);
                viewTransmittance = Multiply(viewTransmittance, segmentTransmittance);
            }

            if (hitsGround)
            {
                Vector3 normal = (origin + direction * rayLength).normalized;
                float groundSunMu = Vector3.Dot(normal, sunDirection);
                Vector3 direct = SunTransmittance(0.001f, groundSunMu,
                    transmittance, transmittanceWidth, transmittanceHeight)
                    * (Mathf.Max(groundSunMu, 0f) / Mathf.PI);
                Vector3 ambient = SampleLut(multipleScattering, multipleWidth, multipleHeight,
                    groundSunMu * 0.5f + 0.5f, 0f);
                radiance += Multiply(viewTransmittance, Multiply(groundAlbedo, direct + ambient));
            }
            return Max(radiance, 0f);
        }

        private static Medium EvaluateMedium(float heightKm)
        {
            float height = Mathf.Max(heightKm, 0f);
            float mieDensity = Mathf.Exp(-height / 1.2f);
            Vector3 rayleigh = Rayleigh * Mathf.Exp(-height / 8f);
            float ozoneDensity = Mathf.Clamp01(1f - Mathf.Abs(height - 25f) / 15f);
            return new Medium
            {
                Rayleigh = rayleigh,
                Mie = MieScattering * mieDensity,
                Scattering = rayleigh + Vector3.one * (MieScattering * mieDensity),
                Extinction = rayleigh + Vector3.one * (MieExtinction * mieDensity)
                    + Ozone * ozoneDensity
            };
        }

        private static Vector3 SunTransmittance(float heightKm, float mu,
            Vector3[] pixels, int width, int height)
        {
            return PlanetOccludes(heightKm, mu) ? Vector3.zero
                : SampleLut(pixels, width, height, mu * 0.5f + 0.5f, heightKm / AtmosphereHeight);
        }

        private static bool PlanetOccludes(float heightKm, float mu)
        {
            double radius = PlanetRadius + Math.Max(heightKm, 0.0);
            double ratio = PlanetRadius / radius;
            double horizonMu = -Math.Sqrt(Math.Max(1.0 - ratio * ratio, 0.0));
            return mu < 0f && mu <= horizonMu;
        }

        private static float RayExit(Vector3 origin, Vector3 direction, float radius)
        {
            double b = Vector3.Dot(origin, direction);
            double c = (double)origin.x * origin.x + (double)origin.y * origin.y
                + (double)origin.z * origin.z - (double)radius * radius;
            return (float)Math.Max(0.0, -b + Math.Sqrt(Math.Max(b * b - c, 0.0)));
        }

        private static bool GroundDistance(Vector3 origin, Vector3 direction, out float distance)
        {
            double b = Vector3.Dot(origin, direction);
            double c = (double)origin.x * origin.x + (double)origin.y * origin.y
                + (double)origin.z * origin.z - (double)PlanetRadius * PlanetRadius;
            double discriminant = b * b - c;
            distance = 0f;
            if (b >= 0.0 || discriminant < 0.0)
                return false;
            distance = (float)Math.Max(0.0, -b - Math.Sqrt(discriminant));
            return true;
        }

        private static Vector3 SampleLut(Vector3[] pixels, int width, int height, float u, float v)
        {
            float px = Mathf.Clamp01(u) * (width - 1);
            float py = Mathf.Clamp01(v) * (height - 1);
            int x = (int)px;
            int y = (int)py;
            int x1 = Math.Min(x + 1, width - 1);
            int y1 = Math.Min(y + 1, height - 1);
            float tx = px - x;
            float ty = py - y;
            return Vector3.LerpUnclamped(
                Vector3.LerpUnclamped(pixels[y * width + x], pixels[y * width + x1], tx),
                Vector3.LerpUnclamped(pixels[y1 * width + x], pixels[y1 * width + x1], tx), ty);
        }

        private static Vector3 Multiply(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        }

        private static Vector3 Divide(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
        }

        private static Vector3 Max(Vector3 value, float minimum)
        {
            return new Vector3(Mathf.Max(value.x, minimum),
                Mathf.Max(value.y, minimum), Mathf.Max(value.z, minimum));
        }

        private static Vector3 ExpNegative(Vector3 opticalDepth)
        {
            return new Vector3(Mathf.Exp(-opticalDepth.x),
                Mathf.Exp(-opticalDepth.y), Mathf.Exp(-opticalDepth.z));
        }
    }
}
