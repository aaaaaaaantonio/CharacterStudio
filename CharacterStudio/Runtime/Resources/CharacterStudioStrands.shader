Shader "Hidden/CharacterStudio/Strands"
{
    Properties
    {
        [MainTexture] _BaseMap("Strands", 2D) = "white" {}
        [MainColor] _BaseColor("Base", Color) = (.28,.18,.12,1)
        _RootColor("Roots", Color) = (.18,.12,.08,1)
        _Tip_Color("Tips", Color) = (.32,.24,.17,1)
        _SpecularMultiplier("Shine", Float) = .31
        _Smoothness("Smoothness", Float) = .255
        [HideInInspector] _Fringe("Soft edges", Float) = 0
        [HideInInspector] _Write("Depth", Float) = 1
        [HideInInspector] _Coverage("Coverage", Float) = 1
        [HideInInspector] _Src("Source", Float) = 1
        [HideInInspector] _Dst("Destination", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor, _RootColor, _Tip_Color;
                float _SpecularMultiplier, _Smoothness, _Fringe;
            CBUFFER_END

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; float4 tangent : TANGENT; };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float fog : TEXCOORD3;
                float3 strand : TEXCOORD4;
            };

            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
                // Выносим только полупрозрачную кромку. У основания нет отрыва от головы.
                float loose = (1-v.uv.y) * (.5+.5*sin(v.uv.x*147+v.uv.y*5));
                o.world += o.normal * (_Fringe * (.00032 + .0013 * loose));
                o.position = TransformWorldToHClip(o.world);
                o.strand = GetVertexNormalInputs(v.normal, v.tangent).bitangentWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite [_Write]
            Blend [_Src] [_Dst]
            AlphaToMask [_Coverage]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            float Highlight(float3 h, float3 t, float3 n, float shift, float power)
            {
                float a = dot(h, normalize(t + shift*n));
                return pow(saturate(1-a*a), power);
            }

            float3 StrandLight(Light light, float3 n, float3 t, float3 v, float3 albedo, float shift)
            {
                float3 l = light.direction;
                float3 h = SafeNormalize(v + l);
                float soft = saturate(.52*dot(n,l) + .47);
                float silk = Highlight(h,t,n,.145+shift,38+_Smoothness*108);
                float sheen = Highlight(h,t,n,-.23+shift,12+_Smoothness*29);
                float3 spec = silk * float3(.087,.077,.068) + sheen * (.034 + .39*albedo);
                float scatter = .36 * pow(saturate(-dot(l,v)),3);
                float3 response = albedo*(soft + scatter) + spec*_SpecularMultiplier * soft;
                return response * light.color * light.distanceAttenuation * light.shadowAttenuation;
            }

            half4 Frag(Output i) : SV_Target
            {
                half4 map = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                float alpha = map.a;
                float coverage = saturate((alpha - .39) / max(fwidth(alpha), .14) + .5);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float3 n = normalize(i.normal);
                n *= dot(v,n) < 0 ? -1 : 1;
                // Направление роста извлекаем из V атласа, в том числе на зеркальных прядях.
                float3 hair = ddx(i.world)*ddy(i.uv.x) - ddy(i.world)*ddx(i.uv.x);
                float signUV = ddx(i.uv.y)*ddy(i.uv.x) - ddy(i.uv.y)*ddx(i.uv.x);
                float3 flow = SafeNormalize(hair * (signUV >= 0 ? 1e6 : -1e6));
                float3 t = dot(i.strand,i.strand) > .25 ? normalize(i.strand) : flow;
                float strand = i.uv.x + .0021 * sin(18*i.uv.y + i.uv.x*92);
                float broad = sin(231 * strand + 1.4 * cos(strand*78));
                float fine = sin(2580*strand + sin(173*strand)) * (1-smoothstep(.00035,.0016,fwidth(strand)));
                float band = .5*broad+.5*fine;
                if (_Fringe > .5) clip(min(alpha - .055, .96 - alpha));
                else clip(coverage - .025);
                float along = saturate(1-i.uv.y);
                float3 base = lerp(_RootColor.rgb*.57,_BaseColor.rgb,smoothstep(.035,.49,along));
                base = lerp(base,_Tip_Color.rgb,smoothstep(.66,.99,along));
                float thread = sin(1178*strand + .7*sin(895*strand) + 1.1*cos(9*i.uv.y + 170*strand));
                thread *= 1-smoothstep(.0012,.0038,fwidth(strand));
                float3 albedo = base * (.26+.69*map.r) * (1 + .14*broad + .24*fine + .16*thread);
                albedo = lerp(albedo, dot(albedo,float3(.21,.72,.07)).xxx, .095);
                float shift = .107 * band + .16*(map.r - .68);
                float3 lit = max(.08,SampleSH(n)) * .56 * albedo;
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                lit += StrandLight(key,n,t,v,albedo,shift);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light local = GetAdditionalLight(lightIndex, i.world);
                        lit += StrandLight(local,n,t,v,albedo,shift);
                    LIGHT_LOOP_END
                #endif
                return half4(MixFog(lit,i.fog),_Fringe > .5 ? alpha*.61 : coverage);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Shadow
            half4 Shadow(Output i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a-.55);
                return 0;
            }
            ENDHLSL
        }
    }
}
