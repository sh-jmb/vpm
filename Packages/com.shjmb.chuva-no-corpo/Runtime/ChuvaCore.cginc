// Nucleo das gotas, versao leve: as formas vem prontas de 3 texturas.
// Unidades: metros, y = para cima. Quem inclui declara os samplers e a macro CH_TEX.
#ifndef CHUVA_CORE
#define CHUVA_CORE
float2 ch_hash2(float2 p){
    float3 q=frac(float3(p.x,p.y,p.x)*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.xx+q.yz)*q.zy);
}
// gotas paradas. cada uma nasce, cresce e some no seu tempo. retorna (inclinacao, perfil)
float3 ch_paradas(float2 p,float esc,float t,float amount,float2 dx,float2 dy){
    float4 k=CH_TEX(_ChuvaTexGotas,p*esc,dx*esc,dy*esc);
    float ph=frac(t*.05+k.a*3.7);
    float grow=smoothstep(0.0,.18,ph)*(1.0-smoothstep(.82,1.0,ph))*saturate((amount*1.05-k.a)*14.0);
    float v=saturate((k.b-1.0+grow)/max(grow,.05));
    return float3((k.rg-.5)*3.0*smoothstep(0.0,.08,v),v);
}
// gotas escorrendo, uma velocidade por coluna. retorna (inclinacao, agua, trilha)
float4 ch_escorre(float2 p,float esc,float t,float amount,float seed,float2 dx,float2 dy){
    float2 u=p*esc/float2(.036,.25);              // x = colunas, y = gotas
    float col=floor(u.x); float2 c=ch_hash2(float2(col,seed));
    // caminho torto, fixo na pele; some na beira da coluna
    u.x+=(sin(p.y*38.0+c.x*40.0)*.10+sin(p.y*91.0+c.y*40.0)*.04);
    float fx=saturate(u.x-col);
    // prende e solta: a velocidade varia, mas nunca volta para cima
    float w=.7+c.x*.9;
    u.y+=c.x*9.0+(t+.55*sin(t*w+c.y*6.28)/w+.38*sin(t*w*2.3+c.x*6.28)/(w*2.3))*(.55+.9*c.y)*.18;
    float row=floor(u.y);
    float2 r=ch_hash2(float2(col*1.7+seed,row));
    float2 uv=float2((frac(r.y*7.0)>.5?1.0-fx:fx)+floor(r.y*8.0),u.y);
    float2 e=esc/float2(.288,.5);
    float4 k=CH_TEX(_ChuvaTexEscorre,uv*float2(.125,.5),dx*e,dy*e)*step(r.x,amount);
    if(r.x>amount) k.rg=float2(.5,.5);
    float2 g=(k.rg-.5)*3.0; if(frac(r.y*7.0)>.5) g.x=-g.x;
    return float4(g,k.b,k.a);
}
// as duas camadas de gotas escorrendo, giradas para uma direcao de queda
float4 ch_direcao(float2 p,float bin,float t,float amount,float2 dx,float2 dy){
    float a=bin*.5235988; float s=sin(a),c=cos(a);          // 12 direcoes, de 30 em 30 graus
    #define CH_GIRA(v) float2(dot(v,float2(c,s)),dot(v,float2(-s,c)))
    float2 q=CH_GIRA(p),qx=CH_GIRA(dx),qy=CH_GIRA(dy);
    float sd=bin*5.0;
    float4 k=ch_escorre(q,1.0,t,amount,3.0+sd,qx,qy);
    float4 b=ch_escorre(q+.113,1.55,t*1.2,amount*.8,11.0+sd,qx,qy);
    k=float4(k.z>b.z?k.xyz:b.xyz,max(k.w,b.w));
    return float4(k.x*c-k.y*s,k.x*s+k.y*c,k.z,k.w);
}
// um plano. queda = direcao da gravidade neste plano. pele = (poros xy, agua acumulada, trilha)
float3 ch_plane(float2 p,float2 queda,float2 dx,float2 dy,float t,float run,float qp,float qe,float px,out float4 pele){
    float perto=1.0-smoothstep(.0012,.0045,px);
    float3 s=ch_paradas(p,6.25,t,qp,dx,dy);
    float3 s2=ch_paradas(p+.0437,13.7,t*1.3,qp,dx,dy);
    s=lerp(s,s2,step(s.z,.01))*perto;
    float4 a=float4(0,0,0,0);
    if(run*qe>.02){
        // usa a direcao pronta mais proxima; na troca, uma some enquanto a outra aparece
        float ang=atan2(queda.x,-queda.y)/.5235988+12.0;
        float bin=floor(ang),mix2=smoothstep(.35,.65,ang-bin);
        float b0=bin>11.5?bin-12.0:bin, b1=b0>10.5?0.0:b0+1.0;
        CH_BRANCH if(mix2<1.0) a=ch_direcao(p,b0,t,qe*run,dx,dy)*(1.0-mix2);
        CH_BRANCH if(mix2>0.0){ float4 b=ch_direcao(p,b1,t,qe*run,dx,dy)*mix2; a=float4(a.xy+b.xy,max(a.z,b.z),max(a.w,b.w)); }
        a*=perto;
    }
    s*=1.0-smoothstep(0.0,.25,a.w);               // a trilha limpa as paradas
    float2 poros=(CH_TEX(_ChuvaTexPele,p*12.5,dx*12.5,dy*12.5).rg-.5)*1.5;
    float molhado=CH_TEX(_ChuvaTexPele,p*2.8,dx*2.8,dy*2.8).b;
    pele=float4(poros,max(molhado,smoothstep(0.0,.4,a.w)),a.w);
    return a.z>s.z*.5?a.xyz:s;
}
// inclinacao em xyz (espaco de repouso), agua em w. poros e filme saem separados
// queda = gravidade levada para a pose de repouso; run = quanto a pele esta em pe no mundo
float4 ch_rain(float3 p,float3 n,float3 queda,float run,float t,float qp,float qe,float px,out float3 poros,out float2 filme){
    float3 dx=ddx(p),dy=ddy(p);
    // quase todo pixel usa um plano so; dois apenas na faixa de encontro
    float3 w=n*n; w*=w; w*=w; w/=max(w.x+w.y+w.z,1e-5); w=max(w-.22,0.0); w/=max(w.x+w.y+w.z,1e-5);
    float3 forca=float3(length(queda.zy),length(queda.xz),length(queda.xy));
    forca=run*smoothstep(.15,.45,forca);
    float4 o=float4(0,0,0,0),c; float3 k; poros=float3(0,0,0); filme=float2(0,0);
    CH_BRANCH if(w.z>0.0){k=ch_plane(p.xy+(n.z>0.0?0.0:5.3),queda.xy,dx.xy,dy.xy,t,forca.z,qp,qe,px,c)*w.z; o+=float4(k.x,k.y,0,k.z); poros+=float3(c.x,c.y,0)*w.z; filme+=c.zw*w.z;}
    CH_BRANCH if(w.x>0.0){k=ch_plane(p.zy+(n.x>0.0?2.1:7.9),queda.zy,dx.zy,dy.zy,t,forca.x,qp,qe,px,c)*w.x; o+=float4(0,k.y,k.x,k.z); poros+=float3(0,c.y,c.x)*w.x; filme+=c.zw*w.x;}
    CH_BRANCH if(w.y>0.0){k=ch_plane(p.xz+3.7,queda.xz,dx.xz,dy.xz,t,forca.y,qp,qe,px,c)*w.y; o+=float4(k.x,0,k.y,k.z); poros+=float3(c.x,0,c.y)*w.y; filme+=c.zw*w.y;}
    o.w=smoothstep(.03,.30,o.w);
    return o;
}
// perturba a normal usando so derivadas de tela (nao precisa de tangente)
float3 ch_surfgrad(float3 g,float3 P,float3 rest,float3 N){
    float3 dx=ddx(P),dy=ddy(P),rx=ddx(rest),ry=ddy(rest);
    float3 r1=cross(dy,N),r2=cross(N,dx); float det=dot(dx,r1);
    float esc=length(dx)/max(length(rx),1e-7);
    float3 s=(det<0.0?-1.0:1.0)*(r1*dot(g,rx)+r2*dot(g,ry))*esc/max(abs(det),1e-12);
    float l=length(s); return s*min(1.0,1.8/max(l,1e-5));
}
float ch_ggx(float3 n,float3 v,float3 l,float r){
    float3 h=normalize(v+l); float a=r*r,a2=a*a,nh=saturate(dot(n,h)),d=nh*nh*(a2-1.0)+1.0;
    float vh=saturate(dot(v,h)); float f=.02+.98*pow(1.0-vh,5.0);
    return min(a2/(d*d)*f/max(4.0*vh*vh,.1),12.0)*saturate(dot(n,l)*4.0);
}
// cor (premultiplicada) e alfa da camada de agua
float4 ch_shade(float3 N,float3 V,float3 L,float3 LC,float3 amb,float3 envGota,float3 envFilme,float3 n,float3 np,float3 g,
                float gota,float2 filme,float px,float m,float pele,float brFilme,float brGota,float3 interna){
    float drop=gota;
    // pelicula: reflexo quebrado pelos poros, e so onde ha agua acumulada
    float longe=smoothstep(.0003,.0011,px), agua=saturate(filme.x)*m;
    float rug=lerp(lerp(.42,.30,agua),.44,longe*.6);
    float fF=.02+.98*pow(1.0-saturate(dot(np,V)),5.0);
    float3 cF=(LC*ch_ggx(np,V,L,rug)*3.2+envFilme*fF*.7)*brFilme*lerp(.12,1.0,agua)*m;
    // gota: transparente. quase nao escurece, reflete forte e concentra a luz do lado oposto
    float fG=.02+.98*pow(1.0-saturate(dot(n,V)),5.0);
    float3 cG=(LC*ch_ggx(n,V,L,.12)*5.0+envGota*fG)*brGota;
    float lente=saturate(dot(normalize(N+g*1.3),L)-dot(N,L));
    float sombra=saturate(dot(N,L)-dot(normalize(N+g),L));
    cG+=interna*(LC*.55+amb*.15)*lente*smoothstep(0.0,.35,lente);
    float aG=saturate(sombra*.95);
    cG+=interna*interna*(LC+amb)*aG*.16; // a sombra dentro da gota e quente, nao preta
    float aF=pele*m*lerp(.45,1.0,agua);
    return float4(lerp(cF,cG,drop),lerp(aF,saturate(aF+aG),drop));
}
#endif
