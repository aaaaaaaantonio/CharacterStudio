Shader "Hidden/CharacterStudio/Pigment"
{
    Properties
    {
        _Lips("Lip pigment", Color) = (0.66,0.2,0.22,0)
        _Blush("Blush", Color) = (0.8,0.3,0.3,0)
        _Shadow("Shadow", Color) = (0.35,0.25,0.3,0)
        _Hairline("Hairline", Color) = (.15,.09,.04,1)
        _Brows("Brows", Color) = (.26,.18,.15,0)
        _Marks("Freckles, mole, liner, scar", Vector) = (0,0,0,0)
        _Age("Age, birthmark, lip gradient", Vector) = (0,0,0,0)
    }
    SubShader
    {
        // Внутренняя сторона губ и зубы Human 3 рисуются в очереди AlphaTest (2450).
        Tags { "Queue"="AlphaTest+10" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Hairline, _Lips, _Blush, _Shadow, _Brows, _Marks, _Age;
                float4 _Layers[12];
            CBUFFER_END

            struct Input { float4 vertex : POSITION; float4 rest : TEXCOORD2; float3 normal : NORMAL; };
            struct Output { float4 position : SV_POSITION; float4 rest : TEXCOORD0; float3 normal : TEXCOORD1; float3 world : TEXCOORD2; };

            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.vertex.xyz);
                o.rest = v.rest;
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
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

            float Moisture(float3 n, float3 view, Light light)
            {
                float3 h = SafeNormalize(light.direction+view);
                float nh = saturate(dot(h,n));
                return (pow(nh,37)*.31 + pow(nh,153)*.47) * light.distanceAttenuation *
                    dot(light.color, float3(.28,.62,.1)) * saturate(1.3*dot(n,light.direction));
            }

            // Мелкие бороздки привязаны к коже. Отражение меняется с позой и источниками света.
            float3 LipSurface(Output i, float2 p, float mask)
            {
                float arc = p.x * (1 - p.y*.009) + .31*sin(p.x*1.1 + .48*p.y) + .15*cos(p.x*.65 + p.y*.92);
                float fine = arc*5.7 + 1.7*sin(arc*1.44)+.47*sin(arc*3.94 + p.y*.61);
                float detail = 1-smoothstep(1.5,4.1,fwidth(fine));
                float crease = detail * pow(.5+.5*cos(fine),4);
                float soft = .5+.5*sin(2.6*arc+.41*sin(2*arc)+.34*p.y);
                float wet = 1-smoothstep(.35,5.7,abs(p.y+1.25));
                float join = 1-smoothstep(.15,1.73,abs(p.y-.52+.52*cos(.24*p.x)));
                float lower = 1-smoothstep(-1,1,p.y);
                float lip = (1-.075*crease+.022*soft) * (1-.23*join);
                float3 tint = lerp(float3(1.063,.81,.86),float3(1.1,.89,.92),lower);
                float3 n = normalize(i.normal);
                // Производная вдоль губ в координатах модели остаётся связана с кожей при повороте камеры.
                float2 du = ddx(p), dv = ddy(p);
                float flip = du.x*dv.y < du.y*dv.x ? -1 : 1;
                float3 axis = SafeNormalize((ddx(i.world)*dv.y - ddy(i.world)*du.y) * (flip*1e4));
                n = normalize(n + axis*(.039*detail*sin(fine)+.024*(soft-.5)));
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float sheen = Moisture(n,view,GetMainLight());
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        sheen += Moisture(n,view,GetAdditionalLight(lightIndex,i.world));
                    LIGHT_LOOP_END
                #endif
                float shine = sheen * (.11+.57*lower+.47*wet) * (.84+.32*soft-.32*crease);
                float3 highlight = float3(.66,.93,1) * min(1.2,shine) * (1-.47*join);
                return lerp(1, lip*tint + highlight, mask);
            }

            // Переход к коже следует за краем конкретной причёски на лбу и висках.
            float3 Hairline(float2 p, float contact)
            {
                float side = smoothstep(44,71,abs(p.x));
                float area = smoothstep(102-41*side, 116-39*side,p.y);
                float phase = p.x + (.35+.41*side)*sign(p.x)*(p.y-136) + .21*sin(.51*p.y+.15*p.x);
                float band = phase * 7.3 + 2*sin(phase*1.52) + .46*cos(.6*p.y);
                float fibre = pow(.5+.5*sin(band),3) * (1-smoothstep(1.7,4.2,fwidth(band)));
                float fringe = smoothstep(.58,1.01,contact + .125*sin(phase*1.91) + .069*sin(phase*4.3));
                float amount = area * fringe * (.078 + .23*fibre + .041*sin(phase*1.05));
                return lerp(1, .08+.64*_Hairline.rgb, saturate(amount));
            }

            float MarkMask(float2 uv, float kind)
            {
                if (kind < 1.5)
                {
                    float d = abs(uv.x) + abs(uv.y);
                    return (1 - smoothstep(.84,1,d)) * smoothstep(.38,.6,d);
                }
                if (kind < 2.5)
                {
                    float2 edge = uv + .055 * sin(uv.yx * 7.5 + float2(.8,2.1)) + .026 * sin(uv * 14);
                    float d = length(edge * float2(1.19,1.05));
                    return (1 - smoothstep(.66,1,d)) * (.93 + .07 * sin(uv.y*8 + uv.x*5));
                }
                float x = uv.x + .09 * (uv.y*uv.y - .5) + .024 * sin(uv.y * 6);
                float taper = saturate(1 - uv.y*uv.y);
                return (1 - smoothstep(.06*taper,.04 + .18*taper,abs(x))) * smoothstep(0,.35,taper);
            }

            // Покрытие каждого слоя замещает предыдущий цвет там, где их маски пересекаются.
            float3 ApplyMarks(float3 skin, float2 p)
            {
                float3 color = skin;
                [unroll]
                for (int k = 0; k < 4; ++k)
                {
                    float4 shape = _Layers[k*3];
                    float4 turn = _Layers[k*3+1];
                    if (shape.w > .5 && turn.z > 0)
                    {
                        float2 d = (p - shape.xy) / max(.1,shape.z);
                        float2 uv = float2(dot(d,turn.xy), dot(d,float2(-turn.y,turn.x)));
                        float mask = MarkMask(uv,shape.w);
                        float3 pigment = .16 + 1.17 * _Layers[k*3+2].rgb;
                        color = lerp(color,skin * pigment,mask * turn.z);
                    }
                }
                return color;
            }

            half4 Frag(Output i) : SV_Target
            {
                float2 p = i.rest.xy;
                float2 q = float2(abs(p.x), p.y);
                if (i.rest.w < -.5)
                {
                    float front = smoothstep(88,121,i.rest.z)*(1-.64*smoothstep(6,23,q.x));
                    float exposure = .18 + front * lerp(.28,.50,smoothstep(-3,4,p.y));
                    return half4(exposure * float3(1,.93,.91),1);
                }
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
                c = ApplyMarks(c,p);
                c *= lerp(1, .32 + .85 * _Blush.rgb, .68 * _Blush.a * cheek);
                float2 eye = q - float2(31,62);
                float arc = eye.y - 5.2 * saturate(1-eye.x*eye.x/260) - .08 * eye.x;
                c *= lerp(1, .2 + .98 * _Shadow.rgb, _Shadow.a * Patch(float2(eye.x,arc-3),float2(20,10),.12));
                c *= 1 - .85 * _Marks.z * Patch(float2(eye.x-2,arc),float2(18,1.65),.23);
                float browArc = q.y - 78 - 3.2 * sin((q.x-18)*.115);
                float brow = Patch(float2(q.x-32,browArc),float2(23,5.3),.12);
                c *= lerp(1, .41 + 1.15 * _Brows.rgb, brow*_Brows.a);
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
                float relief = (1-smoothstep(14,22,q.x))*smoothstep(lipBottom+.2,lipBottom+2,p.y);
                c *= LipSurface(i,p, lips*depth*relief);
                c *= lerp(1, .17 + 1.24 * _Lips.rgb, lips * _Lips.a * saturate(1 - _Age.z * (abs(p.y)*.083 - .28)));
                // На короткой стрижке контактная тень должна исчезнуть до края лицевой сетки.
                float hair = _Hairline.a * (1-smoothstep(119,147,p.y)) * (1-smoothstep(63,79,q.x));
                c *= lerp(1,Hairline(p,i.rest.w),hair);
                return half4(lerp(1,c,depth) * (1 - smoothstep(54,80,i.rest.z) * .43 * i.rest.w * hair),1);
            }
            ENDHLSL
        }
    }
}
