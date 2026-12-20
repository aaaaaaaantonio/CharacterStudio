Shader "Hidden/CharacterStudio/Pigment"
{
    Properties
    {
        _Lips("Lip pigment", Color) = (0.66,0.2,0.22,0)
        _Blush("Blush", Color) = (0.8,0.3,0.3,0)
        _Shadow("Shadow", Color) = (0.35,0.25,0.3,0)
        _Brows("Brows", Color) = (.26,.18,.15,0)
        _Marks("Freckles, mole, liner, scar", Vector) = (0,0,0,0)
        _Decal("Stamp, x, y, size", Vector) = (0,0,0,0)
        _Age("Age, birthmark, lashes", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Blend DstColor Zero
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Lips, _Blush, _Shadow, _Brows, _Marks, _Decal, _Age;
            CBUFFER_END

            struct Input { float4 vertex : POSITION; float4 rest : TEXCOORD2; };
            struct Output { float4 position : SV_POSITION; float4 rest : TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.vertex.xyz);
                o.rest = v.rest;
                return o;
            }

            float Patch(float2 p, float2 size, float edge)
            {
                return 1 - smoothstep(edge, 1, length(p / size));
            }

            float Noise(float2 p)
            {
                float3 n = frac(p.xyx * float3(.1417, .1139, .1641));
                n += dot(n, n.yzx + 31.7);
                return frac((n.x + n.z) * n.y);
            }

            float Specks(float2 p)
            {
                float2 cell = floor(p);
                float hash = Noise(cell);
                float2 q = frac(p) - (.18 + .64 * float2(hash, Noise(cell.yx + 3.2)));
                return (.3 + .7 * hash) * (1 - smoothstep(.035, .185, length(q)));
            }

            half4 Frag(Output i) : SV_Target
            {
                float2 p = i.rest.xy;
                float2 q = float2(abs(p.x), p.y);
                float3 c = 1;
                float depth = smoothstep(68, 96, i.rest.z);
                float cheek = Patch(q - float2(37,34), float2(32,23), .06);
                float bridge = Patch(p-float2(0,29),float2(13,16),.14);
                float socket = Patch(q-float2(33,63),float2(27,16),.38);
                c *= 1 + float3(.064,-.074,-.068) * (cheek + .8 * bridge);
                c *= 1 - float3(.064,.103,.08) * socket;
                float freckles = Specks(p * .265) * .75 + Specks(p * .43 + .9) * .26;
                float frecklesArea = Patch(float2(p.x,p.y-40), float2(59,19), .28);
                c *= 1 - float3(.45,.64,.78) * _Marks.x * freckles * frecklesArea;
                c *= 1 - float3(.78,.87,.9) * _Marks.y * Patch(p - float2(29,13), float2(1.7,1.9),.43);
                c *= 1 - _Age.y * float3(.28,.44,.49) * Patch(p - float2(-43,21) + .65 * sin(p.yx),float2(6,9),.64);
                float scar = Patch(float2(p.x + 37 - .37 * (p.y-36),p.y-36),float2(1.15,12),.04);
                c *= 1 + float3(.39,.17,.12) * _Marks.w * scar;
                float2 m = (p - _Decal.yz) / max(.1,_Decal.w);
                float diamond = (1 - smoothstep(.84,1,abs(m.x)+abs(m.y))) * smoothstep(.38,.6,abs(m.x)+abs(m.y));
                c *= 1 - .84 * _Decal.x * diamond;
                c *= lerp(1, .32 + .85 * _Blush.rgb, .68 * _Blush.a * cheek);
                float2 eye = q - float2(31,62);
                float arc = eye.y - 5.2 * saturate(1-eye.x*eye.x/260) - .08 * eye.x;
                c *= lerp(1, .2 + .98 * _Shadow.rgb, _Shadow.a * Patch(float2(eye.x,arc-3),float2(20,10),.12));
                c *= 1 - .85 * _Marks.z * Patch(float2(eye.x-2,arc),float2(18,1.65),.23);
                float browArc = q.y - 78 - 3.2 * sin((q.x-18)*.115);
                float brow = Patch(float2(q.x-32,browArc),float2(23,5.3),.12);
                c *= lerp(1, .41 + 1.15 * _Brows.rgb, brow*_Brows.a);
                float lashes = Patch(float2(eye.x-2,arc-.35),float2(17,2.1),.26);
                c *= 1 - .68 * _Age.z * lashes * (.7 + .28 * sin((eye.x - .4 * arc) * 6.7));
                float eyeCrease = q.y - .12 * (q.x - 45) - 61;
                float wrinkles = (1-smoothstep(.04, .98,abs(sin(eyeCrease*1.1))))*Patch(q-float2(52,62),float2(10,8),.05);
                float fold = Patch(float2(q.x-17+.38*(p.y-20),p.y-11),float2(2.6,18),.03);
                float forehead = Patch(p-float2(0,100),float2(38,13),.08) * pow(abs(cos(p.y*.51+p.x*p.x*.002)),9);
                c *= 1 - _Age.x * (.27 * wrinkles + .19 * fold + .15 * forehead);
                float lipEdge = max(.01, 1 - (p.x*p.x / 550));
                float lipTop = (7 + 2.7 * sin(q.x*.285)) * lipEdge;
                float lipBottom = -8.7 * pow(lipEdge,.62);
                float lips = smoothstep(lipBottom-1,lipBottom+1,p.y)*(1-smoothstep(lipTop-.8,lipTop+.7,p.y));
                lips *= 1 - smoothstep(20,24,q.x);
                c *= lerp(1, .17 + 1.24 * _Lips.rgb, lips * _Lips.a * saturate(1 - _Age.w * (abs(p.y)*.083 - .28)));
                return half4(lerp(1,c,depth) * (1 - smoothstep(48,80,i.rest.z) * .55 * i.rest.w),1);
            }
            ENDHLSL
        }
    }
}
