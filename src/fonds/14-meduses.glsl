// titre: Méduses
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<4;i++){ s+=a*noise(p); p=p*2.03+17.; a*=.5; } return s; }
// q : repère de la méduse, cloche de rayon 1
vec3 jelly(vec2 q,float t,float id,vec3 ca,vec3 cb,float blur){
    if(abs(q.x)>2.6||q.y>2.||q.y<-6.5) return vec3(0);
    float ph=t*1.15+id*2.1, pul=sin(ph)+.28*sin(2.*ph), sq=1.-.13*pul, e=.02+blur;
    vec3 c=vec3(0);
    vec2 b=vec2(q.x/sq,q.y/(1.+.10*pul)); float r=length(b*vec2(1.,b.y>0.?1.08:1.7));
    float rim=-.16+.045*cos(b.x*15.)*smoothstep(1.,.2,abs(b.x)); float in_=smoothstep(1.+e,1.-e,r)*smoothstep(rim-e,rim+e,b.y);
    float ed=smoothstep(.50,1.,r);
    c+=mix(cb,ca,ed)*in_*(.15+.75*pow(ed,2.5));
    float an=b.x/max(sqrt(max(1.-b.y*b.y,.02)),.12); // nervures suivant la courbure
    c+=ca*in_*pow(abs(cos(an*9.)),14.)*.30*smoothstep(-.1,.7,r);
    c+=vec3(1.)*in_*exp(-dot(b-vec2(-.36,.50),b-vec2(-.36,.50))*22.)*.28;
    for(int i=0;i<4;i++){ float a=(float(i)-1.5)*.36; vec2 d=(b-vec2(a*.72,.30-.5*a*a))*vec2(1.25,1.); float l=length(d); c+=cb*smoothstep(.10+e,.0,abs(l-.15))*smoothstep(-.10,.10,d.y+.03)*in_*.42; }
    c+=ca*smoothstep(.05+e,0.,abs(b.y-rim))*step(abs(b.x),.97)*.55;
    // bras centraux
    float y=-(q.y+.1);
    if(y>0.){
        for(int i=0;i<4;i++){
            float f=float(i)-1.5, L=3.1+.5*hash(vec2(id,f)), u=y/L; if(u>1.) continue;
            float x=f*.19*sq+(.10+.30*u)*sin(y*1.9-ph*1.0+f*1.1)*u+.10*sin(y*5.-t*1.3+f*3.)*u;
            float w=.115*(1.-u)*(1.+.55*sin(y*13.+f*4.-t*2.)); c+=mix(cb,ca,u)*exp(-pow(abs(q.x-x)/(w+.03+blur*.6),2.))*(1.-u)*.50;
        }
        for(int i=0;i<11;i++){
            float f=(float(i)-5.)/5., L=4.2+1.9*hash(vec2(id+3.,f)), u=y/L; if(u>1.) continue;
            float x=f*.90*sq*(1.-.25*u)+.42*u*sin(y*1.25-ph*.95+f*2.6)+.06*sin(y*4.-t*1.1+f*9.)*u; float d=abs(q.x-x);
            c+=ca*(exp(-d/(.011+blur*.4))*.42+exp(-d*22.)*.06)*(1.-u)*smoothstep(0.,.1,y);
        }
    }
    c+=mix(ca,cb,.5)*exp(-length(q*vec2(1.,.85))*1.9)*.17; return c;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; vec2 P=iParallax;
    vec3 c=mix(vec3(.003,.010,.040),vec3(.015,.115,.215),smoothstep(-1.1,1.2,p.y+.12*p.x));
    c+=vec3(.05,.23,.30)*exp(-length((p-vec2(.2,1.25))*vec2(.65,1.))*1.7);
    vec2 q=p-vec2(.2,1.7); float a=atan(q.x,-q.y); float ray=noise(vec2(a*9.+t*.05,t*.07))*noise(vec2(a*21.-t*.04,4.+t*.05));
    c+=vec3(.10,.36,.42)*ray*smoothstep(2.9,.4,length(q))*.75;
    c*=.80+.45*fbm(p*1.3+vec2(t*.02,-t*.03));
    for(int i=0;i<10;i++){
        float f=float(i), z=f/9., h=hash(vec2(f,4.)); float s=mix(.055,.27,z*z), sp=mix(.010,.022,z);
        float per=2.6+7.*s, y=mod(f*.382*per+.9+t*sp*(1.+h)+.025*sin(t*1.15+f*2.1),per)-per*.5+s*1.4; float x=(fract(f*.618+.12)*2.-1.)*1.45+.10*sin(t*.09+f*2.);
        vec2 j=p-vec2(x,y)+P*mix(.01,.09,z); float ro=.28*sin(t*.11+f*1.7); j=mat2(cos(ro),-sin(ro),sin(ro),cos(ro))*j/s;
        vec3 ca=h<.35?vec3(.25,.75,1.):h<.7?vec3(1.,.38,.72):vec3(.62,.45,1.), cb=h<.35?vec3(.55,.35,1.):h<.7?vec3(1.,.66,.38):vec3(.25,.95,.95);
        c+=jelly(j,t,f,ca,cb,f>8.5?.03:(1.-z)*.05)*mix(.30,1.,z);
    }
    for(int i=0;i<4;i++){
        float f=float(i), s=mix(15.,4.,f/3.); vec2 g=(p+P*.03*(f+1.))*s; g+=vec2(sin(t*.13+f+g.y*.3)*.6,-t*.10*(1.+f*.2)); vec2 id=floor(g), u=fract(g)-.5; float h=hash(id+f*23.);
        float l=length(u-(vec2(h,hash(id+8.))-.5)*.7); c+=vec3(.40,.85,.95)*step(.62,h)*smoothstep(mix(.07,.085,f/3.),0.,l)*mix(.35,.15,f/3.)*(.6+.4*sin(t*.8+h*60.));
    }
    c=1.-exp(-c*1.6); c*=1.-.18*dot(p*.52,p*.52); o=vec4(c,1.);
}
