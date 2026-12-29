Shader "ChristmasTree/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(float4 v : POSITION)
            {
                v2f o;
                o.pos = TransformObjectToHClip(v.xyz);
                o.dir = v.xyz;
                return o;
            }

            float hash(float3 p) { return frac(sin(dot(p, float3(12.99, 78.23, 37.72))) * 43758.55); }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                float3 col = lerp(float3(0.10, 0.12, 0.23), float3(0.035, 0.055, 0.15), smoothstep(0.0, 0.28, up));
                col = lerp(col, float3(0.008, 0.012, 0.05), smoothstep(0.2, 0.9, up));
                col += float3(0.16, 0.08, 0.05) * exp(-abs(d.y) * 9.0) * (0.6 + 0.4 * d.x);

                float3 cell = floor(d * 90.0);
                float star = step(0.9965, hash(cell));
                float3 centre = (cell + 0.5) / 90.0;
                star *= smoothstep(0.006, 0.001, length(d - normalize(centre)));
                col += star * smoothstep(0.08, 0.35, up) * 0.9;

                float a = atan2(d.x, d.z);
                float band = 0.38 + 0.07 * sin(a * 3.0 + _Time.y * 0.05) + 0.03 * sin(a * 7.0 - _Time.y * 0.08);
                float curtain = exp(-pow((d.y - band) * 9.0, 2.0)) * (0.5 + 0.5 * sin(a * 40.0 + sin(a * 9.0) * 4.0) * 0.5);
                col += lerp(float3(0.05, 0.45, 0.32), float3(0.25, 0.12, 0.45), saturate((d.y - band) * 6.0 + 0.4)) * curtain * 0.55;
                return float4(col, 1);
            }
            ENDHLSL
        }
    }
}
