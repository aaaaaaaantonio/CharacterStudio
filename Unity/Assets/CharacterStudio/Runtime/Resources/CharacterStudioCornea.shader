Shader "Hidden/CharacterStudio/Cornea"
{
    Properties
    {
        _Lid("Head up and lid closure", Vector) = (0,1,0,0)
        _Glint("Reflection", Range(0,1)) = .5
    }
    SubShader
    {
        Tags { "Queue"="Geometry+12" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Blend One SrcAlpha
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Lid, _Left, _Right;
                float _Glint;
            CBUFFER_END

            struct Input { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct Output { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };

            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }

            // Отражение источника на выпуклой поверхности движется при повороте камеры.
            float3 Glint(Light light, float3 view, float3 n)
            {
                float3 h = SafeNormalize(light.direction + view);
                float d = dot(n-h, n-h);
                float spot = exp2(-d * 420) + .041 * exp2(-d * 57);
                return spot * saturate(dot(n, light.direction)) * light.color * light.distanceAttenuation;
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 a = i.world - _Left.xyz;
                float3 b = i.world - _Right.xyz;
                // Ось вращения Human 3 проходит чуть выше зрительного центра.
                float3 p = (dot(a,a) < dot(b,b) ? a : b) + _Lid.xyz * .00215;
                float3 n = normalize(p + _Lid.xyz * .00146);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float height = dot(p, _Lid.xyz) * 84 + .39 * _Lid.w;
                float shade = 1 - .76 * smoothstep(-.12,.185,height);
                shade *= lerp(.67,1,smoothstep(.19,.89,dot(n,view)));
                float3 shine = .5 * Glint(GetMainLight(),view,n);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        shine += Glint(GetAdditionalLight(lightIndex, i.world),view,n);
                    LIGHT_LOOP_END
                #endif
                return half4(shine * _Glint * 1.65 * (1 - _Lid.w), shade);
            }
            ENDHLSL
        }
    }
}
