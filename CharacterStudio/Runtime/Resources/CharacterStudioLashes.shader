Shader "Hidden/CharacterStudio/Lashes"
{
    Properties
    {
        _Density("Fullness", Range(0,1)) = 0
        _Lengths("Left and right length offsets", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Density;
                float4 _LeftEye, _RightEye, _Lengths;
            CBUFFER_END

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float reach : TEXCOORD1; };

            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.vertex.xyz);
                o.uv = v.uv;
                float3 world = TransformObjectToWorld(v.vertex.xyz);
                float3 l = world - _LeftEye.xyz, r = world - _RightEye.xyz;
                o.reach = 1 + .82 * (dot(l,l) < dot(r,r) ? _Lengths.x : _Lengths.y);
                return o;
            }

            float Hash(float x)
            {
                float y = frac(x*.1429 + .173);
                y *= y + 23.619;
                return frac(y*(y+4.3));
            }

            // Интегрируем ширину волоска по пикселю. Меньше одного пикселя — меньше непрозрачность.
            float Fibres(float x, float t, float count, float seed, float width)
            {
                float phase = x*count + seed + .31*sin(29*x + seed)*t + .13*sin(72*x-.5*seed)*t*t;
                float index = floor(phase);
                float r = Hash(index+seed);
                float reach = .6 + .39*r;
                float center = .5 + (Hash(index+2.17)-.5)*(.24+.54*t);
                float a = abs(frac(phase)-center);
                float radius = width*(1-.86*saturate(t/reach))*(.7+.55*r);
                float pixel = max(.035, fwidth(phase));
                float strand = saturate((radius+.5*pixel-a)/pixel) - saturate((.5*pixel-a-radius)/pixel);
                return lerp(strand, 2*radius, smoothstep(.5,1.15,pixel))*(1-smoothstep(reach-.16,reach,t));
            }

            half4 Frag(Output i) : SV_Target
            {
                // На развёртке Human 3 два изогнутых участка. У нижнего века обратный ход U.
                float upper = step(.525,i.uv.y);
                float u = lerp(1-i.uv.x,i.uv.x,upper);
                float arc = saturate(1-pow(abs((u-.5)/.345),2));
                float root = lerp(.173+.125*arc,.552+.166*arc,upper);
                float end = lerp(.305+.19*sin(PI*u),.669+.29*sin(PI*u),upper);
                float t = saturate((i.uv.y-root)/max(.08,end-root));
                float x = (u-.17*(1-t)) / (.66+.34*t);
                float spread = smoothstep(.014,.19,x)*(1-smoothstep(.88,1.02,x));
                float y = t / ((.41+.65*spread+.16*_Density)*lerp(.83,1,upper)*i.reach);
                float width = lerp(.131,.282,upper) + .098*_Density;
                float a = Fibres(x,y,lerp(34,53,upper),3.7,width);
                float b = Fibres(x,y*1.23,lerp(29,47,upper),7.1,width*.84);
                float base = (1-smoothstep(.04,.244+.069*_Density,t)) * lerp(.26,.81,upper);
                float alpha = 1-(1-a)*(1-b*(.83+.17*_Density))*(1-base);
                alpha *= spread * lerp(.45,1,upper) * (1.09+.22*_Density);
                // Кончики длинных ресниц плавно исчезают перед краем полосы.
                alpha *= 1 - smoothstep(1,1.35,i.reach)*smoothstep(.72,1,t);
                half3 natural = half3(.018,.009,.006)*(.6 + .4*GetMainLight().color);
                return half4(natural * (1-.7*_Density),saturate(alpha));
            }
            ENDHLSL
        }
    }
}
