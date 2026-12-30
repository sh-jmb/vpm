// Camada de agua transparente por cima do material da pele. Built-in RP, PC.
Shader "Joseph/Chuva no Corpo"
{
    Properties
    {
        _ChuvaForca ("Ligado (0 = seco, 1 = molhado)", Range(0,1)) = 1
        _ChuvaParadas ("Quantidade de gotas paradas", Range(0,1)) = 0.6
        _ChuvaEscorrendo ("Quantidade de gotas escorrendo", Range(0,1)) = 0.65
        _ChuvaVelocidade ("Velocidade", Range(0,4)) = 1
        _ChuvaTamanho ("Tamanho das gotas", Range(0.3,3)) = 1
        _ChuvaRelevo ("Relevo", Range(0,2)) = 1
        _ChuvaBrilho ("Brilho / reflexo", Range(0,3)) = 1
        _ChuvaPele ("Pele molhada (escurece)", Range(0,0.6)) = 0.14
        _ChuvaPelicula ("Brilho da pele molhada", Range(0,3)) = 1
        _ChuvaPoros ("Poros da pele", Range(0,2)) = 1
        _ChuvaPeloTamanho ("Tamanho das mechas de pelo", Range(0.4,2.5)) = 1
        _ChuvaPeloAltura ("Altura do pelo com volume", Range(0.2,3)) = 1
        _ChuvaEscamaTamanho ("Tamanho da textura (escamas, osso, tubarao)", Range(0.4,3)) = 1
        _ChuvaRelevoPeca ("Relevo da textura (escamas, osso, tubarao)", Range(0,2)) = 1
        _ChuvaCorInterna ("Luz dentro da gota", Color) = (1,0.82,0.72,1)
        _ChuvaMascara ("Mascara (branco = molha)", 2D) = "white" {}
        [NoScaleOffset] _ChuvaTexGotas ("Textura: gotas paradas", 2D) = "black" {}
        [NoScaleOffset] _ChuvaTexEscorre ("Textura: gotas escorrendo", 2D) = "black" {}
        [NoScaleOffset] _ChuvaTexPele ("Textura: pele", 2D) = "black" {}
        [Toggle] _ChuvaGravidade ("Gotas seguem a gravidade", Float) = 1
        [Toggle] _ChuvaUsarUV ("Usar UV (sem preparar a malha)", Float) = 0
        _ChuvaEscalaUV ("Escala no modo UV", Range(0.2,5)) = 1.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="AlphaTest+20" "IgnoreProjector"="True" "VRCFallback"="Hidden" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1,-1
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            sampler2D _ChuvaTexGotas,_ChuvaTexEscorre,_ChuvaTexPele;
            #define CH_TEX(s,uv,dx,dy) tex2Dgrad(s,uv,dx,dy)
            #define CH_BRANCH [branch]
            #include "ChuvaCore.cginc"
            #include "ChuvaPelo.cginc"

            sampler2D _ChuvaMascara; float4 _ChuvaMascara_ST; float4 _ChuvaCorInterna;
            float _ChuvaForca,_ChuvaParadas,_ChuvaEscorrendo,_ChuvaVelocidade,_ChuvaTamanho,_ChuvaRelevo;
            float _ChuvaBrilho,_ChuvaPele,_ChuvaPelicula,_ChuvaPoros,_ChuvaUsarUV,_ChuvaEscalaUV,_ChuvaGravidade,_ChuvaPeloTamanho,_ChuvaEscamaTamanho,_ChuvaRelevoPeca;
            float4 _ChuvaRelogio; // so a janela do editor usa: x = ligado, y = segundos

            struct appdata
            {
                float4 vertex:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float2 uv:TEXCOORD0; float4 restT:TEXCOORD5;
                float4 rest:TEXCOORD6; float4 restN:TEXCOORD7; // w: para onde a face aponta (2) e o tipo + 10 (com o sentido do pelo)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 wpos:TEXCOORD1; float3 n:TEXCOORD2;
                float3 rest:TEXCOORD3; float3 restN:TEXCOORD4;
                UNITY_FOG_COORDS(5)
                float3 queda:TEXCOORD6;
                float4 face:TEXCOORD7; // xyz = para onde a face aponta, w = tipo
                float4 gr:TEXCOORD8; float3 gw:TEXCOORD9; // sentido do pelo no repouso (w = quanto) e no mundo
                UNITY_VERTEX_OUTPUT_STEREO
            };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.wpos=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.uv=v.uv;
                o.rest=_ChuvaUsarUV>.5?float3(v.uv*_ChuvaEscalaUV,0):v.rest.xyz;
                o.restN=_ChuvaUsarUV>.5?float3(0,0,1):v.restN.xyz;
                o.face=float4(o.restN,0);
                if(v.restN.w>5.0) // malhas feitas antes da 1.1 nao tem isto
                {
                    ch_pelo_vert(v.restN,v.restT.xyz,o.n,UnityObjectToWorldDir(v.tangent.xyz),o.face.w,o.gr,o.gw);
                    if(_ChuvaUsarUV<.5) o.face.xyz=ch_face(float2(v.restT.w,v.rest.w)); else o.gr.w=0.0;
                }
                // compara a pele na pose atual com a pose de repouso e leva a gravidade para la
                float3 rT=_ChuvaUsarUV>.5?float3(1,0,0):v.restT.xyz;
                o.queda=float3(0,-1,0);
                if(_ChuvaGravidade>.5 && dot(rT,rT)>.1 && dot(v.tangent.xyz,v.tangent.xyz)>.1)
                {
                    float3 nw=normalize(o.n), tw=UnityObjectToWorldDir(v.tangent.xyz);
                    tw=normalize(tw-nw*dot(tw,nw));
                    float3 rN=normalize(o.restN); rT=normalize(rT-rN*dot(rT,rN));
                    float lado=_ChuvaUsarUV>.5?v.tangent.w*unity_WorldTransformParams.w:1.0;
                    o.queda=-(rT*tw.y+cross(rN,rT)*(cross(nw,tw).y*lado)+rN*nw.y);
                }
                UNITY_TRANSFER_FOG(o,o.pos);
                if(_ChuvaForca<.002) o.pos=float4(2,2,2,1); // desligado: nao desenha nada
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float m=tex2D(_ChuvaMascara,TRANSFORM_TEX(i.uv,_ChuvaMascara)).r*_ChuvaForca;
                if(m<.004) return float4(0,0,0,0);
                float3 N=normalize(i.n), V=normalize(_WorldSpaceCameraPos-i.wpos);
                float3 rest=i.rest/_ChuvaTamanho;
                float px=max(length(ddx(rest)),length(ddy(rest)));
                float run=1.0-smoothstep(.55,.9,abs(_ChuvaGravidade>.5?N.y:normalize(i.restN).y));
                float tipo=round(i.face.w),pelo=0.0,peca=0.0;
                if(tipo>5.5) peca=saturate(i.gr.w*2.6-.2);
                else if(tipo>2.5) pelo=saturate(i.gr.w*1.6-.1);
                float relogio=(_ChuvaRelogio.x>.5?_ChuvaRelogio.y:_Time.y)*_ChuvaVelocidade;
                float3 rx=ddx(i.rest),ry=ddy(i.rest); float pxr=max(length(rx),length(ry));
                // como o tamanho das escamas muda em volta deste ponto, no repouso
                float3 fr=cross(rx,ry),dtam=(cross(ry,fr)*ddx(i.gr.w)+cross(fr,rx)*ddy(i.gr.w))/max(dot(fr,fr),1e-20)*1.4;

                // luz: direcional da cena, ou a direcao principal das light probes
                float3 shDir=unity_SHAr.xyz+unity_SHAg.xyz+unity_SHAb.xyz;
                float3 amb=max(0,ShadeSH9(float4(N,1)));
                bool temLuz=dot(_LightColor0.rgb,1)>.01;
                float3 L=temLuz?normalize(_WorldSpaceLightPos0.xyz+float3(0,1e-4,0)):normalize(shDir+float3(0,1e-3,0));
                float3 LC=temLuz?min(_LightColor0.rgb,2):amb;

                float4 total=float4(0,0,0,0);
                [branch] if(pelo>.004)
                    total=ch_pelo(i.rest,normalize(i.face.xyz),i.gr,N,i.gw,V,L,LC,amb,relogio,tipo,_ChuvaPeloTamanho,pxr,_ChuvaParadas*m,min(_ChuvaPele*3.0,.7),_ChuvaPelicula,_ChuvaBrilho)*m;
                // o resto (olhos, garras, focinho) molha como pele
                [branch] if(pelo<.996)
                {
                float3 poros; float2 filme; float tp=tipo>2.5?0.0:tipo;
                float4 r=ch_rain(rest,normalize(i.face.xyz),i.queda,run,relogio,_ChuvaParadas*m,_ChuvaEscorrendo*m,px,tp,poros,filme);
                float3 g=ch_surfgrad(r.xyz*_ChuvaRelevo,i.wpos,rest,N);
                float3 gp=ch_surfgrad(poros*_ChuvaPoros*(1.0-.6*filme.y),i.wpos,rest,N);
                float3 n=normalize(N-g-gp*.12), np=normalize(N-gp);
                // escamas e osso trocam os poros pelo relevo deles
                float fresta=0.0,luz=0.0; float3 vidro=float3(0,0,0);
                [branch] if(peca>.004)
                {
                    float3 Nr=normalize(i.face.xyz),G=i.gr.xyz-Nr*dot(i.gr.xyz,Nr); G/=max(length(G),1e-4);
                    float3 Gw=i.gw-N*dot(i.gw,N); Gw/=max(length(Gw),1e-4); float3 Sw=cross(N,Gw);
                    float3 q; float id=0.0,borda=0.0,suave=1.0; bool osso=abs(tipo-CH_OSSO)<.5,tuba=abs(tipo-CH_TUBARAO)<.5;
                    float esc=(osso?95.0:tuba?330.0:120.0)/_ChuvaEscamaTamanho,usado=esc;
                    if(osso) ch_osso(i.rest,Nr,G,cross(Nr,G),esc,q,fresta);
                    else if(tuba) ch_dentinhos(i.rest,Nr,G,cross(Nr,G),esc,q,fresta);
                    else
                    {
                        // gr.w acima de .5 diz o tamanho da escama neste lugar do corpo
                        float lugar=saturate(i.gr.w*2.0-1.0),aqui=lerp(.30,1.0,lugar); suave=lerp(.40,1.0,smoothstep(0.0,.25,lugar));
                        ch_escamas(i.rest,Nr,G,cross(Nr,G),esc,aqui,dtam,q,fresta,id,borda,usado);
                    }
                    float det=1.0-smoothstep(.10,tuba?.50:.38,pxr*usado);
                    fresta=lerp(osso?.08:tuba?.22:.30,fresta,det)*suave;
                    float forca=_ChuvaRelevoPeca*peca*suave*(tuba?.75:1.0)*lerp(.12,1.0,det)*saturate(m*1.5);
                    float3 nq=normalize(N+(Gw*q.x+Sw*q.y)*forca);
                    np=normalize(lerp(np,nq,peca)); luz=(dot(np,L)-dot(N,L))*saturate(m*1.5);
                    fresta*=peca*min(_ChuvaRelevoPeca,1.5)*m;
                    float bri=peca*m*min(_ChuvaPelicula,2.0);
                    if(tuba) // brilho de cetim, esticado de lado pelas quilhas
                        vidro=(LC*ch_fio(normalize(Gw+N*(q.x*.3)),L,V,26.0)*.17*saturate(dot(N,L)*2.0+.4)+amb*.03)*(1.0-fresta*.6)*bri;
                    else if(!osso)
                    {
                        // prateado: cada escama e um espelhinho virado um pouco para um lado, com um toque de furta-cor
                        float3 ne=normalize(np+Gw*(id-.5)*.7+Sw*(frac(id*7.3)-.5)*.7);
                        float esp=pow(saturate(dot(ne,normalize(L+V))),14.0)*1.5+pow(1.0-saturate(dot(ne,V)),3.0)*.45+.10*frac(id*13.7);
                        float3 prata=(LC*esp+amb*(.12+.22*frac(id*5.1)))*float3(.90,.97,1.0);
                        float3 iris=(.5+.5*cos(6.2831853*(dot(np,V)*1.6+id*.35+float3(0,.33,.67))))*(LC*saturate(dot(np,L)*.8+.2)+amb)*.12*(1.0-fresta);
                        vidro=(prata*.36+iris*esp)*(1.0-fresta*.8)*bri*lerp(.6,1.0,suave);
                    }
                    filme.x=lerp(filme.x,osso?.35+.3*filme.x:tuba?.30+.3*filme.x:.75+.25*filme.x,peca);
                }

                // reflexo do mundo so onde ha gota; a pelicula usa a luz ambiente
                float3 envG=amb;
                [branch] if(r.w>.01) envG=DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,reflect(-V,n),1),unity_SpecCube0_HDR);
                float4 res=ch_shade(N,V,L,LC,amb,envG,amb,n,np,g,r.w*saturate(m*4.0),filme,px,m,_ChuvaPele,_ChuvaPelicula,_ChuvaBrilho,_ChuvaCorInterna.rgb,tp);
                if(peca>.004)
                {
                    // o relevo aparece mesmo sem reflexo: um lado pega luz, o outro e as frestas escurecem
                    float seca=1.0-r.w*.6;
                    res.rgb+=(vidro+LC*max(luz,0.0)*(abs(tipo-CH_OSSO)<.5?.10:.13))*seca;
                    res.a=saturate(res.a+(saturate(-luz)*.55+fresta*(abs(tipo-CH_OSSO)<.5?.60:.42))*seca);
                }
                total=pelo>.004?lerp(res,total,pelo):res;
                }
                float3 cor=total.rgb; float a=total.a;
                UNITY_APPLY_FOG_COLOR(i.fogCoord,cor,float4(0,0,0,0));
                return float4(cor,a);
            }
            ENDCG
        }
    }
}
