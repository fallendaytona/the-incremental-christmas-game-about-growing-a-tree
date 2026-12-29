Shader "ChristmasTree/Outline"
{
    Properties { _Color ("Color", Color) = (0.86, 0.74, 0.46, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END

            float4 vert(float4 v : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(v.xyz);
                float width = 0.0011 * min(distance(world, _WorldSpaceCameraPos), 32);
                return TransformWorldToHClip(world + TransformObjectToWorldNormal(n) * width);
            }

            float4 frag() : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
