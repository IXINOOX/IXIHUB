// titre: Terre de lave
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
vec2 hash2(vec2 p){ return vec2(hash(p),hash(p+37.7)); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<5;i++){ s+=a*noise(p); p=mat2(1.6,1.2,-1.2,1.6)*p+5.; a*=.5; } return s; }
// distance au bord des plaques (x) et identifiant (y)
vec2 plates(vec2 p,float t){
    vec2 i=floor(p), f=fract(p), mg,mr; float md=8.;
    for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){ vec2 g=vec2(x,y), o=hash2(i+g); o=.5+.34*sin(t*.05+6.28*o); vec2 r=g+o-f; float d=dot(r,r); if(d<md){ md=d; mr=r; mg=g; } }
    md=8.; for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++){ vec2 g=mg+vec2(x,y), o=hash2(i+g); o=.5+.34*sin(t*.05+6.28*o); vec2 r=g+o-f; if(dot(mr-r,mr-r)>.0001) md=min(md,dot(.5*(mr+r),normalize(r-mr))); }
    return vec2(md,hash(i+mg+3.));
}
vec3 fire(float h){ return vec3(1.,.28,.045)*h+vec3(1.,.55,.14)*h*h*.9+vec3(1.,.85,.55)*pow(h,5.)*.7; }
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; vec2 P=iParallax; p+=P*vec2(.02,.012); float hor=.10; vec3 c;
    // ciel de cendres
    float y=p.y-hor; vec2 q=vec2(p.x,y); float n=fbm(q*vec2(1.2,2.)+vec2(t*.025,-t*.03)+fbm(q*1.6+t*.02)*1.2);
    c=mix(vec3(.36,.085,.035),vec3(.030,.016,.024),smoothstep(0.,.8,y)); c+=vec3(.62,.16,.04)*pow(n,2.2)*smoothstep(.95,0.,y)*.95; c*=.65+.7*n;
    // volcan
    vec2 v=vec2(p.x+.46,y); float vh=.52*exp(-abs(v.x)*2.15)-.055*smoothstep(.10,.02,abs(v.x))+.030*(fbm(vec2(v.x*9.,2.))-.5);
    float gl=length(v-vec2(0.,.45)); float pulse=.8+.2*sin(t*.7)+.15*noise(vec2(t*2.,1.)); c+=vec3(1.,.30,.06)*exp(-gl*3.4)*.75*pulse;
    // panache
    vec2 pl=v-vec2(0.,.43); float pw=.06+.30*max(pl.y,0.), pa=smoothstep(pw*1.5,0.,abs(pl.x-.22*pl.y*pl.y-.05*sin(pl.y*5.-t*.3)))*smoothstep(-.02,.10,pl.y); float pn=fbm(vec2(pl.x*5.,pl.y*4.-t*.16)+n); c=mix(c,mix(vec3(.05,.03,.035),vec3(.55,.15,.05),exp(-pl.y*3.2)*pn*1.4),pa*smoothstep(.25,.60,pn+.12)*.92);
    // gerbes
    for(int i=0;i<16;i++){ float f=float(i), T=1.5+hash(vec2(f,1.)), k=floor(t/T+f*.37), u=fract(t/T+f*.37)*T; vec2 vel=vec2((hash(vec2(k,f))-.5)*.42,.36+.30*hash(vec2(f,k))); vec2 e=vec2(0.,.45)+vel*u-vec2(0.,.30)*u*u; float l=length(v-e); c+=fire(.9)*(.0000085/(l*l+.0000075))*smoothstep(T,T*.4,u); }
    if(y<vh){
        float rk=fbm(v*vec2(14.,9.)); vec3 m=mix(vec3(.020,.013,.016),vec3(.085,.045,.040),rk); m+=vec3(.40,.10,.03)*exp(-y*9.)*.35;
        for(int i=0;i<3;i++){ float f=float(i)-1.; float x=f*.05+(f*.34+.08*f*f)*(.46-y)*1.25+.035*(noise(vec2(y*9.,f*5.))-.5)*smoothstep(.45,.3,y)*2.; float w=.005+.010*smoothstep(.45,.0,y), l=abs(v.x-x); float fl=.65+.5*noise(vec2(y*16.+t*.7,f)); c=c; m+=fire(smoothstep(w,0.,l)*fl)*smoothstep(-.01,.04,y)+vec3(.8,.18,.03)*exp(-l*34.)*.22; }
        c=mix(c,m,smoothstep(0.,.004,vh-y));
    }
    float r2=.015+.085*fbm(vec2(p.x*3.+4.,6.)); c=mix(c,vec3(.032,.016,.018),smoothstep(.004,-.004,y-r2));
    if(y<0.){
        float z=.42/(-y+.045); vec2 g=vec2(p.x*z+P.x*.02*z,z*1.55+t*.012)*1.05; vec2 gw=g+(vec2(noise(g*2.6),noise(g*2.6+9.))-.5)*.34;
        vec2 pt=plates(gw,t); float wd=.035+.10*smoothstep(.45,.72,fbm(g*.45+3.)), e=pt.x+(noise(g*11.)-.5)*.035;
        float fl=fbm(g*2.6+vec2(t*.07,-t*.05)+fbm(g*3.+t*.05)), pu=.72+.28*sin(t*.5+pt.y*20.);
        float lava=smoothstep(wd+.025,wd-.025,e); float rk=fbm(gw*5.+pt.y*9.); vec3 rc=mix(vec3(.016,.012,.015),vec3(.105,.075,.072),rk*rk*1.6)*(.7+.5*pt.y); rc+=vec3(.95,.20,.035)*exp(-max(e-wd,0.)*15.)*.36*pu;
        c=mix(rc,fire(.38+.72*fl*pu),lava); float fa=1.-exp(-z*.15); c=mix(c,vec3(.36,.085,.035),fa);
    }
    c+=vec3(.95,.24,.05)*exp(-abs(y)*11.)*.17;
    // braises montantes
    for(int i=0;i<5;i++){ float f=float(i), s=mix(13.,3.2,f/4.); vec2 g=(p+P*.02*f)*s; g.y-=t*mix(.75,.50,f/4.); g.x+=sin(g.y*.6+t*.35+f*2.)*.65-t*.12; vec2 id=floor(g), u=fract(g)-.5; float h=hash(id+f*17.); vec2 d=u-(vec2(h,hash(id+5.))-.5)*.6; d.y*=.72; float l=length(d), tw=.55+.45*sin(t*(2.+3.*h)+h*80.); c+=fire(.85)*step(.66,h)*(smoothstep(mix(.065,.040,f/4.),0.,l)*1.2+exp(-l*15.)*.13)*tw*smoothstep(1.1,-.5,p.y); }
    c=1.-exp(-c*1.55); c*=1.-.17*dot(p*.52,p*.52); o=vec4(c,1.);
}
