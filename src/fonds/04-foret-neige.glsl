// titre: Forêt enneigée
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<4;i++){ s+=a*noise(p); p=p*2.03+17.; a*=.5; } return s; }
// x: couverture, y: neige
vec2 pines(vec2 p,float layer,float t){
    vec2 res=vec2(0.);
    for(int k=-1;k<=1;k++){
        float id=floor(p.x)+float(k);
        float r=hash(vec2(id,layer)), r2=hash(vec2(id,layer+50.));
        float cx=id+.5+(r-.5)*.7, H=1.05+r2*1.05;
        float y=p.y/H;
        float sway=sin(t*.6+id*2.+layer)*.02*y*y;
        float x=abs(p.x-cx-sway);
        float tiers=9.+floor(r*4.);
        float f=fract(y*tiers);
        float env=(1.-y)*.34*H;
        float jag=(noise(vec2((p.x-cx)*26.,y*tiers*2.)+id*9.)-.5)*.05;
        float w=env*(.62+.48*(1.-f))+jag*(1.-y);
        float in_=smoothstep(.012,-.012,x-w)*step(0.,y)*step(y,1.);
        in_=max(in_,smoothstep(.035,.02,x)*step(y,.2)*step(-.3,y));
        float sn=in_*smoothstep(.42,.0,f)*smoothstep(.35,.75,noise(vec2(p.x*13.,y*tiers)+id))*(.35+.65*smoothstep(-w,w,p.x-cx));
        if(in_>res.x*.5) res.y=mix(res.y,sn,in_);
        res.x=max(res.x,in_);
    }
    return res;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y;
    float t=iTime; vec2 P=iParallax;
    vec3 c=mix(vec3(.36,.47,.62),vec3(.055,.095,.20),smoothstep(-.45,1.,p.y));
    vec2 mp=p-vec2(.75,.55)+P*.01;
    float md=length(mp);
    c+=vec3(.55,.65,.80)*exp(-md*2.6)*.5;
    c=mix(c,vec3(.95,.96,.93)*(.86+.14*fbm(mp*14.)),smoothstep(.128,.124,md));
    vec2 sg=p*34.; float sh=hash(floor(sg));
    if(sh>.94) c+=smoothstep(.13,0.,length(fract(sg)-.5))*smoothstep(.1,.8,p.y)*step(.15,md)*(.6+.4*sin(t+sh*600.))*.7;
    // collines lointaines
    float hl=-.08+.34*fbm(vec2(p.x*.9+4.+P.x*.02,1.));
    c=mix(c,mix(vec3(.36,.47,.62),vec3(.22,.31,.46),smoothstep(-.3,.3,p.y)),smoothstep(.004,-.004,p.y-hl));
    for(int i=0;i<5;i++){
        float f=float(i)/4.;
        float sc=mix(6.5,1.55,pow(f,.8));
        float base=mix(-.10,-.98,f);
        float x=p.x+P.x*mix(.015,.10,f)+f*3.7;
        float gy=base+.07*(noise(vec2(x*1.3,f*9.))-.5)+P.y*.02*f;
        vec2 tr=pines(vec2(x,p.y-gy+.03)*sc,float(i)*11.,t);
        vec3 fog=mix(vec3(.40,.51,.65),vec3(.16,.24,.37),f);
        vec3 tc=mix(fog*.92,vec3(.012,.030,.050),pow(f,.7)*.96);
        vec3 snow=mix(fog*1.05,vec3(.58,.68,.82),.35+.4*f);
        tc=mix(tc,snow,tr.y*.85);
        c=mix(c,tc,tr.x);
        vec3 gc=mix(fog*1.12,vec3(.42,.52,.68)*(.75+.3*fbm(vec2(x*3.,p.y*9.))),f);
        c=mix(c,gc,smoothstep(.006,-.006,p.y-gy));
        float mist=fbm(vec2(x*1.2-t*.035*(1.+f),p.y*3.+f*8.));
        c=mix(c,vec3(.48,.58,.72),exp(-abs(p.y-gy)*5.)*mist*.42*(1.-f*.65));
    }
    // neige
    for(int i=0;i<7;i++){
        float fi=float(i), s=mix(16.,2.6,fi/6.);
        vec2 q=(p+P*.02*(fi+1.)*.6)*s;
        q.y+=t*mix(1.4,1.1,fi/6.); q.x+=sin(t*.35+q.y*.35+fi*2.)*.6+t*.22;
        vec2 id=floor(q), g=fract(q)-.5;
        float h=hash(id+fi*37.);
        vec2 off=(vec2(h,hash(id+fi*13.+5.))-.5)*.65;
        float r=mix(.05,.10,hash(id+2.+fi)), bl=fi>4.5?.09:.035;
        c+=vec3(.9,.95,1.)*smoothstep(r+bl,r-bl*.6,length(g-off))*step(.64,h)*(fi>4.5?.32:.62);
    }
    c*=1.-.16*dot(p*.5,p*.5);
    o=vec4(c,1.);
}
