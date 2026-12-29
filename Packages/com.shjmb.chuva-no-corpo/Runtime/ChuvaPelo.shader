// Pelo com volume: mechas de verdade, levantadas da pele, com a cor do material original.
// A janela e o envio criam o material sozinhos, com os mesmos ajustes da chuva.
Shader "Joseph/Chuva no Corpo (Pelo)"
{
    Properties
    {
        _MainTex ("Cor do pelo", 2D) = "white" {}
        _Color ("Tom", Color) = (1,1,1,1)
        _ChuvaForca ("Ligado (0 = seco, 1 = molhado)", Range(0,1)) = 1
        _ChuvaPele ("Pelo molhado (escurece)", Range(0,0.6)) = 0.14
        _ChuvaPelicula ("Brilho do pelo molhado", Range(0,3)) = 1
        _ChuvaPeloTamanho ("Tamanho das mechas", Range(0.4,2.5)) = 1
        _ChuvaPeloAltura ("Altura do pelo", Range(0.2,3)) = 1
        _ChuvaMascara ("Mascara (branco = molha)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest+21" "IgnoreProjector"="True" "VRCFallback"="Hidden" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            AlphaToMask On
            CGPROGRAM
            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag
            #pragma target 5.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ SHADOWS_SCREEN
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            #include "AutoLight.cginc"
            #include "ChuvaPelo.cginc"
            sampler2D _MainTex,_ChuvaMascara; float4 _MainTex_ST,_ChuvaMascara_ST,_Color;
            float _ChuvaForca,_ChuvaPele,_ChuvaPelicula,_ChuvaPeloTamanho,_ChuvaPeloAltura;
            #define VEZES 3  // cada vez faz ate 5 mechas: 15 por triangulo
            #define POR_VEZ 5
            #define POR_METRO2 34000.0

            struct appdata
            {
                float4 vertex:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float2 uv:TEXCOORD0;
                float4 restT:TEXCOORD5; float4 rest:TEXCOORD6; float4 restN:TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2g
            {
                float3 wpos:TEXCOORD0; float2 uv:TEXCOORD1; float3 n:TEXCOORD2; float4 gw:TEXCOORD3; float3 rest:TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            struct g2f
            {
                float4 pos:SV_POSITION; float4 cor:TEXCOORD0; // w = lado (-1 a 1)
                float4 n:TEXCOORD1; float4 g:TEXCOORD2;       // w = da raiz a ponta; w = numero da mecha
                float3 wpos:TEXCOORD3;
                UNITY_FOG_COORDS(4)
                UNITY_SHADOW_COORDS(5)
                UNITY_VERTEX_OUTPUT_STEREO
            };
            v2g vert(appdata v)
            {
                v2g o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2g,o);
                UNITY_TRANSFER_INSTANCE_ID(v,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.wpos=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=normalize(UnityObjectToWorldNormal(v.normal));
                o.uv=v.uv; o.rest=v.rest.xyz;
                float tipo; float4 gr; float3 gw; ch_pelo_vert(v.restN,v.restT.xyz,o.n,UnityObjectToWorldDir(v.tangent.xyz),tipo,gr,gw);
                o.gw=float4(gw,abs(tipo-CH_VOLUME)<.5?gr.w:0.0);
                return o;
            }
            [instance(VEZES)] [maxvertexcount(40)]
            void geom(triangle v2g i[3],uint vez:SV_GSInstanceID,inout TriangleStream<g2f> s)
            {
                if(_ChuvaForca<.002||max(i[0].gw.w,max(i[1].gw.w,i[2].gw.w))<.3) return;
                float3 meio=(i[0].wpos+i[1].wpos+i[2].wpos)/3.0,V=_WorldSpaceCameraPos-meio;
                float dist=length(V); V/=max(dist,1e-4);
                if(dist>CH_LONGE||max(dot(i[0].n,V),max(dot(i[1].n,V),dot(i[2].n,V)))<-.5) return;
                // quantas mechas nascem aqui: pela area na pose de repouso, sempre as mesmas
                float area=length(cross(i[1].rest-i[0].rest,i[2].rest-i[0].rest))*.5;
                // o avatar pode mudar de tamanho no jogo: o pelo acompanha
                float cresce=clamp(sqrt(length(cross(i[1].wpos-i[0].wpos,i[2].wpos-i[0].wpos))*.5/max(area,1e-12)),.1,10.0);
                float menos=lerp(1.0,.3,saturate((dist/cresce-.7)/2.0)); // de longe, menos mechas e mais largas
                float3 rc=(i[0].rest+i[1].rest+i[2].rest)*700.0;
                float conta=area*POR_METRO2/(_ChuvaPeloTamanho*_ChuvaPeloTamanho)*menos*lerp(2.6,1.0,saturate((i[0].gw.w+i[1].gw.w+i[2].gw.w)/3.0)),maximo=VEZES*POR_VEZ;
                float cabe=sqrt(max(conta/maximo,1.0)); conta=min(conta,maximo)+ch_h3(rc).x;
                // a normal do rosto costuma ser mudada para o sombreado: a mecha segue a superficie de verdade
                float3 F=cross(i[1].wpos-i[0].wpos,i[2].wpos-i[0].wpos); F/=max(length(F),1e-12);
                if(dot(F,i[0].n+i[1].n+i[2].n)<0.0) F=-F;
                float vivo=smoothstep(0.0,.35,_ChuvaForca)*(1.0-smoothstep(CH_PERTO,CH_LONGE,dist));
                [loop] for(int k=0;k<POR_VEZ;k++)
                {
                    float num=vez*POR_VEZ+k; if(num+1.0>conta) return;
                    float3 r=ch_h3(rc+float3(num*3.1,num*7.7,num*5.3)),r2=ch_h3(rc.zxy+float3(num*5.9,num*2.3,num*8.1)+11.0);
                    float2 b=r.xy; if(b.x+b.y>1.0) b=1.0-b;
                    float3 c=float3(1.0-b.x-b.y,b);
                    float4 gw=i[0].gw*c.x+i[1].gw*c.y+i[2].gw*c.z; if(gw.w<.3) continue;
                    float2 uv=i[0].uv*c.x+i[1].uv*c.y+i[2].uv*c.z;
                    if(tex2Dlod(_ChuvaMascara,float4(TRANSFORM_TEX(uv,_ChuvaMascara),0,0)).r<.5) continue;
                    float3 p=i[0].wpos*c.x+i[1].wpos*c.y+i[2].wpos*c.z,N=normalize(i[0].n*c.x+i[1].n*c.y+i[2].n*c.z);
                    float3 g=gw.xyz-F*dot(gw.xyz,F); if(dot(g,g)<1e-4) continue; g=normalize(g);
                    float3 S=cross(F,g); g=normalize(g+S*(r.z-.5)*.75); S=cross(F,g);
                    // perto do limite a mecha encolhe em vez de sumir de uma vez
                    float tam=cresce*vivo*saturate((conta-num-1.0)*4.0+.25);
                    float com=lerp(.014,.025,r2.x)*_ChuvaPeloTamanho*cabe*tam*lerp(.12,1.0,gw.w);
                    float larg=lerp(.0019,.0034,r2.y)*_ChuvaPeloTamanho*cabe*tam*lerp(.4,1.0,gw.w)/sqrt(menos);
                    float alt=lerp(.0016,.0040,r2.z)*_ChuvaPeloAltura*cresce*vivo*gw.w;
                    float3 cor=tex2Dlod(_MainTex,float4(TRANSFORM_TEX(uv,_MainTex),0,1)).rgb*_Color.rgb*lerp(.88,1.08,r2.x);
                    p-=g*com*.3;
                    [unroll] for(int j=0;j<8;j++)
                    {
                        float t=(j/2)/3.0,lado=(j&1)*2.0-1.0;
                        g2f o; UNITY_INITIALIZE_OUTPUT(g2f,o);
                        UNITY_SETUP_INSTANCE_ID(i[0]);
                        UNITY_TRANSFER_VERTEX_OUTPUT_STEREO(i[0],o);
                        // deitada na raiz, sobe e verga na ponta; as beiradas descem, como uma telha
                        float3 w=p+g*com*t+S*(larg*(1.0-.88*pow(t,1.5))*lado+(r2.y-.5)*com*.35*t*t)
                                +F*(alt*(-.25+1.75*t-.5*t*t)-min(larg*.25,alt*.18));
                        o.wpos=w; o.pos=mul(UNITY_MATRIX_VP,float4(w,1));
                        o.cor=float4(cor,lado); o.n=float4(N,t); o.g=float4(g,r.z*50.0+num);
                        UNITY_TRANSFER_FOG(o,o.pos);
                        #if defined(SHADOWS_SCREEN)
                        o._ShadowCoord=ComputeScreenPos(o.pos);
                        #endif
                        s.Append(o);
                    }
                    s.RestartStrip();
                }
            }
            float4 frag(g2f i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t=i.n.w,H=saturate(t*1.05),e=i.cor.w;
                float3 N=normalize(i.n.xyz),V=normalize(_WorldSpaceCameraPos-i.wpos),g=normalize(i.g.xyz),T=cross(N,g);
                // fios: juntam na ponta, porque a agua cola um no outro
                float fio=e*(1.0-.55*t)*7.0+i.g.w*13.0,det=1.0-smoothstep(.25,1.0,fwidth(fio)),f=lerp(.5,ch_n1(fio,floor(i.g.w)),det);
                float beira=min((1.0-abs(e))*3.5+f*.9-.25,(1.0-t)*5.0-f*2.0+.35); beira=min(beira,(t*7.0-e*e*1.1)*2.0+.4);
                beira=lerp(1.0,beira,max(det,.5)); clip(beira-.02);

                float3 shDir=unity_SHAr.xyz+unity_SHAg.xyz+unity_SHAb.xyz,amb=max(0,ShadeSH9(float4(N,1)));
                bool temLuz=dot(_LightColor0.rgb,1)>.01;
                float3 L=temLuz?normalize(_WorldSpaceLightPos0.xyz+float3(0,1e-4,0)):normalize(shDir+float3(0,1e-3,0));
                float3 LC=temLuz?min(_LightColor0.rgb,2):amb*.6;
                #if defined(SHADOWS_SCREEN)
                LC*=UNITY_SAMPLE_SCREEN_SHADOW(_ShadowMapTexture,i._ShadowCoord);
                #endif
                float3 n=normalize(N+T*(e*.45+(f-.5)*.9)+g*.3);
                float3 cor=i.cor.rgb;
                // molhado: a cor fica mais funda, as raizes escurecem e so as pontas pegam luz
                float vai=smoothstep(0.0,.8,_ChuvaForca),molha=saturate(.3+_ChuvaPele*1.8)*vai; // seca, a mecha tem a cor da pele
                float3 luz=min(amb+LC*smoothstep(-.35,.6,dot(n,L))*.75,1.6);
                float3 c=lerp(cor,cor*cor,molha)*luz*lerp(1.0,lerp(.58,1.05,smoothstep(0.1,.7,H))*lerp(1.0,.78+.44*f,det),vai);
                c+=LC*ch_fio(normalize(g+N*((f-.5)*.7+.25)),L,V,60.0)*(.3+.7*f)*(1.0-e*e)*smoothstep(.15,.7,H)*saturate(dot(N,L)*2.0+.5)*.5*_ChuvaPelicula*vai;
                c+=(amb+LC*.4)*pow(1.0-saturate(dot(N,V)),4.0)*.12*H*min(_ChuvaPelicula,1.5);
                UNITY_APPLY_FOG(i.fogCoord,c);
                return float4(c,saturate(beira+.3));
            }
            ENDCG
        }
    }
}
