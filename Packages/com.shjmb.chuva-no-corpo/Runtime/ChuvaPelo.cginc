// Pelo molhado: mechas em ponta, como telhas, deitadas no sentido em que o pelo cresce.
// Tudo na pose de repouso, em metros, para o desenho ficar preso no corpo.
#ifndef CHUVA_PELO
#define CHUVA_PELO
#define CH_PELUGEM 3
#define CH_MECHAS 4
#define CH_VOLUME 5
#define CH_ESCAMAS 6
#define CH_OSSO 7
#define CH_TUBARAO 8
#define CH_PERTO 3.0  // ate aqui (metros) o volume aparece inteiro
#define CH_LONGE 4.0  // daqui em diante so a camada lisa
float3 ch_h3(float3 p){ p=frac(p*float3(.1031,.1030,.0973)); p+=dot(p,p.yxz+33.33); return frac((p.xxy+p.yxx)*p.zyx); }
float ch_n1(float x,float s){ float i=floor(x),f=x-i; f=f*f*(3.0-2.0*f); return lerp(ch_h3(float3(i,s,7)).x,ch_h3(float3(i+1.0,s,7)).x,f); }
// para onde a face aponta, guardado em duas contas (octaedro)
float3 ch_face(float2 e){
    float3 q=float3(e,1.0-abs(e.x)-abs(e.y));
    if(q.z<0.0) q.xy=(1.0-abs(e.yx))*float2(e.x<0.0?-1.0:1.0,e.y<0.0?-1.0:1.0);
    return normalize(q);
}
// restN.w = 10 + tipo + angulo do pelo; o comprimento de restN menos 1 diz quanto pelo ha ali
void ch_pelo_vert(float4 restN,float3 restT,float3 nw,float3 tw,out float tipo,out float4 gr,out float3 gw){
    float w=restN.w-10.0; tipo=round(w); gr=float4(0,0,0,0); gw=float3(0,0,0);
    if(tipo<2.5||dot(restT,restT)<.1||dot(tw,tw)<.1) return;
    float s,c; sincos((w-tipo)/.9*6.2831853,s,c);
    float3 rN=normalize(restN.xyz),rT=normalize(restT-rN*dot(restT,rN));
    nw=normalize(nw); tw=normalize(tw-nw*dot(tw,nw));
    gr=float4(rT*c+cross(rN,rT)*s,saturate(length(restN.xyz)-1.0));
    gw=tw*c+cross(nw,tw)*s;
}
// h altura, e lado (-1 a 1), t da raiz a ponta; eixo = direcao da mecha em (sentido do pelo, lado)
struct ChMecha{ float h,e,t,fio,id; float2 eixo; };
void ch_mechas(float3 p,float3 N,float3 G,float3 S,float esc,float larg,inout ChMecha o){
    float3 q=p*esc,i=floor(q);
    [loop] for(uint k=0;k<27;k++){
        float3 c=i+float3(k%3u,(k/3u)%3u,k/9u)-1.0,r=ch_h3(c+esc),d=q-c-r;
        float dn=abs(dot(d,N)),a=dot(d,G),b=dot(d,S);
        if(dn>.75||a*a+b*b>1.1) continue;
        float3 r2=frac(r.yzx*37.7+r.zxy*19.3);
        float2 g=normalize(float2(1.0,(r2.x-.5)*.75));
        float L=.72+.28*r2.y,t=(a*g.x+b*g.y+L*.75)/(L*1.75);
        if(t<0.0||t>1.0) continue;
        float l=b*g.x-a*g.y+.10*sin(t*4.0+r2.z*6.0)*t;
        float w=larg*(1.0-pow(t,1.7))*smoothstep(0.0,.12,t+.05)*smoothstep(.75,.45,dn),e=l/max(w,1e-3);
        if(abs(e)>1.0) continue;
        float h=(.25+.75*t)*(.45+.55*(1.0-e*e))*(.75+.25*r2.z);
        if(h>o.h){ o.h=h; o.e=e; o.t=t; o.eixo=g; o.id=r2.z; o.fio=l*46.0+r2.x*90.0; }
    }
}
// brilho que corre ao longo do fio
float ch_fio(float3 T,float3 L,float3 V,float e){ float h=dot(T,normalize(L+V)); return pow(sqrt(saturate(1.0-h*h)),e); }

// escamas: discos que se cobrem como telhas, com a beirada livre no sentido do corpo.
// Tres tamanhos: a escama maior fica por cima, e a menor aparece onde a maior nao nasce.
// aqui = tamanho neste ponto (1 no tronco, menor no rosto, maos e pes), dt = como ele muda no repouso.
// n = inclinacao (sentido, lado, para fora), fresta escura, id da escama, usado = escamas por metro
void ch_escamas(float3 p,float3 N,float3 G,float3 S,float esc,float aqui,float3 dt,out float3 n,out float fresta,out float id,out float borda,out float usado){
    n=float3(0,0,1); fresta=1.0; id=0.0; borda=0.0; usado=esc/.38;
    [loop] for(uint l=0;l<3;l++){
        float E=esc/(l==0?1.0:l==1?.62:.38),corte=l==0?.80:l==1?.48:-1.0;
        // o tamanho vale no meio da escama, para ela nascer inteira ou nao nascer
        float folga=min(length(dt)*1.6/E,.25)+.06; if(aqui+folga<corte) continue;
        float3 q=p*E,i=floor(q); float melhor=-9.0,em=0.0; float2 m=float2(0,0);
        [loop] for(uint k=0;k<27;k++){
            float3 c=i+float3(k%3u,(k/3u)%3u,k/9u)-1.0,r=ch_h3(c+3.7+l*11.0),d=q-c-.5-(r-.5)*.5;
            float dn=abs(dot(d,N)); if(dn>.72) continue;
            // na frente a beirada e redonda; atras ela some debaixo das outras
            float a=dot(d,G)+.25,b=dot(d,S),e=length(float2(b/.74,(a>0.0?a/.80:a/1.25)));
            if(e>1.0) continue;
            float h=a-dn*.35+r.z*.10; if(h<=melhor) continue;
            if(l<2&&aqui-clamp(dot(dt,d)/E,-.25,.25)+(r.y-.5)*.10<corte) continue;
            melhor=h; m=float2(a,b); em=e; id=r.x;
        }
        if(melhor<-8.0) continue;
        usado=E; borda=smoothstep(.80,.97,em);
        float aneis=sin(em*34.0+id*6.0)*.055*(1.0-borda); float2 fora=normalize(m+1e-4);
        n=float3(m*float2(.42,.75)+fora*(aneis+borda*.85)+float2(-.16,(id-.5)*.22),1.0);
        // a raiz fica na sombra da escama de cima
        fresta=saturate(1.0-smoothstep(-.35,.15,m.x))*.75+borda*.55;
        break;
    }
}
// tubarao: dentinhos em ponta, com tres quilhas no comprimento
void ch_dentinhos(float3 p,float3 N,float3 G,float3 S,float esc,out float3 n,out float fresta){
    // grade torta em relacao ao corpo, para nao aparecerem fileiras
    const float3x3 R=float3x3(-0.6384,-0.0512,-0.7680,-0.7680,-0.0240,0.6400,-0.0512,0.9984,-0.0240);
    p+=float3(sin(p.y*61.0),sin(p.z*53.0),sin(p.x*57.0))*.004;
    p=mul(R,p); N=mul(R,N); G=mul(R,G); S=mul(R,S);
    float3 q=p*esc,i=floor(q); float melhor=-9.0,em=0.0,id=0.0; float2 m=float2(0,0);
    [loop] for(uint k=0;k<27;k++){
        float3 c=i+float3(k%3u,(k/3u)%3u,k/9u)-1.0,r=ch_h3(c+5.1),d=q-c-.5-(r-.5)*.8;
        float dn=abs(dot(d,N)); if(dn>.85) continue;
        float a=dot(d,G)+.2,b=dot(d,S)/.80,ab=abs(b);
        // tres pontas na beirada: a do meio passa das outras
        float ponta=.88-.62*ab+.13*cos(ab*9.4),e=max(ab,a>0.0?a/max(ponta,.05):-a/1.1);
        if(e>1.0) continue;
        float h=a-dn*.35+r.z*.12; if(h>melhor){ melhor=h; m=float2(a,b); em=e; id=r.x; }
    }
    if(melhor<-8.0){ n=float3(0,0,1); fresta=.35; return; }
    float borda=smoothstep(.78,.98,em);
    n=float3(-.10+borda*.35,sin(m.y*9.4)*.55*smoothstep(-.4,.1,m.x)+m.y*.35+(id-.5)*.12,1.0);
    fresta=saturate(1.0-smoothstep(-.4,.05,m.x))*.5+borda*.35+(.5-.5*cos(m.y*9.4))*.18;
}
#ifdef CHUVA_CORE
// osso: poros em regioes, sulcos rasos no comprimento e uma ondulacao larga
void ch_poros(float3 p,float3 N,float3 G,float3 S,float esc,float quantos,inout float2 g,inout float f){
    float3 q=p*esc,i=floor(q),r=ch_h3(i+9.1),d=q-i-.28-r.yzx*.44; if(frac(r.y*7.3+r.z)>quantos) return;
    // onde a superficie corta a bolinha, comprida no sentido do osso
    float h=dot(d,N),a=dot(d,G)*.6,b=dot(d,S),raio=.10+.22*r.x*r.z+.05*r.x,x=(a*a+b*b)/(raio*raio)+h*h*9.0;
    if(x>=1.0) return;
    g-=float2(a,b)/raio*1.7*smoothstep(1.0,.7,x); f=max(f,smoothstep(1.0,.15,x));
}
void ch_osso(float3 p,float3 N,float3 G,float3 S,float esc,out float3 n,out float fresta){
    float2 g=float2(0,0); fresta=0.0;
    // grade torta em relacao ao corpo, para os furinhos nao sairem em fileiras
    const float3x3 R=float3x3(0.36,0.48,-0.8,-0.8,0.6,0,0.48,0.64,0.6);
    float3 pr=mul(R,p),Nt=mul(R,N),Gt=mul(R,G),St=mul(R,S);
    // mais poroso em umas partes que em outras, como perto das juntas
    float onde=smoothstep(.35,.75,ch_ruido(p*esc*.22+4.0));
    ch_poros(pr,Nt,Gt,St,esc*1.5,.10+.30*onde,g,fresta);
    ch_poros(mul(R,pr)+1.7,mul(R,Nt),mul(R,Gt),mul(R,St),esc*3.1,.18+.60*onde,g,fresta);
    ch_poros(pr.yzx+4.1,Nt.yzx,Gt.yzx,St.yzx,esc*4.3,.15+.65*onde,g,fresta);
    ChMecha m=(ChMecha)0; ch_mechas(p,N,G,S,esc*.75,.15,m);
    if(m.h>0.0&&m.id<.55){ float k=smoothstep(0.0,.3,m.t)*smoothstep(1.0,.6,m.t); g+=float2(-m.eixo.y,m.eixo.x)*(-m.e*.75*k*(1.0-m.e*m.e)*2.0); fresta=max(fresta,(1.0-m.e*m.e)*.38*k); }
    // ondulacao: a inclinacao de um ruido largo
    float3 q=p*esc*.55; float c=ch_ruido(q),e=.25;
    float2 o=float2(ch_ruido(q+G*e)-c,ch_ruido(q+S*e)-c)/e; g-=o*.55; fresta=max(fresta,saturate(.42-c)*.9);
    n=float3(g,1.0);
}
// pelugem e mechas em uma camada so, por cima da pele. Devolve cor premultiplicada e alfa
float4 ch_pelo(float3 p,float3 Nr,float4 gr,float3 N,float3 gw,float3 V,float3 L,float3 LC,float3 amb,float t,float tipo,float tam,float px,
               float qp,float escuro,float brFilme,float brGota){
    bool fina=tipo<3.5;
    float3 G=gr.xyz-Nr*dot(gr.xyz,Nr); G/=max(length(G),1e-4); float3 S=cross(Nr,G);
    float3 Gw=gw-N*dot(gw,N); Gw/=max(length(Gw),1e-4); float3 Sw=cross(N,Gw);
    float esc=(fina?230.0:105.0)/tam,forca=fina?.55:1.0,bri=(fina?.38:.7)*brFilme;
    float k=105.0/esc,det=1.0-smoothstep(.0008*max(k,.7),.003*max(k,.7),px);
    // de longe as mechas viram um tom so
    float a=escuro*.72,sp=.035*bri; float3 n=N; float alto=.5;
    CH_BRANCH if(det>.01){
        ChMecha m=(ChMecha)0;
        ch_mechas(p,Nr,G,S,esc,.40,m); ch_mechas(p+3.1,Nr,G,S,esc*1.45,.40,m);
        float a1=escuro*.95,s1=0.0; alto=lerp(.5,m.h,det);
        if(m.h>0.0){
            float f=ch_n1(m.fio,m.id*50.0);
            float3 g=Gw*m.eixo.x+Sw*m.eixo.y,T=Sw*m.eixo.x-Gw*m.eixo.y;
            n=normalize(N+T*((m.e*.95+(f-.5)*.9)*det*forca)+g*((.25+m.t*.3)*forca*det));
            a1=escuro*(1.0-.55*m.h*forca)-(dot(n,L)-dot(N,L))*.35+pow(abs(m.e),4.0)*.18*forca;
            s1=ch_fio(normalize(g+N*((f-.5)*.7+.25)),L,V,70.0)*(.35+.65*f)*(1.0-m.e*m.e)*smoothstep(.1,.6,m.t)*saturate(dot(N,L)*2.0+.5)*.62*bri;
        }
        a=lerp(a,a1,det); sp=lerp(sp,s1,det);
    }
    float fr=pow(1.0-saturate(dot(n,V)),4.0)*.16;
    float3 c=LC*sp+(LC*.5+amb)*fr*(.3+alto)*min(brFilme,1.5); a=saturate(a);
    // contas de agua presas nas pontas
    float4 s=float4(0,0,0,1);
    CH_BRANCH if(det>.01&&qp>.01){
        float q=qp*(fina?1.4:.75);
        ch_bolinha(p,float3x3(0.36,0.48,-0.8,-0.8,0.6,0,0.48,0.64,0.6),118.0,t,q,s);
        ch_bolinha(p,float3x3(-0.557504,-0.828672,0.04992,0.04992,0.02656,0.9984,-0.828672,0.559104,0.02656),170.0,t*1.4,q,s);
    }
    if(s.w<1.0){
        float h=dot(s.xyz,Nr); float3 d=(s.xyz-Nr*h)/sqrt(max(1.0-h*h,.02)); d=Gw*dot(d,G)+Sw*dot(d,S);
        float x=dot(d,d),v=saturate(1.0-x); float3 b=normalize(N+d*(.4+1.3*x)); float e=smoothstep(.02,.25,v)*det;
        float3 g=(LC*(ch_ggx(b,V,L,.13)*6.0+saturate(dot(normalize(N-d*1.1),L)-dot(N,L))*.6)+(LC*.4+amb)*pow(1.0-saturate(dot(b,V)),4.0)*.7)*brGota;
        c=lerp(c,g,e); a=lerp(a,saturate(a*.55+saturate(dot(N,L)-dot(b,L))*.45),e);
    }
    return float4(c,a);
}
#endif
#endif
