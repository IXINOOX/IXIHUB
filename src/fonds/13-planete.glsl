// titre: Planète aux anneaux
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<6;i++){ s+=a*noise(p); p=mat2(1.6,1.2,-1.2,1.6)*p+17.; a*=.5; } return s; }
const float R=1.;
float ringDens(float r){
    float d=.35+.65*noise(vec2(r*38.,1.)); d*=.55+.45*noise(vec2(r*130.,4.));
    d*=smoothstep(1.32,1.40,r)*smoothstep(2.42,2.30,r);
    d*=1.-.92*smoothstep(.035,.012,abs(r-1.96)); return d*(.45+.55*smoothstep(1.35,1.65,r));
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; vec2 P=iParallax;
    // ciel profond
    vec2 s=p+P*.01; vec2 w=vec2(fbm(s*.9+t*.004),fbm(s*.9+7.));
    float n=fbm(s*1.1+w*1.5), n2=fbm(s*1.7-w+11.);
    vec3 c=vec3(.006,.008,.022)+vec3(.05,.13,.24)*pow(n,2.2)*1.5+vec3(.36,.10,.26)*pow(n2,3.6)*1.7;
    for(int k=0;k<3;k++){
        vec2 g=(p+P*.006*float(k+1))*(24.+26.*float(k)), id=floor(g), f=fract(g)-.5; float h=hash(id+float(k)*19.);
        if(h>.90){ float l=length(f-(vec2(hash(id+1.),hash(id+2.))-.5)*.6); c+=mix(vec3(.65,.80,1.),vec3(1.,.80,.62),hash(id+6.))*smoothstep(.10,0.,l)*(h-.90)*11.*(.75+.25*sin(t*(1.+h)+h*400.)); }
    }
    // étoile filante
    float sc=floor(t/9.), st=fract(t/9.)*9.; if(st<1.1){ vec2 a=vec2(-1.2+2.*hash(vec2(sc,1.)),.95-.4*hash(vec2(sc,2.))), d=normalize(vec2(1.,-.42)); vec2 q=p-a-d*st*1.5; float al=dot(q,d); c+=vec3(.8,.9,1.)*exp(-abs(dot(q,vec2(-d.y,d.x)))*420.)*smoothstep(-.42,0.,al)*step(al,0.)*sin(st/1.1*3.14); }
    // géométrie (projection orthographique)
    vec2 q=(p-vec2(.42,-.06)+P*.03)/.60; float ca=cos(-.36),sa=sin(-.36); q=mat2(ca,-sa,sa,ca)*q;
    vec3 L=normalize(vec3(-.78,.34,.52)); float tilt=.30; vec3 N=normalize(vec3(0.,cos(tilt),sin(tilt)));
    float r=length(q), px=2./iResolution.y/.6;
    // anneaux : intersection avec le plan N.x=0
    float z=-q.y*N.y/N.z; vec3 rp=vec3(q,z); float rr=length(rp);
    float rd=ringDens(rr); vec3 rc=mix(vec3(.72,.55,.42),vec3(1.,.90,.76),noise(vec2(rr*24.,8.)));
    float bb=dot(rp,L), cc=dot(rp,rp)-R*R, sh=bb<0.?smoothstep(-.06,.06,bb*-1.*0.+(length(rp-bb*L)-R)):1.;
    vec2 gr=vec2(atan(rp.z,rp.x)*60.+t*1.2*(2.6-rr),rr*160.); rc*=.82+.36*noise(gr); rc*=(.06+.94*sh);
    rc+=vec3(1.,.95,.85)*step(.985,hash(floor(gr*1.6)))*sh*.35;
    bool front=z>0.;
    if(!front) c=mix(c,rc,rd*.95);
    // globe
    if(r<R+px){
        vec3 nrm=vec3(q,sqrt(max(0.,R-r*r))); float lat=dot(nrm,N);
        vec3 ex=vec3(1.,0.,0.), ez=cross(ex,N); float lon=atan(dot(nrm,ex),dot(nrm,-ez))+t*.022;
        vec2 uv=vec2(lon*1.6,lat*3.2); float tw=fbm(vec2(uv.x*2.,uv.y*2.6))-.5; float tw2=fbm(vec2(uv.x*5.+tw*3.,uv.y*8.))-.5;
        float b=lat*8.5+tw*1.15+tw2*.45; float s1=.5+.5*sin(b), s2=.5+.5*sin(b*2.3+1.4+tw2*2.);
        vec3 a=mix(vec3(.75,.42,.28),vec3(.98,.84,.64),s1); a=mix(a,vec3(.48,.27,.30),s2*.42); a=mix(a,vec3(1.,.93,.82),smoothstep(.62,.95,s1*s2)*.6);
        vec2 sp=vec2(mod(lon-.5+3.14159,6.28318)-3.14159,(lat+.34)*2.4); float sl=length(sp*vec2(1.,1.4)); a=mix(a,vec3(.82,.33,.20)*(.8+.5*sin(sl*38.-t*.2)*.3),smoothstep(.30,.20,sl)*.8);
        float df=dot(nrm,L), li=smoothstep(-.10,.95,df);
        // ombre des anneaux
        float k=-dot(nrm,N)/dot(L,N); if(k>0.){ float sr=length(nrm+L*k); li*=1.-.78*ringDens(sr); }
        vec3 g=a*(li*1.18+.008); float rim=pow(1.-nrm.z,3.); g+=vec3(1.,.62,.38)*rim*smoothstep(-.15,.7,df)*.55;
        c=mix(c,g,smoothstep(R+px,R-px,r));
    }
    float glow=exp(-max(r-R,0.)*11.)*smoothstep(-.35,.8,dot(normalize(vec3(q,.15)),L)); if(r>R) c+=vec3(1.,.55,.32)*glow*.26;
    if(front) c=mix(c,rc,rd*.95);
    // lune
    float ma=t*.03+2.5; vec2 mq=(p-vec2(-.98+.05*cos(ma),.42+.03*sin(ma))+P*.045)/.125; float mr=length(mq);
    if(mr<1.03){ vec3 mn=vec3(mq,sqrt(max(0.,1.-mr*mr))); float cr=fbm(mq*3.2+4.), cr2=noise(mq*9.); float e=fbm(mq*3.2+4.+.05)-cr; float d=clamp(dot(normalize(mn+vec3(e,e,0.)*1.6),L)*1.15,0.,1.); c=mix(c,mix(vec3(.40,.42,.50),vec3(.78,.78,.80),cr)*(.85+.25*cr2)*d+.004,smoothstep(1.02,.98,mr)); }
    c=1.-exp(-c*1.45); o=vec4(c,1.);
}
