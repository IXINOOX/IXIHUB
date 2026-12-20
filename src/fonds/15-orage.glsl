// titre: Orage sur la plaine
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<6;i++){ s+=a*noise(p); p=mat2(1.6,1.2,-1.2,1.6)*p+5.; a*=.5; } return s; }
float jag(float y,float s){ return (noise(vec2(y*3.,s))-.5)*.34+(noise(vec2(y*9.,s+3.))-.5)*.13+(noise(vec2(y*27.,s+7.))-.5)*.05+(noise(vec2(y*70.,s+9.))-.5)*.018; }
// x: position, y: intensité, z: graine, pour un générateur d'éclairs
vec3 strike(float t,float k){ t+=3.567;
    float per=5.5+3.*k, c=floor(t/per+k*.37), u=fract(t/per+k*.37)*per; float h=hash(vec2(c,k+2.)); if(h<.25) return vec3(0);
    u-=h*1.5; float i=u<0.?0.:exp(-u*9.)+.75*exp(-(u-.16)*(u-.16)*484.)+.5*exp(-max(u-.30,0.)*7.)*step(.30,u);
    return vec3((hash(vec2(c,k+5.))*2.-1.)*1.35,i,c*3.7+k*11.);
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; vec2 P=iParallax; p+=P*vec2(.02,.01); float hor=-.52;
    vec3 s0=strike(t,0.), s1=strike(t,1.); float fl=s0.y+s1.y;
    vec3 c;
    // nuages en plafond
    float h=max(p.y-hor,.0); vec2 cp=vec2(p.x,1.)/(h+.16); vec2 w=vec2(fbm(cp*.55+t*.018),fbm(cp*.55+9.-t*.014));
    float d=fbm(cp*vec2(.75,.9)+w*1.7+vec2(t*.035,0.)), d2=fbm(cp*vec2(.75,.9)+w*1.7+vec2(t*.035+.10,.16));
    float sh=clamp((d-d2)*3.2+.5,0.,1.);
    c=mix(vec3(.045,.058,.095),vec3(.33,.36,.46),sh*smoothstep(.2,.75,d));
    c=mix(c,vec3(.075,.085,.135),smoothstep(.5,1.5,p.y-hor)*.45);
    float gap=exp(-h*5.5); c=mix(c,vec3(.98,.58,.36),gap*.62*(.6+.7*fbm(vec2(p.x*1.5+t*.01,h*9.))));
    for(int k=0;k<2;k++){
        vec3 s=k==0?s0:s1; if(s.y<.004) continue; float top=.62;
        float dx=p.x-s.x, li=exp(-dot(vec2(dx,p.y-top)*vec2(.9,1.1),vec2(dx,p.y-top)*vec2(.9,1.1))*1.1);
        c+=vec3(.50,.56,.95)*li*s.y*(.18+1.0*pow(d,1.5)+.5*sh);
        float x=s.x+jag(p.y,s.z)*smoothstep(top+.1,top-.5,p.y), l=abs(p.x-x), v=step(hor,p.y)*smoothstep(top+.18,top-.05,p.y);
        c+=(vec3(.85,.88,1.)*smoothstep(.0055,.0008,l)*3.+vec3(.48,.50,1.)*(.0065/(l+.008))*.55*exp(-l*5.))*v*s.y;
        for(int b=0;b<5;b++){
            float f=float(b), y0=top-.10-.16*f-.1*hash(vec2(s.z,f)), dir=hash(vec2(s.z,f+9.))>.5?1.:-1., len=.18+.28*hash(vec2(s.z,f+4.)); float u=(y0-p.y)/len; if(u<0.||u>1.) continue;
            float bx=s.x+jag(y0,s.z)*smoothstep(top+.1,top-.5,y0)+dir*(y0-p.y)*(.55+.5*hash(vec2(f,s.z)))+(jag(p.y*1.7+f,s.z+f)-jag(y0*1.7+f,s.z+f))*.75;
            float bl=abs(p.x-bx); c+=(vec3(.75,.80,1.)*smoothstep(.0035,.0005,bl)*1.5+vec3(.45,.48,1.)*(.0022/(bl+.006))*.5*exp(-bl*9.))*(1.-u)*s.y;
        }
    }
    // rideaux de pluie lointains
    float curt=fbm(vec2(p.x*1.6+p.y*.35+t*.02,3.)); c=mix(c,vec3(.15,.17,.23)+vec3(.30,.33,.55)*fl*.35,smoothstep(.45,.75,curt)*smoothstep(.55,0.,h)*.6*(.75+.25*noise(vec2((p.x+p.y*.3)*60.,p.y*2.+t*3.))));
    // collines et champ
    float m=hor+.10*fbm(vec2(p.x*1.4+7.+P.x*.01,1.)); c=mix(c,vec3(.050,.058,.085)+vec3(.12,.14,.24)*fl*.3,smoothstep(.003,-.003,p.y-m));
    float gd=hor+.015+.025*noise(vec2(p.x*1.1,4.));
    if(p.y<gd){
        float y=gd-p.y, z=.30/(y+.035); vec2 q=vec2(p.x*z*2.+P.x*.05*z,z*3.);
        float wind=fbm(q*vec2(.8,.6)+vec2(-t*.55,t*.12)), gr=noise(vec2(p.x*(130.-70.*y)+sin(p.y*30.+t*1.5)*.6*wind,p.y*16.));
        vec3 g=mix(vec3(.030,.036,.034),vec3(.34,.28,.16),wind*(.45+.7*gr)); g*=mix(1.15,.35,smoothstep(0.,.5,y)); g+=vec3(.22,.26,.42)*fl*(.25+.75*wind*gr)*.55*exp(-y*1.2); c=mix(c,g,smoothstep(0.,.006,y));
    }
    // arbre isolé
    vec2 a=(p-vec2(.88+P.x*.03,gd-.01))/.36; float sw=.02*sin(t*1.1)*a.y+.012*sin(t*2.7)*a.y; a.x+=sw;
    float tr=smoothstep(.006,-.006,abs(a.x+.03*sin(a.y*7.))-.030*(1.5-a.y)-.05*exp(-a.y*16.))*step(0.,a.y)*step(a.y,.62);
    float cr=9.; for(int i=0;i<7;i++){ float f=float(i); vec2 o2=vec2((hash(vec2(f,61.))-.5)*.78,.56+.34*hash(vec2(f,62.))); o2.y-=abs(o2.x)*.22; cr=min(cr,length((a-o2)*vec2(1.,1.35))-.19); }
    cr+=(fbm(a*8.+vec2(t*.25,0.))-.5)*.26+(noise(a*42.+t*.6)-.5)*.07; tr=max(tr,smoothstep(.012,-.012,cr)); c=mix(c,vec3(.012,.014,.020)+vec3(.10,.11,.20)*fl*.12,tr);
    // pluie proche
    for(int i=0;i<3;i++){ float f=float(i), s=mix(60.,20.,f/2.); vec2 q=p; q.x+=q.y*.16; q*=vec2(s,s*.07); q.y+=t*(3.2+f*.5)+hash(vec2(floor(q.x),f))*9.; float h2=hash(floor(q)+f*9.); vec2 u=fract(q); c+=(vec3(.45,.50,.62)+fl*.6)*step(.62,h2)*smoothstep(.10,0.,abs(u.x-.5))*smoothstep(0.,.5,u.y)*smoothstep(.75,.5,u.y)*(.055+.025*f); }
    c=1.-exp(-c*1.65); c*=1.-.15*dot(p*.52,p*.52); o=vec4(c,1.);
}
