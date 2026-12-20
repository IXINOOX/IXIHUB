// titre: Lucioles
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<4;i++){ s+=a*noise(p); p=p*2.03+17.; a*=.5; } return s; }
float trunks(vec2 p,float s,float seed){
    float x=p.x*s, m=0.;
    for(int k=-1;k<=1;k++){
        float id=floor(x)+float(k), r=hash(vec2(id,seed));
        if(r<.25) continue;
        float w=(.07+.12*hash(vec2(id,seed+4.)))*(1.+.9*exp(-(p.y+.75)*5.));
        float cx=id+.5+(r-.5)*.6+(p.y*.10)*(r-.6)+.035*(noise(vec2(p.y*2.5,id))-.5);
        w*=.93+.14*noise(vec2(p.y*9.,id+seed));
        m=max(m,smoothstep(.012*s*.35,-.012*s*.35,abs(x-cx)-w));
        // branches
        for(int b=0;b<3;b++){
            float q=hash(vec2(id+float(b)*9.,seed+7.)), by=.05+q*.9, sd=fract(q*7.)>.5?1.:-1.;
            float dx=(x-cx)*sd;
            float yy=by+dx*(.30+.3*q)/s*1.3+.03*sin(dx*6.+q*9.);
            m=max(m,smoothstep(.006,-.004,abs(p.y-yy)-.016*(1.-dx/1.1))*step(0.,dx)*step(dx,1.1));
        }
    }
    return m;
}
float grass(vec2 p,float s,float seed,float t){
    float m=0.;
    for(int k=-2;k<=2;k++){
        float x=p.x*s, id=floor(x)+float(k), r=hash(vec2(id,seed));
        float H=.10+.22*r*r, y=p.y/H;
        if(y>1.) continue;
        float bend=(r-.5)*1.6+.35*sin(t*.9+id*.35+seed);
        float cx=id+.5+bend*max(y,0.)*max(y,0.);
        m=max(m,smoothstep(.08,-.04,abs(x-cx)-.30*(1.-max(y,0.))));
    }
    return m;
}
vec3 flies(vec2 p,float t,float n0,float size,float seed){
    vec3 c=vec3(0);
    for(int i=0;i<16;i++){
        float f=float(i)+seed; float a=hash(vec2(f,1.)),b=hash(vec2(f,2.)),d=hash(vec2(f,3.));
        vec2 q=vec2((a*2.-1.)*1.9,-.62+b*.95);
        q+=vec2(sin(t*(.13+.12*d)+f*3.)*.28+sin(t*.41*d+f)*.12,sin(t*(.17+.1*a)+f*5.)*.16+cos(t*.5*b+f)*.06);
        float pulse=pow(.5+.5*sin(t*(.6+.8*d)+f*7.),3.);
        float l=length(p-q);
        c+=mix(vec3(1.,.82,.25),vec3(.72,1.,.30),a)*pulse*(size*size*.5/(l*l+size*size*.10)*smoothstep(.35,0.,l)+.06*exp(-l*7.));
    }
    return c*n0;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; vec2 P=iParallax;
    vec3 c=mix(vec3(.10,.24,.22),vec3(.012,.035,.065),smoothstep(-.6,.9,p.y));
    c+=vec3(.16,.34,.30)*exp(-dot(p-vec2(.25,.15),p-vec2(.25,.15))*2.2)*.75;
    // rayons de lune
    float a=p.x*.9+p.y*.55;
    c+=vec3(.20,.36,.36)*pow(noise(vec2(a*4.,t*.04)),3.)*smoothstep(-.8,.9,p.y)*.5;
    for(int i=0;i<4;i++){
        float f=float(i)/3.; vec2 q=p+P*vec2(mix(.01,.09,f),.01*f);
        vec3 tc=mix(vec3(.060,.150,.145),vec3(.004,.011,.015),pow(f,.6));
        c=mix(c,tc,trunks(q+float(i)*3.1,mix(5.5,1.25,f),float(i)*13.));
        float mist=fbm(vec2(q.x*1.4-t*.04*(1.+f),q.y*2.6+f*7.-t*.01));
        c+=vec3(.10,.24,.22)*mist*smoothstep(.45,-.75,p.y)*.40*(1.-f*.8);
        if(i==1) c+=flies(q,t,.45,.010,100.);
        if(i==2) c+=flies(q,t,.75,.016,40.);
    }
    float canopy=fbm(vec2(p.x*2.6+P.x*.08,p.y*3.+2.)+.02*sin(t*.5));
    c*=1.-smoothstep(.28,.62,canopy*(p.y*1.1))*.94;
    for(int i=0;i<3;i++){
        float f=float(i)/2.;
        float y=p.y+mix(.74,1.02,f)-.05*sin(p.x*1.4+f*5.);
        vec3 gc=mix(vec3(.028,.080,.065),vec3(.003,.010,.012),f);
        vec2 q=vec2(p.x+P.x*mix(.05,.13,f)+f*5.,y);
        c=mix(c,gc,max(grass(q,mix(34.,15.,f),float(i)*5.,t),smoothstep(.01,-.01,y)));
        if(i==0) c+=flies(p+P*.08,t,1.,.022,7.);
    }
    c=1.-exp(-c*1.7);
    c*=1.-.17*dot(p*.52,p*.52);
    o=vec4(c,1.);
}
