Shader "Hidden/CloudSky/EditorTacticalMap"
{
    Properties
    {
        _MainTex ("Paint Mask", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Texture3D _UdsFormationTex;
            Texture3D _UdsCellsTex;
            Texture2D _NnkSupercellCurlTex;
            Texture2D _NnkCloudPaintTex;
            Texture2D _TacticalSceneTex;
            SamplerState sampler_LinearRepeat;
            SamplerState sampler_LinearClamp;

            // View & Paint mapping
            float4 _MapViewRect;          // (viewCenterX, viewCenterZ, viewSpanMeters, paintEnabled)
            float4 _MapViewSpanXZ;        // (spanX, spanZ, 0, 0)
            float4 _NnkCloudPaintMapping; // (paintCenterX, paintCenterZ, paintWorldSize, paintOpacity)
            float4 _CloudFieldParams;     // (baseDensity, cloudsScaleMeters, wCoord, formationMip)
            float4 _CloudMacroParams;     // (macroScale, macroVariation, simplifiedLerp, displayMode: 0=Radar+Paint, 1=CloudOnly, 2=MaskTint)
            float4 _CloudClusterParams;   // (clusterStrength, clusterScaleMeters, viewportPxHeight, 0)
            float4 _CloudDriftXZ;         // (effDriftX, effDriftZ, sunDirX, sunDirZ)
            float4 _SceneMapBounds;       // (sceneCenterX, sceneCenterZ, sceneSpanMeters, hasSceneTex)
            float4 _CbMapParams;          // (cbCenterX, cbCenterZ, cbScaleMeters, cbCoverage)
            float4 _CamAndHorizon;        // (camX, camZ, maxCloudDistMeters, cloudBaseAlt)

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float EvalCloudCoverageAt(float2 worldXZ, float pxWorld, out float3 outPaintMask, out bool inPaintBounds)
            {
                float2 paintUV = (worldXZ - _NnkCloudPaintMapping.xy) / max(_NnkCloudPaintMapping.z, 100.0) + 0.5;
                inPaintBounds = all(paintUV >= 0.0) && all(paintUV <= 1.0);
                outPaintMask = 0.0;
                if (inPaintBounds)
                {
                    outPaintMask = saturate(_NnkCloudPaintTex.SampleLevel(sampler_LinearClamp, paintUV, 0.0).rgb);
                }

                float cloudsScale = max(_CloudFieldParams.y, 100.0);
                float2 cloudUV = (worldXZ + _CloudDriftXZ.xy) / cloudsScale;
                float wCoord = _CloudFieldParams.z;
                float texelMeters = cloudsScale / 256.0;
                float footprintMip = log2(max(pxWorld / max(texelMeters, 1.0), 1.0));
                float mip = clamp(max(_CloudFieldParams.w, footprintMip + 0.75), 0.65, 3.4);

                float4 formSample = _UdsFormationTex.SampleLevel(sampler_LinearRepeat, float3(cloudUV, wCoord), mip);

                float invMacroScale = 1.0 / max(_CloudMacroParams.x, 0.1);
                float2 pA = frac(cloudUV * invMacroScale) * 6.2831853;
                float2 rotUV = float2(
                    cloudUV.x * 0.819152 - cloudUV.y * 0.573576,
                    cloudUV.x * 0.573576 + cloudUV.y * 0.819152);
                float2 pB = frac(rotUV * (invMacroScale * 0.618034)) * 6.2831853;
                float macroWave = sin(pA.x) * sin(pA.y) * 0.55 + sin(pB.x + 1.3) * cos(pB.y - 0.7) * 0.45;

                // Dual-scale golden-ratio weather continent modulation (matches CloudSkyUdsDensity.cginc clusterRegion + broad weather fronts)
                float cScale = max(_CloudClusterParams.y, 18000.0);
                float2 driftWorld = worldXZ + _CloudDriftXZ.xy;
                float c1 = _NnkSupercellCurlTex.SampleLevel(sampler_LinearRepeat, driftWorld / cScale, 1.0).b;
                float2 cRot = float2(driftWorld.x * 0.798635 - driftWorld.y * 0.601815,
                                     driftWorld.x * 0.601815 + driftWorld.y * 0.798635);
                float c2 = _NnkSupercellCurlTex.SampleLevel(sampler_LinearRepeat, cRot / (cScale * 1.618), 1.0).b;
                float cField = saturate(c1 * 0.62 + c2 * 0.38);
                float baseDensity = _CloudFieldParams.x;
                float clusterGate = saturate((baseDensity + 0.18) / 0.16)
                    * (1.0 - saturate((baseDensity - 1.98) / 0.26))
                    * (1.0 - _CloudMacroParams.z);
                float effCluster = max(_CloudClusterParams.x, 0.28);
                float clusterRegion = (smoothstep(0.26, 0.74, cField) - 0.38) * 1.65 * effCluster * clusterGate;

                float macroGate = saturate((baseDensity + 0.02) / 0.34) * (1.0 - saturate((baseDensity - 2.01) / 0.24));
                float finalDensity = baseDensity + macroWave * _CloudMacroParams.y * macroGate * (1.0 - _CloudMacroParams.z) + clusterRegion;

                if (_MapViewRect.w > 0.5 && inPaintBounds)
                {
                    float3 pm = outPaintMask * saturate(_NnkCloudPaintMapping.w);
                    finalDensity = lerp(finalDensity, -0.20, pm.r);
                    finalDensity = lerp(finalDensity, 1.45, pm.g);
                    finalDensity = lerp(finalDensity, 3.00, pm.b);
                }
                finalDensity = clamp(finalDensity, -0.20, 3.00);

                float oneMinusD = max(1.0 - finalDensity / 6.5, 0.0);
                float densityThreshold = oneMinusD * oneMinusD * oneMinusD - 0.25;
                float rawCov = formSample.r - densityThreshold;

                // Filter 3DCells erosion smoothly with zoom level so wide views stay silky & close-ups show crisp puffs
                float cellMip = clamp(log2(max(pxWorld / 24.0, 1.0)), 0.5, 3.5);
                float nearCellWeight = (1.0 - smoothstep(120.0, 420.0, pxWorld)) * (1.0 - _CloudMacroParams.z);
                float3 cellUVW = float3(driftWorld / 3800.0, 0.35);
                float cellR = _UdsCellsTex.SampleLevel(sampler_LinearRepeat, cellUVW, cellMip).r;
                float sculpted = rawCov - (1.0 - cellR) * 0.065 * nearCellWeight;

                float normCloud = smoothstep(0.0, max(1.0 - densityThreshold, 0.14) * 0.52, sculpted);

                // Supercell Anvil footprint overlay if active
                if (_CbMapParams.w > 0.005)
                {
                    float2 dCb = (worldXZ - _CbMapParams.xy) / max(_CbMapParams.z * 0.42, 2000.0);
                    float rCb = length(dCb);
                    float cbEnv = saturate(1.0 - smoothstep(0.35, 1.0, rCb)) * saturate(_CbMapParams.w * 1.35);
                    normCloud = max(normCloud, cbEnv * 0.92);
                }
                return normCloud;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 viewSpanXZ = max(_MapViewSpanXZ.xy, float2(100.0, 100.0));
                float viewSpan = viewSpanXZ.y;
                float2 worldXZ = _MapViewRect.xy + (i.uv - 0.5) * viewSpanXZ;

                // 1. Sleek Dark Cartographic Base (Tactical Slate Navy + Top-Down World Scene Blueprint)
                float2 radialUV = (i.uv - 0.5) * 2.0;
                float radialR2 = dot(radialUV, radialUV);
                float3 baseMap = lerp(float3(0.068, 0.098, 0.145), float3(0.042, 0.062, 0.096), saturate(radialR2 * 0.65));

                // Blend real top-down scene geometry blueprint first so tactical grid lines remain continuous on top!
                if (_SceneMapBounds.w > 0.5)
                {
                    float2 sceneUV = (worldXZ - _SceneMapBounds.xy) / max(_SceneMapBounds.z, 10.0) + 0.5;
                    if (all(sceneUV > 0.002) && all(sceneUV < 0.998))
                    {
                        float boundsFade = smoothstep(0.002, 0.055, min(min(sceneUV.x, 1.0 - sceneUV.x), min(sceneUV.y, 1.0 - sceneUV.y)));
                        float3 clearKey = float3(0.012, 0.018, 0.028);
                        float4 sc = _TacticalSceneTex.SampleLevel(sampler_LinearClamp, sceneUV, 0.0);
                        float geoHere = saturate(max(sc.a, length(sc.rgb - clearKey) * 14.0));
                        float2 texel = float2(1.0 / 512.0, 1.0 / 512.0);
                        float4 sR = _TacticalSceneTex.SampleLevel(sampler_LinearClamp, sceneUV + float2(texel.x, 0.0), 0.0);
                        float4 sU = _TacticalSceneTex.SampleLevel(sampler_LinearClamp, sceneUV + float2(0.0, texel.y), 0.0);
                        float gR = saturate(max(sR.a, length(sR.rgb - clearKey) * 14.0));
                        float gU = saturate(max(sU.a, length(sU.rgb - clearKey) * 14.0));
                        float silEdge = saturate((abs(geoHere - gR) + abs(geoHere - gU)) * 2.2
                                               + (length(sc.rgb - sR.rgb) + length(sc.rgb - sU.rgb)) * 1.6 * geoHere) * boundsFade;

                        if (geoHere > 0.02)
                        {
                            float luma = dot(sc.rgb, float3(0.299, 0.587, 0.114));
                            float3 topoLand = lerp(float3(0.10, 0.16, 0.21), float3(0.20, 0.31, 0.35), saturate(luma * 1.6));
                            topoLand = lerp(topoLand, sc.rgb * 0.50 + topoLand * 0.55, 0.40);
                            baseMap = lerp(baseMap, topoLand, saturate(geoHere * 0.62 * boundsFade));
                        }
                        // Crisp architectural / shoreline contour highlight
                        baseMap += float3(0.26, 0.62, 0.78) * (silEdge * 0.44);
                    }
                }

                // Multi-scale dynamic tactical grid (adapts cleanly to zoom level!)
                float logStep = floor(log10(max(viewSpan * 0.18, 10.0)));
                float majorStep = pow(10.0, logStep);
                float minorStep = majorStep * 0.2;
                float pxWorld = viewSpan / max(_CloudClusterParams.z, 384.0);

                float2 minorDist = abs(frac(worldXZ / minorStep + 0.5) - 0.5) * minorStep;
                float minorLine = 1.0 - smoothstep(0.0, pxWorld * 1.35, min(minorDist.x, minorDist.y));
                float2 majorDist = abs(frac(worldXZ / majorStep + 0.5) - 0.5) * majorStep;
                float majorLine = 1.0 - smoothstep(0.0, pxWorld * 1.65, min(majorDist.x, majorDist.y));

                baseMap += float3(0.10, 0.18, 0.28) * (minorLine * 0.16 + majorLine * 0.34);

                // 2. Paintable Zone Boundary Subtle Frame
                float2 pUV = (worldXZ - _NnkCloudPaintMapping.xy) / max(_NnkCloudPaintMapping.z, 100.0) + 0.5;
                float2 pBorderDist = abs(pUV - 0.5);
                float boxMax = max(pBorderDist.x, pBorderDist.y);
                float paintBoxEdge = (1.0 - smoothstep(0.0, pxWorld / max(_NnkCloudPaintMapping.z, 100.0) * 2.2, abs(boxMax - 0.5)));
                float dash = step(0.45, frac((worldXZ.x + worldXZ.y) / max(pxWorld * 14.0, 1.0)));
                baseMap = lerp(baseMap, float3(0.32, 0.74, 0.96), paintBoxEdge * dash * 0.55);
                if (boxMax > 0.5)
                    baseMap *= 0.82; // gently dim area outside current paint canvas span

                // 3. Evaluate Live Meteorological Cloud Field + Directional Solar Cloud Shadow & Relief!
                float3 paintMask;
                bool inPaint;
                float cloudCov = EvalCloudCoverageAt(worldXZ, pxWorld, paintMask, inPaint);

                float2 sunXZ = _CloudDriftXZ.zw;
                float sunLen = length(sunXZ);
                sunXZ = (sunLen > 1e-4) ? (sunXZ / sunLen) : float2(0.707, 0.707);

                // Cast soft cloud drop-shadow onto tactical terrain map
                float3 dummyP;
                bool dummyIn;
                float shadowProbeDist = clamp(viewSpan * 0.012, 180.0, 1400.0);
                float shadowCloud = EvalCloudCoverageAt(worldXZ + sunXZ * shadowProbeDist, pxWorld, dummyP, dummyIn);
                float groundShadow = saturate(shadowCloud * 0.85) * (1.0 - cloudCov * 0.75);
                baseMap *= lerp(1.0, 0.58, groundShadow);

                // Sunlit 3D cloud-crown bevel relief on the map
                float reliefStep = clamp(viewSpan * 0.006, 90.0, 750.0);
                float sunSideCov = EvalCloudCoverageAt(worldXZ + sunXZ * reliefStep, pxWorld, dummyP, dummyIn);
                float bevel = clamp((cloudCov - sunSideCov) * 2.2, -0.42, 0.62);

                float displayMode = _CloudMacroParams.w; // 0: Integrated Weather Map, 1: Pure Natural+Paint Cloud, 2: Tactical Zone Tint

                // Pearlescent satellite cloud palette (bright sunlit cream-white crowns -> cool cerulean-slate cores)
                float thickStorm = saturate((cloudCov - 0.58) / 0.42);
                float3 cloudLit = float3(0.95, 0.97, 1.00);
                float3 cloudCore = lerp(float3(0.68, 0.77, 0.88), float3(0.36, 0.45, 0.60), thickStorm);
                float3 cloudRGB = lerp(cloudCore, cloudLit, saturate(0.56 + bevel));

                // Subtle meteorological isobar contour lines on dense storm cores
                float isoWave = abs(frac(cloudCov * 5.0) - 0.5);
                float isobar = (1.0 - smoothstep(0.0, 0.07, isoWave)) * smoothstep(0.45, 0.82, cloudCov);
                cloudRGB = lerp(cloudRGB, float3(0.56, 0.84, 1.00), isobar * 0.22);

                float cloudAlpha = smoothstep(0.02, 0.42, cloudCov) * 0.88;
                float3 color = (displayMode > 1.5) ? baseMap : lerp(baseMap, cloudRGB, cloudAlpha);

                // 4. Elegant Tactical Brush Zone Highlights (refined meteorological tint, NEVER harsh neon RGB!)
                if (inPaint && (_MapViewRect.w > 0.5 || displayMode > 1.5))
                {
                    float overlayStrength = (displayMode > 1.5) ? 0.68 : 0.24;
                    // Clear-sky zone: warm sunlit azure window glow + crisp subtle contour
                    if (paintMask.r > 0.01)
                    {
                        float rEdge = (1.0 - smoothstep(0.0, 0.08, abs(paintMask.r - 0.35))) * 0.45;
                        color = lerp(color, float3(0.18, 0.58, 0.86), paintMask.r * overlayStrength * 0.55);
                        color += float3(0.98, 0.82, 0.38) * (rEdge * 0.55);
                    }
                    // Cumulus belt zone: soft emerald-cyan outline glow
                    if (paintMask.g > 0.01 && displayMode > 1.5)
                    {
                        color = lerp(color, float3(0.30, 0.86, 0.66), paintMask.g * 0.52);
                    }
                    // Heavy storm zone: subtle amber-violet storm cell radar tint
                    if (paintMask.b > 0.01)
                    {
                        float bEdge = (1.0 - smoothstep(0.0, 0.08, abs(paintMask.b - 0.40))) * 0.45;
                        color = lerp(color, float3(0.38, 0.46, 0.88), paintMask.b * (displayMode > 1.5 ? 0.60 : 0.18));
                        color += float3(0.58, 0.72, 1.00) * (bEdge * 0.35);
                    }
                }

                // 5. Max Cloud Horizon Circle (Subtle Golden Radar Perimeter around Camera)
                float camDist = length(worldXZ - _CamAndHorizon.xy);
                float maxDist = max(_CamAndHorizon.z, 12000.0);
                float horizRing = 1.0 - smoothstep(0.0, pxWorld * 2.0, abs(camDist - maxDist));
                color = lerp(color, float3(0.96, 0.78, 0.34), horizRing * 0.48);
                if (camDist > maxDist)
                    color *= 0.76;

                return float4(saturate(color), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
