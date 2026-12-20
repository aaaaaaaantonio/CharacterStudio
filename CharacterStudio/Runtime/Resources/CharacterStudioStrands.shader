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
        [HideInInspector] _Shaped("Shaped strips", Float) = 0
        [HideInInspector] _HideScalp("Hide scalp hair for inspection", Float) = 0
        [HideInInspector] _HairPivot("Head", Vector) = (0,0,0,0)
        [HideInInspector] _HairTravel("Translation", Vector) = (0,0,0,0)
        [HideInInspector] _HairTurn("Angular displacement", Vector) = (0,0,0,0)
        [HideInInspector] _HairWind("Wind", Vector) = (0,0,0,0)
        [HideInInspector] _DyeRange("Root and tip transitions", Vector) = (0,0,0,0)
        [HideInInspector] _WaveMap("Curl offsets", Float) = 0
        [HideInInspector] _HairLengths("Lengths", Vector) = (0,0,0,0)
        [HideInInspector] _HairContact("Body envelope", 2D) = "black" {}
        [HideInInspector] _ContactScale("Inverse span", Float) = 0
        [HideInInspector] _Layout("Strand coordinates", Float) = 0
        [HideInInspector] _Facial("Facial hair", Float) = 0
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
            TEXTURE2D(_HairContact);
            SAMPLER(sampler_HairContact);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _HairPivot, _HairTravel, _HairTurn;
                float4 _HairWind, _HairLengths, _DyeRange;
                float4x4 _HairBasis, _HairFrame;
                float _Shaped, _ContactScale, _HideScalp, _WaveMap;
                float4 _BaseColor, _RootColor, _Tip_Color;
                float _SpecularMultiplier, _Smoothness, _Fringe, _Layout, _Facial;
            CBUFFER_END

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; float4 tangent : TANGENT; float4 card : TEXCOORD4; float4 groom : TEXCOORD5; float3 guide : TEXCOORD6; float3 wave : TEXCOORD7; };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float fog : TEXCOORD3;
                float3 strand : TEXCOORD4;
                float4 card : TEXCOORD5;
                float contact : TEXCOORD6;
            };

            float3 ResolveContact(float3 world, float side)
            {
                float3 p = mul(_HairFrame, float4(world,1)).xyz;
                float2 uv = p.xy * _ContactScale + .5;
                if (any(uv <= 0) || any(uv >= 1)) return world;
                float2 ends = SAMPLE_TEXTURE2D_LOD(_HairContact,sampler_HairContact,uv,0).rg;
                float depth = side > 0 ? ends.x : ends.y;
                float gap = depth + .007 + .13 * max(0,side*p.z) - side*p.z;
                // Сглаженный контакт около границы, плавный подъём на выступах.
                if (gap <= -.012) return world;
                float push = gap >= .012 ? gap : (gap+.012)*(gap+.012)/.048;
                // За верхней границей плеча проекция не должна тянуть чёлку назад.
                push *= smoothstep(-.044,.076,_HairPivot.y-world.y);
                float3 delta = float3(0, .15*push, side*push);
                return world + mul(delta,(float3x3)_HairFrame);
            }

            Output Vert(Input v)
            {
                // Одинаковое отсечение в основном проходе и в проходе теней.
                if (_HideScalp > .5)
                {
                    Output hidden = (Output)0;
                    hidden.position = float4(2,2,2,1);
                    return hidden;
                }
                Output o;
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
                // Выносим только полупрозрачную кромку. У основания нет отрыва от головы.
                o.card = _Layout > .5 && v.card.w > 0 ? v.card : float4(v.uv.x,1-v.uv.y,.5,1);
                float4 groom = _Shaped > .5 ? v.groom : 0;
                o.contact = groom.y;
                float3 lever = o.world - _HairPivot.xyz;
                float3 radial = SafeNormalize(float3(lever.x, 0, lever.z));
                float trim = lerp(_HairLengths.z, groom.z > 0 ? _HairLengths.y : _HairLengths.w, abs(groom.z));
                float amount = _HairLengths.x*.34 + trim*.21;
                float3 extension = mul((float3x3)_HairBasis, v.guide) * amount;
                float3 sway = (_HairTravel.xyz + cross(_HairTurn.xyz, lever)) * groom.x * (1+amount);
                float phase = _HairWind.w - o.card.y*1.7 + o.card.z*.65;
                float gust = .81 + .19*sin(phase) + .08*sin(phase*3 + o.card.z*7);
                float3 wind = _HairWind.xyz * (.088 * gust * groom.x * (1+amount));
                wind.y += length(wind)*(.22+.13*sin(phase*2+o.card.z));
                sway = sway * min(1, .035 / max(.0001, length(sway))) + wind + extension;
                // Изгиб задаётся в той же системе головы, что и рост, до контакта и тени.
                if (_WaveMap > .5) sway += mul((float3x3)_HairBasis, v.wave) * (1 + .6*amount);
                // Ограничиваем движение внутрь головы и шеи. Скольжение по касательной остаётся свободным.
                float clearance = max(0, length(lever.xz) - lerp(.063, .113, smoothstep(-.075,.03,lever.y)));
                sway -= min(0, dot(sway, radial) + clearance) * radial;
                o.world += sway;
                float loose = o.card.y * (.5+.5*sin(o.card.x*3.1+o.card.z*102+o.card.y*4));
                float3 lateral = TransformObjectToWorldDir(v.tangent.xyz);
                o.world += _Fringe * smoothstep(0,.14,o.card.y) * (o.normal * (.00032 + .0021 * loose) +
                    lateral * (.00165 * o.card.y * sin(o.card.z*57 + o.card.y*6)));
                if (_ContactScale > 0 && abs(groom.w) > .5 && o.card.y > .12)
                    o.world = ResolveContact(o.world, groom.w);
                o.position = TransformWorldToHClip(o.world);
                sway = o.world - _HairPivot.xyz - lever - extension;
                float3 flow = GetVertexNormalInputs(v.normal, v.tangent).bitangentWS;
                o.strand = SafeNormalize(flow - 7*sway);
                o.normal = SafeNormalize(o.normal + flow * dot(o.normal, 7*sway));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            // Единый силуэт прядей в цветном проходе и в карте теней.
            float StrandAlpha(float4 card, float contact, float mapAlpha, out float broad, out float fine, out float wave)
            {
                float seed = card.z;
                float along = card.y;
                float across = card.x;
                float bend = sin(along*6.28 + seed*32);
                float u = across + (.015+.014*seed)*bend;
                float strand = u * clamp(card.w*340,11,45) + seed*41;
                fine = sin(6.283*strand + .76*sin(17*u+seed));
                fine *= 1-smoothstep(.22,.74,fwidth(strand));
                broad = sin(27*u+seed*55+sin(13*u+along*3));
                wave = sin(8.7*strand + 1.8*sin(9*u + along*2.7));
                wave *= 1-smoothstep(.15,.55,fwidth(strand));
                // Меняем длину отдельных волокон внутри каждой полосы, оставляя живой край.
                float end = .963+.04*broad+.033*fine+.026*wave;
                float tips = 1-smoothstep(end-.128,end+.078,along);
                float edges = smoothstep(0,.085,min(across,1-across));
                float density = (.36+.64*edges)*(.845+.155*fine)*lerp(1.11,1,smoothstep(0,.16,along));
                float root = 1 - smoothstep(.015,.38,along);
                float comb = sin((u*33 + seed*23)*6.283 + sin(u*127+along*6));
                comb *= 1-smoothstep(.22,.74,fwidth(u*33));
                float transition = .77 + .17*fine + .16*comb + .12*broad;
                density *= lerp(1, saturate(transition), contact*(.51+.49*root));
                return mapAlpha*density*tips;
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

            // Пять выборок в пределах экранного отпечатка сглаживают короткую щетину.
            half4 Stubble(Output i, float4 map)
            {
                float2 dx = ddx(i.uv)*.34, dy = ddy(i.uv)*.34;
                float alpha = map.a*.36;
                alpha += SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+dx+dy).a*.16;
                alpha += SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv+dx-dy).a*.16;
                alpha += SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv-dx+dy).a*.16;
                alpha += SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv-dx-dy).a*.16;
                float brow = step(1.5,_Facial);
                float3 n = normalize(i.normal);
                Light key = GetMainLight();
                float3 pigment = lerp(_BaseColor.rgb, _RootColor.rgb,.21);
                float3 light = SampleSH(n)*.68 + key.color*(.18+.28*abs(dot(key.direction,n)));
                float3 color = (.003 + pigment * (.68+.47*map.r)) * light;
                float a = saturate(alpha*lerp(.57,.74,brow));
                return half4(MixFog(color,i.fog),a);
            }

            half4 Frag(Output i) : SV_Target
            {
                half4 map = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                if (_Facial > .5) return Stubble(i,map);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float3 n = normalize(i.normal);
                n *= dot(v,n) < 0 ? -1 : 1;
                float3 hair = ddx(i.world)*ddy(i.uv.x) - ddy(i.world)*ddx(i.uv.x);
                float signUV = ddx(i.uv.y)*ddy(i.uv.x) - ddy(i.uv.y)*ddx(i.uv.x);
                float3 flow = SafeNormalize(hair * (signUV >= 0 ? 1e6 : -1e6));
                float3 t = dot(i.strand,i.strand) > .25 ? normalize(i.strand) : flow;
                float seed = i.card.z;
                float along = i.card.y;
                float broad, fine, wave;
                float alpha = StrandAlpha(i.card, i.contact, map.a, broad, fine, wave);
                float coverage = saturate((alpha - .46)/max(fwidth(alpha),.31)+.5);
                if (_Fringe > .5) clip(alpha-.035);
                else clip(coverage-.025);
                // Два плавных перехода. Окно кончиков всегда заканчивается на пряди.
                float root = _DyeRange.x;
                float tip = _DyeRange.y;
                float rootFade = smoothstep(.068 + .12*root, .48 + .42*root, along + .04*broad);
                float tipFade = smoothstep(.52 + .42*tip, .98 + min(0,.35*tip), along + .055*broad);
                float3 base = lerp(_RootColor.rgb*.61,_BaseColor.rgb,rootFade);
                base = lerp(base,_Tip_Color.rgb,.88*tipFade);
                float variation = .81 + .33*seed + .17*broad + .25*fine + .16*wave;
                float3 albedo = base * (.24+.77*map.r) * variation;
                albedo = lerp(albedo, dot(albedo,float3(.21,.72,.07)).xxx, .089 * (1-_DyeRange.z));
                float shift = .079*broad+.045*fine+.074*(seed-.5)+.1*(map.r-.68);
                float3 lit = max(.08,SampleSH(n)) * .51 * albedo;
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
                return half4(MixFog(lit,i.fog),_Fringe > .5 ? alpha*.65 : coverage);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Shadow
            half4 Shadow(Output i) : SV_Target
            {
                clip(.5 - _Facial - _Fringe);
                float broad, fine, wave;
                float alpha = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a;
                clip(StrandAlpha(i.card, i.contact, alpha, broad, fine, wave) - .46);
                return 0;
            }
            ENDHLSL
        }
    }
}
