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
// ruido no volume do corpo: nao tem emenda entre os lados
float ch_ruido(float3 p){
    float3 i=floor(p),f=p-i; f=f*f*(3.0-2.0*f);
    float4 q=frac(float4(i.x,i.x+1.0,i.y,i.y+1.0)*.1031);
    float2 z=frac(float2(i.z,i.z+1.0)*.1031);
    float4 x=q.xyxy,y=q.zzww;
    #define CH_CANTOS(zz) x*(y+33.33)+y*(zz+33.33)+zz*(x+33.33)
    float4 a=CH_CANTOS(z.x),b=CH_CANTOS(z.y);
    a=frac((x+y+2.0*a)*(z.x+a)); b=frac((x+y+2.0*b)*(z.y+b));
    float4 m=lerp(a,b,f.z); m.xy=lerp(m.xz,m.yw,f.x);
    return lerp(m.x,m.y,f.y);
}
// um plano. queda = direcao da gravidade neste plano. pele = (poros xy, agua acumulada, trilha)
// tipo: 0 = pele, 1 = cabelo ou pelo, 2 = roupa. inteira = 1 onde a gota sai sem deformar
float3 ch_plane(float2 p,float2 queda,float2 dx,float2 dy,float t,float run,float qp,float qe,float px,float inteira,float tipo,out float4 pele){
    bool cabelo=tipo>.5&&tipo<1.5, roupa=tipo>1.5;
    float perto=(1.0-smoothstep(.0012,.0045,px))*inteira;
    // cabelo segura gotas pequenas e poucas; no tecido quase nenhuma fica por cima
    float k=cabelo?1.6:roupa?1.9:1.0, q=qp*(cabelo?.5:roupa?.3:1.0);
    float3 s=ch_paradas(p,6.25*k,t,q,dx,dy);
    float3 s2=ch_paradas(p+.0437,13.7*k,t*1.3,q,dx,dy);
    s=lerp(s,s2,step(s.z,.01))*perto;
    float4 a=float4(0,0,0,0);
    if(!roupa && run*qe>.02){
        // no cabelo a gota e menor e desce mais depressa
        float e=cabelo?1.7:1.0, te=cabelo?t*2.4:t;
        // usa a direcao pronta mais proxima; na troca, uma some enquanto a outra aparece
        float ang=atan2(queda.x,-queda.y)/.5235988+12.0;
        float bin=floor(ang),mix2=smoothstep(.35,.65,ang-bin);
        float b0=bin>11.5?bin-12.0:bin, b1=b0>10.5?0.0:b0+1.0;
        CH_BRANCH if(mix2<1.0) a=ch_direcao(p*e,b0,te,qe*run,dx*e,dy*e)*(1.0-mix2);
        CH_BRANCH if(mix2>0.0){ float4 b=ch_direcao(p*e,b1,te,qe*run,dx*e,dy*e)*mix2; a=float4(a.xy+b.xy,max(a.z,b.z),max(a.w,b.w)); }
        a*=perto;
    }
    s*=1.0-smoothstep(0.0,.25,a.w);               // a trilha limpa as paradas
    float2 poros=float2(0,0); float molhado;
    if(roupa){
        molhado=0.0; // a mancha do tecido sai em ch_rain
    } else if(cabelo){
        // mechas molhadas, finas e no sentido do comprimento
        float2 e=float2(9.0,2.2);
        molhado=max(CH_TEX(_ChuvaTexPele,p*e,dx*e,dy*e).b*inteira,smoothstep(0.0,.4,a.w));
    } else {
        poros=(CH_TEX(_ChuvaTexPele,p*12.5,dx*12.5,dy*12.5).rg-.5)*1.5*inteira;
        molhado=max(CH_TEX(_ChuvaTexPele,p*2.8,dx*2.8,dy*2.8).b,smoothstep(0.0,.4,a.w));
    }
    pele=float4(poros,molhado,a.w);
    return a.z>s.z*.5?a.xyz:s;
}
// desenha um lado. d = um dos 26 lados (frente, quinas e cantos); a gota sai de frente para ele
void ch_lado(float3 d,float3 p,float3 queda,float run,float t,float qp,float qe,float px,float tipo,
             float3 dx,float3 dy,float3 wx,float3 wy,out float4 o,out float3 poros,out float2 filme){
    // u segue na horizontal e v sobe pela superficie: as colunas continuam de um lado para o outro
    float2 h=d.xz; float lh=length(h);
    float3 T=lh>.1?float3(h.y,0,-h.x)/lh:float3(1,0,0);
    float3 B=cross(d,T); if(lh>.1&&B.y<0.0) B=-B;
    float2 rx=float2(dot(dx,T),dot(dx,B)), ry=float2(dot(dy,T),dot(dy,B));
    // quanto a pele de agora esta esticada em relacao ao desenho: 1 = nada. Muito esticada, a gota some
    float3 a=wx*ry.y-wy*rx.y, b=wy*rx.x-wx*ry.x;
    float aa=dot(a,a),bb=dot(b,b),ab=dot(a,b),tr=aa+bb;
    float estica=tr/(2.0*sqrt(max(aa*bb-ab*ab,tr*tr*1e-6)+1e-30));
    float inteira=1.0-smoothstep(1.2,1.6,estica);
    float2 q=float2(dot(queda,T),dot(queda,B));
    float forca=run*smoothstep(.15,.45,length(q));
    // cada lado comeca num ponto diferente do desenho, para o padrao nao se repetir
    float az=lh>.1?round(atan2(h.x,h.y)/.7853982)+4.0:9.0;
    float2 uv=float2(dot(p,T)+az*2.137,dot(p,B)+(d.y>.1?1.31:d.y<-.1?2.77:0.0));
    float4 c; float3 k=ch_plane(uv,q,rx,ry,t,forca,qp,qe,px,inteira,tipo,c);
    o=float4(T*k.x+B*k.y,k.z); poros=T*c.x+B*c.y; filme=c.zw;
}
// inclinacao em xyz (espaco de repouso), agua em w. poros e filme saem separados
// n = para onde a superficie aponta de verdade; queda = gravidade levada para a pose de repouso;
// run = quanto a pele esta em pe no mundo; w = posicao no mundo
float4 ch_rain(float3 p,float3 n,float3 w,float3 queda,float run,float t,float qp,float qe,float px,float tipo,out float3 poros,out float2 filme){
    float3 dx=ddx(p),dy=ddy(p),wx=ddx(w),wy=ddy(w);
    // a normal suave pode mentir em pontas finas; quando ela discorda da face, vale a face
    float3 f=cross(dx,dy); float lf=length(f);
    if(lf>1e-14){ f/=lf; f=dot(f,n)<0.0?-f:f; n=normalize(lerp(f,n,smoothstep(.8,.93,dot(f,n)))); }
    // o lado mais proximo dos 26. Um so por pixel: misturar dois dobrava o peso
    float3 g=abs(n),sg=float3(n.x<0.0?-1.0:1.0,n.y<0.0?-1.0:1.0,n.z<0.0?-1.0:1.0);
    float ma=max(g.x,max(g.y,g.z)),mi=min(g.x,min(g.y,g.z)),so=g.x+g.y+g.z;
    float3 v=float3(ma,(so-mi)*.70710678,so*.57735027); // frente, quina, canto
    float3 d; float folga;
    if(v.x>=max(v.y,v.z)){ d=step(ma,g); folga=v.x-max(v.y,v.z); }
    else if(v.y>=v.z){ d=(1.0-step(g,mi))*.70710678; folga=v.y-max(v.x,v.z); }
    else { d=float3(.57735027,.57735027,.57735027); folga=v.z-max(v.x,v.y); }
    float4 o;
    ch_lado(d*sg,p,queda,run,t,qp,qe,px,tipo,dx,dy,wx,wy,o,poros,filme);
    o*=smoothstep(0.0,.012,folga);                // a gota some na divisa, em vez de sair cortada
    CH_BRANCH if(tipo>1.5){
        // o tecido absorve: manchas que crescem com a quantidade de agua ate encharcar tudo
        float r=ch_ruido(p*13.0)*.55+ch_ruido(p*31.0+7.0)*.3+ch_ruido(p*83.0+3.0)*.15;
        float k=lerp(.78,.12,saturate(max(qp,qe)));
        filme.x=smoothstep(k-.07,k+.07,r);
    }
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
                float gota,float2 filme,float px,float m,float pele,float brFilme,float brGota,float3 interna,float tipo){
    float drop=gota;
    // cabelo escurece mais e brilha em mechas; roupa escurece na mancha e quase nao brilha
    float seco=.45;
    if(tipo>1.5){ pele=saturate(pele*2.6); brFilme*=.12; brGota*=.7; seco=.06; }
    else if(tipo>.5){ pele=saturate(pele*1.7); brFilme*=.8; seco=.6; }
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
    float aF=pele*m*lerp(seco,1.0,agua);
    return float4(lerp(cF,cG,drop),lerp(aF,saturate(aF+aG),drop));
}
#endif
