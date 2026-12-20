// titre: Dunes sous les étoiles
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<6;i++){ s+=a*noise(p); p=mat2(1.6,1.2,-1.2,1.6)*p+5.; a*=.5; } return s; }
// crête d'une dune : sommets adoucis, pente dissymétrique
float crest(float x,float s){ float a=x+s*3.1; return .55*sin(a)+.26*sin(a*1.9+s)+.13*sin(a*3.7+s*2.)+.10*(noise(vec2(a*1.3,s))-.5); }
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; vec2 P=iParallax; vec2 s=p+P*.012;
    vec3 c=mix(vec3(.30,.20,.36),vec3(.055,.075,.20),smoothstep(-.35,.30,p.y)); c=mix(c,vec3(.010,.014,.050),smoothstep(.1,1.1,p.y));
    c+=vec3(.85,.38,.24)*exp(-max(p.y+.22,0.)*5.)*.36;
    // voie lactée, en rotation très lente
    float ro=.62+t*.0022; vec2 m=mat2(cos(ro),-sin(ro),sin(ro),cos(ro))*(s-vec2(.15,-.35)); float bd=m.y-.30; float n=fbm(m*2.1+3.), n2=fbm(m*4.6+9.);
    float band=exp(-bd*bd*9.)*(.45+.9*n), core=exp(-bd*bd*42.); float dust=smoothstep(.43,.70,fbm(m*vec2(2.4,5.2)+20.))*exp(-pow(abs(bd+.02*sin(m.x*4.)),2.)*36.); float vis=smoothstep(-.30,.28,p.y);
    c+=(vec3(.26,.30,.56)*band*.85+vec3(.92,.62,.62)*core*n2*.62+vec3(.42,.20,.52)*band*n2*.55)*(1.-.86*dust)*vis;
    for(int k=0;k<4;k++){
        float f=float(k); vec2 g=m*(26.+24.*f), id=floor(g), u=fract(g)-.5; float h=hash(id+f*19.), th=.91-.17*exp(-bd*bd*10.)*step(1.5,f);
        if(h>th){ float l=length(u-(vec2(hash(id+1.),hash(id+2.))-.5)*.62), b=(h-th)/(1.-th); b=.18+.95*b*b*b; float tw=.72+.28*sin(t*(1.2+2.*hash(id+4.))+h*700.); c+=mix(vec3(.62,.76,1.),vec3(1.,.80,.60),hash(id+6.))*(smoothstep(.095,0.,l)*b+exp(-l*13.)*b*b*.14)*tw*vis*1.15; }
    }
    float sc=floor(t/7.), st=fract(t/7.)*7.; if(st<.9&&hash(vec2(sc,9.))>.25){ vec2 a=vec2(-1.3+2.2*hash(vec2(sc,1.)),.95-.35*hash(vec2(sc,2.))), d=normalize(vec2(1.,-.35-.3*hash(vec2(sc,3.)))); vec2 q=p-a-d*st*1.5; float al=dot(q,d); c+=vec3(.85,.92,1.)*exp(-abs(dot(q,vec2(-d.y,d.x)))*420.)*smoothstep(-.36,0.,al)*step(al,0.)*sin(st/.9*3.14); }
    // dunes, de la plus lointaine à la plus proche
    vec3 L=normalize(vec3(-.75,.45,.25));
    for(int i=0;i<5;i++){
        float f=float(i)/4., fr=mix(2.7,.95,f), am=mix(.050,.205,f), b=mix(-.27,-.86,pow(f,.85)); float x=p.x*fr+P.x*mix(.01,.10,f)*fr, sd=float(i)*1.7+.6;
        float h=b+am*crest(x,sd), y=h-p.y; if(y<-.004) continue;
        float e=.01, sl=(crest(x+e,sd)-crest(x-e,sd))/(2.*e)*am*fr;
        // l'arête sépare le versant éclairé du versant à l'ombre
        float wob=y*mix(2.2,.9,f); float sx=x+wob*(.55+.35*sin(x*.6+sd*2.)), ls=(crest(sx+.03,sd)-crest(sx-.03,sd))/.06; float lit=smoothstep(-.75,.85,ls+.14*(noise(vec2(x*5.,y*12.))-.5));
        vec3 fog=mix(vec3(.36,.235,.36),vec3(.085,.075,.16),f); vec3 ds=mix(fog*.80,vec3(.030,.030,.075),f), dl=mix(vec3(.60,.38,.40),vec3(.50,.32,.29),f);
        vec3 d=mix(ds,dl,lit*exp(-y*mix(3.5,1.4,f)));
        float rp=sin((y*mix(260.,105.,f)+noise(vec2(x*7.,y*14.))*4.+x*9.)*1.); d*=1.+rp*.075*f*smoothstep(.0,.1,y); d+=vec3(.9,.8,.9)*step(.9965,hash(floor(fc*.5)+floor(t*.6+hash(floor(fc*.5))*9.)))*lit*f*.22;
        d+=vec3(.95,.62,.50)*exp(-y*mix(150.,85.,f))*.34*smoothstep(-.3,.5,ls+.2); d=mix(d,fog,(1.-f)*.42);
        // sable soulevé par le vent
        c=mix(c,d,smoothstep(-.002,.002,y));
    }
    for(int i=0;i<3;i++){ float f=float(i), y=p.y+.36+.20*f; float w=fbm(vec2(p.x*1.6-t*(.10+.06*f),p.y*9.+f*5.+.6*sin(p.x*1.5+t*.1))); c+=vec3(.62,.42,.42)*smoothstep(.52,.85,w)*exp(-y*y*26.)*.26; }
    // feu de camp et tente
    vec2 k=p-vec2(-.74+P.x*.05,-.545); float fk=.82+.18*noise(vec2(t*6.,1.))+.10*sin(t*9.); c+=vec3(1.,.42,.12)*exp(-length(k*vec2(.8,1.9))*8.5)*.55*fk;
    vec2 te=k-vec2(-.135,-.008); float tn=max(abs(te.x)*.95+te.y*1.,-te.y)-.064; float ti=smoothstep(.0025,-.0025,tn); c=mix(c,mix(vec3(.80,.36,.13),vec3(.17,.085,.10),smoothstep(.045,-.05,te.x))*fk,ti); c=mix(c,vec3(1.,.70,.32)*fk,smoothstep(.002,-.002,max(abs(te.x-.012)*2.6+te.y-.040,-te.y-.062)));
    vec2 fl=k*vec2(1.,.62); fl.x+=(noise(vec2(k.y*40.-t*5.,2.))-.5)*.016*smoothstep(0.,.04,k.y); float fd=length(fl*vec2(1.+smoothstep(0.,.05,k.y)*1.6,1.)); c+=(vec3(1.,.50,.12)*smoothstep(.020,.004,fd)+vec3(1.,.85,.45)*smoothstep(.010,.0,fd))*fk*1.2*step(-.012,k.y);
    for(int i=0;i<7;i++){ float f=float(i), u=fract(t*.22+f*.143); vec2 e=vec2(.018*sin(t*1.3+f*4.)+.05*u*sin(f*9.),.02+u*.30); float l=length(k-e); c+=vec3(1.,.48,.12)*(.0000022/(l*l+.0000024))*(1.-u)*.8; }
    c=1.-exp(-c*1.55); c*=1.-.13*dot(p*.52,p*.52); o=vec4(c,1.);
}
