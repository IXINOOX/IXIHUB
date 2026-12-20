// titre: Ville néon
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
vec3 neon(float h){ return h<.3?vec3(1.,.16,.55):h<.55?vec3(.10,.80,1.):h<.75?vec3(.60,.25,1.):h<.9?vec3(1.,.55,.15):vec3(.15,1.,.65); }
// une rangée d'immeubles : couleur + masque
vec4 row(vec2 p,float s,float seed,float hmin,float hmax,float f,float t){
    float x=p.x*s, id=floor(x), u=fract(x); float r=hash(vec2(id,seed)), r2=hash(vec2(id,seed+3.));
    float H=mix(hmin,hmax,r*r2+.3*r), px=s*2./iResolution.y;
    // sommet en gradins
    float step1=step(abs(u-.5),.5-.16*step(.5,r2)), top=H-(1.-step1)*.07;
    float m=smoothstep(.002,-.002,p.y-top);
    float ant=smoothstep(px,-px,abs(u-.5)-.012)*step(p.y,H+.10*r2)*step(.6,r);
    vec3 haze=mix(vec3(.30,.09,.36),vec3(.06,.05,.14),f);
    vec3 c=mix(haze*.55,vec3(.008,.010,.026),f);
    // fenêtres
    vec2 g=vec2(u*(6.+floor(r2*5.)),p.y*s*(6.5+2.*r)), gi=floor(g), gf=fract(g);
    float wh=hash(gi+vec2(id*7.,seed)), on=step(.66,wh);
    on*=step(.04,fract(wh*37.+floor(t*.25+wh*40.)*.137));
    float w=smoothstep(.18,.24,gf.x)*smoothstep(.82,.76,gf.x)*smoothstep(.25,.33,gf.y)*smoothstep(.80,.72,gf.y);
    vec3 wc=mix(vec3(1.,.70,.36),vec3(.45,.75,1.),step(.6,fract(wh*91.)));
    c+=wc*w*on*(.25+.75*fract(wh*57.))*mix(.35,.85,f);
    // arête lumineuse
    if(r2>.62) c+=neon(fract(r*9.))*(smoothstep(px*2.,0.,abs(u-.06))+smoothstep(px*2.,0.,abs(u-.94)))*.8*smoothstep(H-.5,H,p.y);
    // enseigne verticale
    if(r>.48&&r2<.62){
        vec2 q=vec2((u-.5)/.15,(p.y-(H-.24))/.15); vec3 nc=neon(fract(r*13.+seed));
        float fl=.82+.18*step(.08,noise(vec2(t*9.,id)));
        float bx=max(abs(q.x),abs(q.y));
        c+=nc*smoothstep(.12,.0,abs(bx-.9))*fl;
        vec2 cg=vec2(q.x*2.,q.y*4.); float gl=step(.42,hash(floor(cg*vec2(2.,2.))+id));
        c+=nc*gl*step(bx,.72)*.75*fl;
        c+=nc*exp(-max(bx-.9,0.)*2.2)*.16*fl;
    }
    c=mix(c,haze,smoothstep(.15,-.45,p.y)*(1.-f)*.6);
    m=max(m,ant);
    if(ant>0.&&p.y>H+.10*r2-.012) c+=vec3(1.,.1,.1)*(.5+.5*sin(t*2.5+id));
    return vec4(c,m);
}
vec3 scene(vec2 p,float t){
    vec2 P=iParallax;
    vec3 c=mix(vec3(.46,.13,.42),vec3(.025,.022,.085),smoothstep(-.45,.75,p.y));
    c+=vec3(.55,.14,.30)*exp(-length(p-vec2(.35,-.2))*1.9)*.55;
    c+=vec3(.12,.05,.20)*noise(p*vec2(1.6,4.)+vec2(t*.03,0.))*smoothstep(0.,.6,p.y);
    // faisceaux
    for(int i=0;i<2;i++){ float f=float(i); vec2 q=p-vec2(-.9+1.7*f,-.4); float a=atan(q.x,q.y)-.45*sin(t*.16+f*2.4); c+=vec3(.35,.45,.9)*exp(-abs(a)*42.)*smoothstep(1.9,.1,length(q))*.17; }
    vec4 l;
    l=row(p+vec2(P.x*.012,0.),6.5,1.,-.25,.42,.0,t); c=mix(c,l.rgb,l.a);
    l=row(p+vec2(P.x*.028+.3,0.),4.4,11.,-.30,.62,.35,t); c=mix(c,l.rgb,l.a);
    // voitures volantes
    for(int i=0;i<10;i++){
        float f=float(i), h=hash(vec2(f,8.)), d=h>.5?1.:-1.; float y=-.16+.40*floor(h*4.)/4.+.02*f*.3;
        float x=(fract(f*.37+t*(.018+.022*h)*d)*2.-1.)*2.1; vec2 q=p-vec2(x,y+.006*sin(t+f));
        vec3 cc=d>0.?vec3(1.,.25,.18):vec3(.85,.93,1.);
        c+=cc*(.000045/(dot(q,q)+.000022)*.45+exp(-abs(q.y)*300.)*smoothstep(.12,0.,q.x*-d)*step(0.,-q.x*d)*.22);
    }
    l=row(p+vec2(P.x*.055+.7,0.),2.7,23.,-.35,.80,.72,t); c=mix(c,l.rgb,l.a);
    l=row(p+vec2(P.x*.09+.1,0.),1.55,37.,-.55,.40,1.,t); c=mix(c,l.rgb,l.a);
    return c;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime, g=-.62; vec3 c;
    if(p.y>g) c=scene(p,t);
    else{
        // chaussée mouillée
        float d=g-p.y, z=.5/(d+.03);
        float rip=noise(vec2(p.x*z*5.,z*13.-t*.5)), pud=smoothstep(.36,.68,noise(vec2(p.x*z*1.3+4.,z*2.6)));
        vec2 q=vec2(p.x+(rip-.5)*.07*(1.2-pud),g+d*1.35+(rip-.5)*.12*(1.1-pud));
        c=(scene(q,t)*.55+scene(q+vec2(.012,.07),t)*.30)*mix(.45,.95,pud);
        c+=vec3(.02,.015,.04);
    }
    c+=vec3(.75,.18,.50)*exp(-abs(p.y-g)*14.)*.16;
    // pluie
    for(int i=0;i<3;i++){
        float f=float(i), s=mix(46.,17.,f/2.); vec2 q=p; q.x+=q.y*.07; q*=vec2(s,s*.085); q.y+=t*(2.5+f*.4)+hash(vec2(floor(q.x),f))*9.;
        float h=hash(floor(q)+f*9.); vec2 u=fract(q);
        c+=vec3(.55,.60,.85)*step(.72,h)*smoothstep(.10,0.,abs(u.x-.5))*smoothstep(0.,.5,u.y)*smoothstep(.72,.5,u.y)*(.07+.035*f);
    }
    c=1.-exp(-c*1.55);
    c*=1.-.16*dot(p*.52,p*.52);
    o=vec4(c,1.);
}
