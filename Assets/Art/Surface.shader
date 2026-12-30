// One shader for every model. Colour, texture layer and material values come from the vertices (see Paint in MeshBuilder.cs).
Shader "ChristmasTree/Surface"
{
    Properties
    {
        [NoScaleOffset] _Colours ("Colour and roughness layers", 2DArray) = "" {}
        [NoScaleOffset] _Normals ("Normal layers", 2DArray) = "" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _GlowScale ("Glow scale", Float) = 1
        _Rim ("Rim light", Color) = (0, 0, 0, 1)
        _World ("Grain stays with the world", Float) = 0
        _Melts ("Sinks away beside fires", Float) = 0
    }

    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _Tint;
        float4 _Rim;
        float _GlowScale;
        float _World;
        float _Melts;
    CBUFFER_END

    // The fires that burn: place (x, z) and reach, filled by Fires.
    float4 _Thaws[160];
    float _ThawCount;

    TEXTURE2D_ARRAY(_Colours); SAMPLER(sampler_Colours);
    TEXTURE2D_ARRAY(_Normals); SAMPLER(sampler_Normals);

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 colour : COLOR;
        float4 surface : TEXCOORD0; // layer, detail, scale, smoothness
        float4 more : TEXCOORD1;    // metal, glow, frost
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
        float3 normalWS : TEXCOORD1;
        float3 local : TEXCOORD2;   // object position in metres, so the grain sticks to moving things
        float3 normalOS : TEXCOORD3;
        float4 colour : TEXCOORD4;
        nointerpolation float4 surface : TEXCOORD5;
        nointerpolation float3 more : TEXCOORD6;
        UNITY_VERTEX_INPUT_INSTANCE_ID
        UNITY_VERTEX_OUTPUT_STEREO
    };

    float3 ObjectScale()
    {
        float4x4 m = GetObjectToWorldMatrix();
        return float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
    }

    Varyings Vertex(Attributes v)
    {
        Varyings o = (Varyings)0;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_TRANSFER_INSTANCE_ID(v, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
        // The banks of the avenues would lie across a thaw: they sink to the road beside a fire.
        if (_Melts > 0)
            for (int t = 0; t < (int)_ThawCount; t++)
                o.positionWS.y = lerp(min(o.positionWS.y, 0.004), o.positionWS.y, smoothstep(1.15, 1.4, distance(o.positionWS.xz, _Thaws[t].xy) / _Thaws[t].z));
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(v.normalOS);
        o.normalOS = v.normalOS;
        o.local = lerp(v.positionOS.xyz * ObjectScale(), o.positionWS, _World);
        o.colour = float4(SRGBToLinear(v.colour.rgb), 1);
        o.surface = v.surface;
        o.more = v.more.xyz;
        return o;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            // Average colour and roughness of each layer, measured when the arrays were packed.
            static const float4 Average[12] =
            {
                float4(0.385, 0.384, 0.395, 0.80), float4(0.139, 0.139, 0.128, 0.83), float4(0.479, 0.471, 0.430, 0.52), float4(0.078, 0.053, 0.039, 0.74),
                float4(0.135, 0.085, 0.048, 0.71), float4(0.081, 0.067, 0.052, 0.84), float4(0.180, 0.076, 0.033, 0.87), float4(0.119, 0.106, 0.068, 0.52),
                float4(0.018, 0.045, 0.071, 0.28), float4(0.183, 0.153, 0.118, 0.66), float4(0.646, 0.646, 0.646, 0.93), float4(0.465, 0.465, 0.465, 0.80)
            };

            float4 Colours(float2 uv, float layer) { return SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, uv, layer); }
            float2 Bump(float2 uv, float layer) { return SAMPLE_TEXTURE2D_ARRAY(_Normals, sampler_Normals, uv, layer).xy * 2 - 1; }
            float3 Hash(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }

            half4 Fragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 no = normalize(i.normalOS + float3(0, 1e-5, 0)), view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float layer = round(i.surface.x), detail = i.surface.y;
                float3 p = i.local * abs(i.surface.z);
                // A negative scale: the cloth hangs along Z, as on a sleeve.
                float2 side = i.surface.z < 0 ? p.yz : p.zy;
                float3 w = pow(abs(no), 6); w /= w.x + w.y + w.z;

                // Projected from three sides, so no model needs texture coordinates.
                float4 tex = Colours(side, layer) * w.x + Colours(p.xz, layer) * w.y + Colours(p.xy, layer) * w.z;
                float2 bx = Bump(side, layer), by = Bump(p.xz, layer), bz = Bump(p.xy, layer);
                if (i.surface.z < 0) bx = bx.yx;
                float3 bump = float3(0, bx.y, bx.x) * w.x + float3(by.x, 0, by.y) * w.y + float3(bz.x, bz.y, 0) * w.z;
                float3 n = normalize(TransformObjectToWorldNormal(normalize(no + bump * detail * 0.7)));
                float3 smoothN = normalize(i.normalWS + float3(0, 1e-5, 0));

                float3 grain = clamp(tex.rgb / Average[layer].rgb, 0, 2.2);
                // Mostly brightness: the tint decides the colour.
                grain = lerp(dot(grain, float3(0.3, 0.5, 0.2)).xxx, grain, 0.35);
                float3 albedo = i.colour.rgb * _Tint.rgb * lerp(1, grain, detail);
                float smoothness = saturate(i.surface.w * lerp(1, 1 + (Average[layer].a - tex.a) * 1.6, saturate(detail * 2)));

                // Settled snow.
                float frost = 0;
                if (i.more.z > 0)
                {
                    float4 snow = Colours(i.positionWS.xz * 0.45, 0);
                    frost = smoothstep(0.5, 0.72, smoothN.y + (tex.g / Average[layer].g - 1) * 0.12 + max(0, i.more.z - 1)) * saturate(i.more.z);
                    albedo = lerp(albedo, float3(0.80, 0.86, 0.94) * lerp(1, snow.rgb / Average[0].rgb, 0.3), frost);
                    smoothness = lerp(smoothness, 0.25, frost);
                    n = normalize(lerp(n, smoothN + float3(1, 0, 0) * Bump(i.positionWS.xz * 0.45, 0).x * 0.3 + float3(0, 0, 1) * Bump(i.positionWS.xz * 0.45, 0).y * 0.3, frost));
                }

                float3 glow = i.colour.rgb * _Tint.rgb * i.more.y * _GlowScale;
                float rim = pow(1 - saturate(dot(n, view)), 3);
                glow += _Rim.rgb * rim;

                // Where the surface turns quickly within a pixel, highlights are spread out. Otherwise they sparkle and crawl.
                float3 nx = ddx(n), ny = ddy(n);
                float rough = 1 - smoothness;
                smoothness = 1 - sqrt(sqrt(saturate(rough * rough * rough * rough + min(0.5 * (dot(nx, nx) + dot(ny, ny)), 0.2))));

                // Snow glitters close to the eye.
                float away = distance(i.positionWS, _WorldSpaceCameraPos);
                float isSnow = max(layer < 1.5 && i.surface.w < 0.6 ? 1 : 0, frost);
                if (isSnow > 0 && away < 9)
                {
                    float3 h = Hash(floor(i.local * 130));
                    float glint = smoothstep(0.984, 1, dot(normalize(h * 2 - 1), view)) * (1 - away / 9) * 0.6;
                    glow += glint * isSnow * float3(0.9, 1.1, 1.5);
                }

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = n;
                input.viewDirectionWS = view;
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS, false);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.bakedGI = SampleSH(n);
                input.shadowMask = 1;
                input.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(albedo);
                s.metallic = i.more.x * (1 - frost);
                s.smoothness = smoothness;
                s.occlusion = 1;
                s.emission = glow;
                s.alpha = 1;

                float4 colour = UniversalFragmentPBR(input, s, false, true, false, false, true, false, true);
                // Where the moon is blocked, the snow gets darker but keeps its colour. Lamplight alone would turn every shadow into an orange stain.
                Light moon = GetMainLight(input.shadowCoord, i.positionWS, input.shadowMask, true, false);
                float3 lit = colour.rgb + s.albedo * moon.color * saturate(dot(n, moon.direction)) * (1 - moon.shadowAttenuation);
                colour.rgb = lerp(colour.rgb, lit * Luminance(colour.rgb) / max(Luminance(lit), 1e-4), 0.85);
                colour.rgb = ClampExposed(input.preExposureMultiplier * BlendDistanceFog(colour.rgb, i.positionCS));
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVertex(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = TransformObjectToWorld(v.positionOS.xyz), normal = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 light = normalize(_LightPosition - world);
                #else
                float3 light = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, light)));
            }

            half4 ShadowFragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            float DepthFragment(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            half4 NormalsFragment(Varyings i) : SV_Target { return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0); }
            ENDHLSL
        }
    }
}
