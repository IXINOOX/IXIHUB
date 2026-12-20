// titre: Hyperespace
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float pn(vec2 p,float per){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f); float a=mod(i.x,per), b=mod(i.x+1.,per);
    return mix(mix(hash(vec2(a,i.y)),hash(vec2(b,i.y)),f.x),mix(hash(vec2(a,i.y+1.)),hash(vec2(b,i.y+1.)),f.x),f.y);
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; p-=vec2(.10*sin(t*.11),.06*sin(t*.16))+iParallax*.09;
    float r=length(p), a=atan(p.y,p.x)/6.28318+.5, z=1./(r+.015); vec3 c=vec3(.004,.006,.022);
    // parois lumineuses : bruit périodique étiré le long du tunnel
    float tw=a+.018*z+t*.006; float n=pn(vec2(tw*10.,z*.55+t*.9),10.)*.55+pn(vec2(tw*24.,z*1.1+t*1.5),24.)*.30+pn(vec2(tw*64.,z*1.8+t*2.4),64.)*.20;
    float hu=pn(vec2(tw*5.,z*.18+t*.22),5.);
    vec3 col=mix(vec3(.05,.22,.95),vec3(.12,.75,1.),smoothstep(.3,.7,hu)); col=mix(col,vec3(.72,.18,.95),smoothstep(.58,.88,pn(vec2(tw*4.,z*.22+t*.15+8.),4.)));
    c+=col*pow(n,2.6)*1.9*smoothstep(0.,.55,r)*(.45+.55*exp(-r*.5));
    // traits d'étoiles
    for(int k=0;k<5;k++){
        float f=float(k), N=70.+46.*f, x=a*N+f*.37, id=floor(x), u=(fract(x)-.5)/N*6.28318*r;
        float h=hash(vec2(mod(id,N),f+1.)), h2=hash(vec2(mod(id,N),f+9.)); if(h<.42) continue;
        float sp=.35+.55*h2, ph=fract(h*7.+t*sp), rr=.05*exp(ph*4.1), ln=rr*(.22+.38*h2); // position radiale et longueur
        float d=r-rr, s=smoothstep(-ln,0.,d)*smoothstep(.012*rr+.002,0.,d), w=.0009+.0024*rr*(.4+h2);
        vec3 sc=mix(vec3(.55,.78,1.),vec3(1.,.96,1.),h2); sc=mix(sc,vec3(1.,.55,.95),step(.90,h));
        c+=sc*s*(smoothstep(w+.0012,0.,abs(u))*1.25+exp(-abs(u)/(w*5.))*.14)*smoothstep(0.,.18,ph);
    }
    // anneaux d'onde
    for(int k=0;k<2;k++){ float ph=fract(t*.13+.5*float(k)), rr=.04*exp(ph*4.2); c+=vec3(.30,.60,1.)*exp(-abs(r-rr)/(.018*rr+.002))*.28*sin(ph*3.14159); }
    float pu=.9+.1*sin(t*1.7)+.06*sin(t*4.3);
    c+=vec3(.62,.82,1.)*exp(-r*17.)*1.9*pu+vec3(.22,.45,1.)*exp(-r*4.6)*.75*pu+vec3(.45,.65,1.)*exp(-abs(p.y)*46.)*exp(-abs(p.x)*2.6)*.32;
    c=1.-exp(-c*1.45); c*=1.-.12*dot(p*.5,p*.5); o=vec4(c,1.);
}
