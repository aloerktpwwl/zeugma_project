Shader "Zeugma/Shallow River"
{
    Properties
    {
        _Wader ("Wader position and strength", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Water Surface"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Wader;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 depth : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float depth : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.depth = input.depth.x;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float depth = saturate(input.depth);
                clip(depth - .001);
                float2 p = input.positionWS.xz;
                float t = _Time.y;
                float waveA = dot(p, float2(12.5, 22.4)) + t*2.7;
                float waveB = dot(p, float2(-23.1, 10.2)) - t*1.8;
                float waveC = dot(p, float2(39.2, -16.5)) + t*3.4;
                float2 tilt = float2(.085,.115)*cos(waveA)
                            + float2(-.077,.042)*cos(waveB)
                            + float2(.034,-.021)*cos(waveC);

                float2 fromWader = p - _Wader.xz;
                float waderDistance = length(fromWader);
                float wake = _Wader.w * smoothstep(.012,.04,waderDistance)
                           * (1-smoothstep(.05,.26,waderDistance));
                float ripplePhase = waderDistance*87.0-t*11.0;
                tilt += fromWader/max(waderDistance,.0001) * (.10*wake*cos(ripplePhase));
                float3 n = normalize(float3(tilt.x,1,tilt.y));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float facing = saturate(dot(n,view));
                float fresnel = .07 + .62*pow(1-facing,4);
                Light sun = GetMainLight();
                float gleam = pow(saturate(dot(n,SafeNormalize(sun.direction+view))), 94);
                float variation = .5 + .24*sin(waveA) + .18*sin(waveB+.9*sin(waveC));
                float3 shallow = float3(.19,.37,.32);
                float3 channel = float3(.035,.245,.30);
                float3 tint = lerp(shallow,channel,smoothstep(.06,.90,depth));
                tint *= lerp(.84,1.19,variation);
                float3 sky = float3(.35,.52,.65);
                float3 color = lerp(tint,sky,fresnel) + gleam*sun.color*.49;
                float ripple = wake * smoothstep(.60,.94,sin(ripplePhase));
                float shoreline = smoothstep(.045,.10,depth)*(1-smoothstep(.13,.27,depth));
                color += float3(.24,.35,.33)*(ripple*.58 + shoreline*variation*.23);
                float opacity = smoothstep(.008,.31,depth)*lerp(.58,.87,depth);
                return half4(color,saturate(opacity+fresnel*.22*smoothstep(.01,.22,depth)));
            }
            ENDHLSL
        }
    }
}
