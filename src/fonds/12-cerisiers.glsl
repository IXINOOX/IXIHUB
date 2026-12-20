// titre: Cerisiers en fleurs
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<5;i++){ s+=a*noise(p); p=p*2.03+17.; a*=.5; } return s; }
float seg(vec2 p,vec2 a,vec2 b,float w0,float w1){ vec2 pa=p-a,ba=b-a; float h=clamp(dot(pa,ba)/dot(ba,ba),0.,1.); return length(pa-ba*h)-mix(w0,w1,h); }
float fuji(float x){ float a=abs(x); return .44*exp(-a*1.55)+.02-.035*smoothstep(.075,.0,a); }
vec3 far(vec2 p,float t,bool refl){
    vec2 P=iParallax;
    vec3 c=mix(vec3(1.,.74,.62),vec3(.93,.56,.66),smoothstep(0.,.35,p.y));
    c=mix(c,vec3(.42,.42,.70),smoothstep(.2,1.25,p.y));
    float sd=length(p-vec2(-.62,.40)); c+=vec3(1.,.72,.45)*exp(-sd*2.6)*.35; c=mix(c,vec3(1.,.95,.86),smoothstep(.102,.098,sd));
    float cl=fbm(vec2(p.x*1.1+t*.012,p.y*4.5)); c=mix(c,vec3(1.,.87,.85),smoothstep(.48,.78,cl)*smoothstep(.05,.35,p.y)*.65);
    float x=p.x-.28+P.x*.008, h=fuji(x), n=fbm(vec2(x*11.,p.y*7.));
    if(p.y<h){
        float sl=p.y+.10*(n-.5)+.05*noise(vec2(x*34.,1.));
        vec3 m=mix(vec3(.42,.40,.60),vec3(.30,.31,.52),smoothstep(-.1,.1,x+.08*(n-.5)));
        m=mix(m,mix(vec3(1.,.95,.95),vec3(.78,.76,.90),smoothstep(-.04,.06,x+.1*(n-.5))),smoothstep(.235,.27,sl));
        c=mix(c,mix(vec3(.93,.66,.68),m,smoothstep(-.05,.24,p.y)),smoothstep(0.,.004,h-p.y));
    }
    float h2=.02+.095*fbm(vec2(p.x*2.2+P.x*.02+3.,2.)); c=mix(c,mix(vec3(.66,.50,.63),vec3(.36,.32,.50),smoothstep(0.,.09,p.y)),smoothstep(.003,-.003,p.y-h2));
    float h3=.004+.05*fbm(vec2(p.x*6.+P.x*.06+9.,5.)); c=mix(c,vec3(.25,.23,.38),smoothstep(.003,-.003,p.y-h3));
    return c;
}
// masse de fleurs : x couverture, y lumière
vec2 bloom(vec2 p,float s,float seed,float t,float mask){
    vec2 r=vec2(0.); p+=vec2(sin(t*.7+p.y*3.+seed),cos(t*.6+p.x*3.))*.0035;
    for(int k=0;k<6;k++){ float an=float(k)*1.13+seed;
        vec2 q=mat2(cos(an),-sin(an),sin(an),cos(an))*p*s*(1.+.09*float(k))+float(k)*7.3+seed, id=floor(q), f=fract(q)-.5;
        float h=hash(id+seed); vec2 d=f-(vec2(h,hash(id+3.))-.5)*.5;
        float a=atan(d.y,d.x)+h*6.28, l=length(d), pet=.30+.10*abs(cos(a*2.5));
        float m=smoothstep(pet,pet-.07,l);
        float li=.55+.45*h+.25*smoothstep(.1,.35,l)-.35*smoothstep(.09,.04,l);
        m*=smoothstep(.0,.12,mask-.08-.80*hash(id+seed+11.)); r.y=mix(r.y,li,m); r.x=max(r.x,m);
    }
    return r;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime; vec2 P=iParallax; float hor=-.30; vec3 c;
    if(p.y>hor) c=far(vec2(p.x,p.y-hor),t,false);
    else{
        float d=hor-p.y, z=1./(d+.05);
        float r1=noise(vec2(p.x*z*1.6,z*5.+t*.5)), r2=noise(vec2(p.x*z*4.,z*11.-t*.7));
        vec2 q=vec2(p.x+(r1-.5)*.03,d*1.05+((r1-.5)*.07+(r2-.5)*.035)*smoothstep(0.,.2,d));
        c=far(vec2(q.x,max(q.y,.001)),t,true)*vec3(.80,.80,.90);
        c=mix(c,vec3(.33,.34,.56),smoothstep(0.,.9,d)*.55);
        c+=vec3(1.,.80,.70)*smoothstep(.74,.95,r2)*.16*smoothstep(.02,.2,d);
    }
    c+=vec3(1.,.80,.78)*exp(-abs(p.y-hor)*22.)*.14;
    // branches au premier plan
    vec2 b=p+P*vec2(.055,.03)+vec2(0.,.006*sin(t*.5+p.x*2.)); float A=iResolution.x/iResolution.y;
    vec2 e=vec2(b.x+A,b.y); e+=(vec2(noise(b*5.),noise(b*5.+9.))-.5)*.045;
    float br=seg(e,vec2(-.1,.46),vec2(.52,.66),.046,.026);
    br=min(br,seg(e,vec2(.50,.65),vec2(1.05,.57),.026,.013)); br=min(br,seg(e,vec2(1.03,.575),vec2(1.55,.70),.013,.004));
    br=min(br,seg(e,vec2(.42,.63),vec2(.86,.93),.022,.008)); br=min(br,seg(e,vec2(.75,.62),vec2(1.12,.36),.013,.004));
    br=min(br,seg(e,vec2(.15,.54),vec2(.48,.28),.016,.004)); br=min(br,seg(e,vec2(.84,.91),vec2(1.35,.95),.010,.004));
    float dens=exp(-max(br-.02,0.)*9.5), cl=fbm(e*3.4+2.);
    float mask=smoothstep(.30,.62,cl*.75+dens*.55-.20+.22*smoothstep(.85,0.,length(e-vec2(.35,.85))))*smoothstep(.04,.16,dens);
    c=mix(c,mix(vec3(.16,.09,.12),vec3(.34,.20,.22),noise(e*vec2(20.,60.))*smoothstep(-.02,.01,br)),smoothstep(.003,-.003,br));
    for(int i=0;i<2;i++){
        float f=float(i); vec2 bl=bloom(b,mix(17.,12.,f),f*31.+2.,t,mask*(1.-.35*f));
        float keep=step(.5-.20*f,hash(floor(b*mix(17.,12.,f)*.5)+f))*.0+1.;
        vec3 pc=mix(vec3(.80,.40,.56),vec3(1.,.84,.89),clamp(bl.y+.12*(cl-.5)*4.*(b.y),0.,1.)); pc=mix(pc*.80,pc,f);
        c=mix(c,pc,bl.x*keep);
    }
    // pétales au vent
    for(int i=0;i<34;i++){
        float f=float(i), h=hash(vec2(f,1.)), h2=hash(vec2(f,2.)), h3=hash(vec2(f,3.)); float sp=.045+.05*h2, sz=mix(.007,.021,h3*h3);
        vec2 q=vec2(fract(h+t*sp*.75)*2.*(A+.2)-(A+.2),1.15-fract(h2+t*sp)*2.3);
        q+=vec2(sin(t*(.6+h)+f)*.09,sin(t*(.9+h2)+f*2.)*.03)+P*.05*(.5+h3);
        float a=t*(.5+h3)*1.6+f; vec2 d=p-q; d=mat2(cos(a),-sin(a),sin(a),cos(a))*d; d.y/=.30+.55*abs(sin(t*(1.+h)+f*3.));
        float l=length(d*vec2(1.,1.5))+d.x*.22, bl=mix(.0016,.006,step(.8,h3));
        c=mix(c,mix(vec3(1.,.72,.80),vec3(1.,.91,.93),h),smoothstep(sz+bl,sz-bl,l)*.92);
    }
    c*=1.-.09*dot(p*.5,p*.5);
    o=vec4(c,1.);
}
