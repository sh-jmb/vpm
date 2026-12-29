// Nucleo das gotas. As paradas sao calculadas no espaco; as escorrendo e os poros vem de texturas.
// Unidades: metros, y = para cima. Quem inclui declara os samplers e a macro CH_TEX.
#ifndef CHUVA_CORE
#define CHUVA_CORE
float2 ch_hash2(float2 p){
    float3 q=frac(float3(p.x,p.y,p.x)*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.xx+q.yz)*q.zy);
}
// gotas paradas: uma bolinha por cubo do espaco, e a gota e onde ela encosta na pele. Assim ela sai
// sempre redonda e inteira, sem lados, sem emenda e sem depender da malha.
// G = grade girada desta camada; esc = cubos por metro. o = posicao dentro da gota, e distancia (1 = fora)
void ch_bolinha(float3 p,float3x3 G,float esc,float t,float amount,inout float4 o){
    p=mul(G,p)*esc+esc*.37;
    float3 i=floor(p);
    float4 h=frac(i.xyzx*float4(.1031,.1030,.0973,.1099)); h+=dot(h,h.wzxy+33.33); h=frac((h.xxyz+h.yzzw)*h.zywx);
    // cada uma nasce, cresce e some no seu tempo. O que decide vale para a gota toda, nunca so um pedaco
    float ph=frac(t*.05+h.w*7.7+h.x);
    float grow=saturate(min(ph,1.0-ph)*5.5)*saturate((amount*1.05-frac(h.y*5.3+h.z))*14.0);
    float r=(.21+.15*h.w*h.w)*sqrt(grow)+1e-4;
    float3 d=(p-i-.37-h.xyz*.26)/r;
    float x=dot(d,d);
    if(o.w>=1.0&&x<1.0&&grow>.02) o=float4(mul(d,G),x);
}
// gotas escorrendo, uma velocidade por coluna. inteira = 1 solta, 0 sumiu: ela encolhe, nao e cortada
// retorna (inclinacao, agua, trilha)
float4 ch_escorre(float2 p,float esc,float t,float amount,float seed,float inteira,float2 dx,float2 dy){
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
    if(r.x>amount) return float4(0,0,0,0);
    float lado=frac(r.y*7.0)>.5?-1.0:1.0;
    float2 uv=float2((lado<0.0?1.0-fx:fx)+floor(r.y*8.0),u.y);
    float2 e=esc/float2(.288,.5);
    float4 k=CH_TEX(_ChuvaTexEscorre,uv*float2(.125,.5),dx*e,dy*e);
    float v=saturate((k.b-1.0+inteira)/max(inteira,.05));
    return float4((k.rg-.5)*float2(3.0*lado,3.0)*smoothstep(0.0,.08,v)*step(.01,inteira),v,k.a*inteira);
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
// o mais proximo dos 26 lados (frente, quinas e cantos). folga = distancia ate a divisa com o vizinho
float3 ch_lado(float3 n,out float folga){
    float3 g=abs(n),sg=float3(n.x<0.0?-1.0:1.0,n.y<0.0?-1.0:1.0,n.z<0.0?-1.0:1.0);
    float ma=max(g.x,max(g.y,g.z)),mi=min(g.x,min(g.y,g.z)),so=g.x+g.y+g.z;
    float3 v=float3(ma,(so-mi)*.70710678,so*.57735027); // frente, quina, canto
    float3 d;
    if(v.x>=max(v.y,v.z)){ d=step(ma,g); folga=v.x-max(v.y,v.z); }
    else if(v.y>=v.z){ d=(1.0-step(g,mi))*.70710678; folga=v.y-max(v.x,v.z); }
    else { d=float3(.57735027,.57735027,.57735027); folga=v.z-max(v.x,v.y); }
    return d*sg;
}
// dois eixos deitados em relacao a d
void ch_eixos(float3 d,out float3 T,out float3 B){
    T=abs(d.y)>.9?float3(1,0,0):normalize(float3(d.z,0,-d.x)); B=cross(d,T);
}
// inclinacao em xyz (espaco de repouso), agua em w. poros e filme (agua acumulada, trilha) saem separados
// n = para onde a superficie aponta; queda = gravidade levada para a pose de repouso;
// run = quanto a pele esta em pe no mundo. tipo: 0 = pele, 1 = cabelo ou pelo, 2 = roupa
float4 ch_rain(float3 p,float3 n,float3 queda,float run,float t,float qp,float qe,float px,float tipo,out float3 poros,out float2 filme){
    float3 dx=ddx(p),dy=ddy(p);
    // a normal suave pode mentir em pontas finas; quando ela discorda da face, vale a face
    float3 f=cross(dx,dy); float lf=length(f);
    if(lf>1e-14){ f/=lf; f=dot(f,n)<0.0?-f:f; n=normalize(lerp(f,n,smoothstep(.8,.93,dot(f,n)))); }
    bool cabelo=tipo>.5&&tipo<1.5, roupa=tipo>1.5;
    float perto=1.0-smoothstep(.0012,.0045,px);
    poros=float3(0,0,0);

    // escorrendo: desce em linha pela direcao da queda. so dois jeitos de olhar (de frente e de lado),
    // e a gota encolhe ate sumir antes de chegar na troca
    float4 a=float4(0,0,0,0); float trilha=0.0;
    CH_BRANCH if(!roupa && run*qe*perto>.02){
        float folga; float3 D=ch_lado(normalize(queda),folga),T,B; ch_eixos(D,T,B);
        float nt=abs(dot(n,T)),nb=abs(dot(n,B));
        bool frente=nt<nb; float3 U=frente?T:B; float s=dot(n,frente?B:T);
        float inteira=run*smoothstep(0.0,.05,folga)*smoothstep(.04,.34,abs(nt-nb));
        // no cabelo a gota e menor e desce mais depressa
        float e=cabelo?1.7:1.0, te=cabelo?t*2.4:t;
        float2 q=float2(dot(p,U)+(frente?0.0:3.7)+(s<0.0?1.9:0.0),-dot(p,D))*e;
        float2 qx=float2(dot(dx,U),-dot(dx,D))*e, qy=float2(dot(dy,U),-dot(dy,D))*e;
        float4 k=ch_escorre(q,1.0,te,qe,3.0,inteira,qx,qy);
        float4 b=ch_escorre(q+.113,1.55,te*1.2,qe*.8,11.0,inteira,qx,qy);
        float2 g=k.z>b.z?k.xy:b.xy;
        a=float4(U*g.x-D*g.y,max(k.z,b.z))*perto; trilha=max(k.w,b.w)*perto;
    }

    // paradas: quatro camadas, da maior para a menor, em grades giradas para nao alinhar com o corpo
    // cabelo segura gotas pequenas e poucas; no tecido quase nenhuma fica por cima
    float4 o=float4(0,0,0,0);
    CH_BRANCH if(perto>.01){
        float k=cabelo?1.6:roupa?1.9:1.0;
        float q=qp*(cabelo?.5:roupa?.3:1.0)*(1.0-smoothstep(.88,.99,trilha)); // a gota que passa leva as outras
        float3 r=p*k; float4 s=float4(0,0,0,1);
        ch_bolinha(r,float3x3(0.36,0.48,-0.8,-0.8,0.6,0,0.48,0.64,0.6),52.0,t,q,s);
        ch_bolinha(r,float3x3(-0.6384,-0.0512,-0.768,-0.768,-0.024,0.64,-0.0512,0.9984,-0.024),98.0,t*1.3,q,s);
        ch_bolinha(r,float3x3(-0.557504,-0.828672,0.04992,0.04992,0.02656,0.9984,-0.828672,0.559104,0.02656),140.0,t*1.2,q,s);
        ch_bolinha(r,float3x3(0.486198,-0.732856,0.475955,0.475955,0.678874,0.559104,-0.732856,-0.0453018,0.678874),205.0,t*1.6,q,s);
        // a pele corta a bolinha num circulo: mede dentro dele, para toda gota ter o mesmo volume
        CH_BRANCH if(s.w<1.0){
            float h=dot(s.xyz,n); float3 d=(s.xyz-n*h)/sqrt(max(1.0-h*h,.02));
            d+=.07*sin(d.yzx*3.0+h*9.0);          // contorno um pouco irregular, como agua de verdade
            float x=dot(d,d),v=saturate(1.0-x);
            o=float4(-d*(.3+1.1*x)*smoothstep(0.0,.2,v),v)*perto;
        }
    }
    if(a.w>o.w*.5) o=a;

    // poros: relevo miudo, um lado so por pixel
    CH_BRANCH if(tipo<.5){
        float folga; float3 T,B; ch_eixos(ch_lado(n,folga),T,B);
        float2 c=(CH_TEX(_ChuvaTexPele,float2(dot(p,T),dot(p,B))*12.5,float2(dot(dx,T),dot(dx,B))*12.5,float2(dot(dy,T),dot(dy,B))*12.5).rg-.5)*1.5;
        poros=T*c.x+B*c.y;
    }

    // agua acumulada: calculada no volume do corpo, senao aparece um remendo em cada divisa
    float m;
    CH_BRANCH if(roupa){
        // o tecido absorve: manchas que crescem com a quantidade de agua ate encharcar tudo
        m=ch_ruido(p*13.0)*.55+ch_ruido(p*31.0+7.0)*.3+ch_ruido(p*83.0+3.0)*.15;
        float k=lerp(.78,.12,saturate(max(qp,qe)));
        m=smoothstep(k-.07,k+.07,m);
    } else {
        // na pele, manchas suaves que descem; no cabelo, mechas finas no sentido do comprimento
        float3 e=cabelo?float3(62.0,9.0,62.0):float3(17.0,7.0,17.0);
        m=ch_ruido(p*e)*.62+ch_ruido(p*e*2.3+7.0)*.38;
        m=smoothstep(.40,.68,m);
    }
    filme=float2(m,trilha*.3);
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
    float seco=.72;
    if(tipo>1.5){ pele=min(pele*2.6,.7); brFilme*=.12; brGota*=.7; seco=.06; }
    else if(tipo>.5){ pele=min(pele*1.7,.65); brFilme*=.8; seco=.6; }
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
