using System;
using UnityEngine;

namespace CloudSky.Editor
{
    public enum CloudSkyCloudBodyKind
    {
        Cumulus,
        Cumulonimbus
    }

    [Serializable]
    public sealed class CloudSkyCloudBodyRecipe
    {
        public CloudSkyCloudBodyKind Kind = CloudSkyCloudBodyKind.Cumulus;
        public int Seed = 73021;
        public Vector3 SizeMeters = new Vector3(4200f, 2400f, 3600f);
        [Range(0f, 1f)] public float Development = 0.78f;
        [Range(0f, 1f)] public float Branching = 0.7f;
        [Range(0f, 1f)] public float CrownVariation = 0.75f;
        [Range(0f, 1f)] public float WindShear = 0.25f;
        [Range(0f, 1f)] public float AnvilExpansion = 0.85f;
        [Range(0f, 1f)] public float BaseFlattening = 0.8f;
        [Range(0f, 1f)] public float MediumStrength = 0.65f;
        [Range(0f, 1f)] public float EdgeStrength = 0.35f;
        [Range(0f, 1f)] public float Density = 0.9f;

        public static CloudSkyCloudBodyRecipe CreateCumulus()
        {
            return new CloudSkyCloudBodyRecipe();
        }

        public static CloudSkyCloudBodyRecipe CreateCumulonimbus()
        {
            return new CloudSkyCloudBodyRecipe
            {
                Kind = CloudSkyCloudBodyKind.Cumulonimbus,
                Seed = 91337,
                SizeMeters = new Vector3(17000f, 11500f, 14000f),
                Development = 0.94f,
                Branching = 0.82f,
                CrownVariation = 0.86f,
                WindShear = 0.6f,
                AnvilExpansion = 0.92f,
                BaseFlattening = 0.76f,
                MediumStrength = 0.75f,
                EdgeStrength = 0.35f,
                Density = 0.94f
            };
        }
    }

    public sealed class CloudSkyCloudBody : ScriptableObject
    {
        public const string CoordinateConvention = "Y-up; local [-size/2,+size/2]; voxel centers; X-fastest,Y,Z";
        public Texture3D DensityTexture;
        public Vector3 SizeMeters;
        [TextArea] public string RecipeJson;
        public string ContentHash;
        public int AlgorithmVersion;
        public int Resolution;
        public bool Detailed;

        public Bounds LocalBounds
        {
            get { return new Bounds(Vector3.zero, SizeMeters); }
        }
    }
}
