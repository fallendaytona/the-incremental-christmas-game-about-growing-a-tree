// Additive light: soft particles, halos and light cones. Vertex colour times tint. Fades near geometry and near the eye.
Shader "ChristmasTree/Glow"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Shape", 2D) = "white" {}
        [HDR] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Cone ("Light cone: fade at the edges and along V", Range(0, 1)) = 0
        [Enum(Additive, 1, Alpha, 10)] _DstBlend ("Blend", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Cone;
                float _DstBlend;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 position : SV_POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };

            Varyings Vertex(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.colour = v.colour;
                o.uv = v.uv;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.colour * _Tint;
                float eye = LinearEyeDepth(i.world, GetWorldToViewMatrix());
                float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.position)), _ZBufferParams);
                c.a *= saturate((behind - eye) * 2.5) * saturate((eye - 0.15) * 1.5);
                if (_Cone > 0)
                {
                    float facing = abs(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world)));
                    c.a *= facing * facing * i.uv.y * i.uv.y * _Cone;
                }
                return c;
            }
            ENDHLSL
        }
    }
}
