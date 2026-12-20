// titre: Pluie sur la vitre
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
vec3 h3(float n){ return fract(sin(vec3(n,n+1.3,n+2.7))*vec3(43758.5,22578.1,19642.3)); }
// ville floue derrière la vitre
vec3 city(vec2 p,float sharp){
    float t=iTime;
    vec3 c=mix(vec3(.030,.035,.070),vec3(.008,.014,.034),smoothstep(-.7,.9,p.y));
    c+=vec3(.11,.055,.06)*exp(-abs(p.y+.45)*3.6);
    for(int i=0;i<44;i++){
        float f=float(i); vec3 h=h3(f*7.13+2.), k=h3(f*3.71+9.);
        vec2 q=vec2((h.x*2.-1.)*2.5,-.85+pow(h.y,1.5)*1.35);
        bool car=i<12;
        if(car){ q.y=-.62-.22*h.y; q.x=mod(h.x*5.+t*(k.x>.5?.13:-.11)*(.6+k.y),5.4)-2.7; }
        q+=iParallax*.03*(1.+h.z);
        float r=mix(.045,.15,h.z*h.z);
        vec3 col=k.z<.45?vec3(1.,.62,.25):k.z<.65?vec3(1.,.22,.16):k.z<.85?vec3(.35,.62,1.):vec3(.25,.95,.75);
        if(car) col=k.x>.5?vec3(1.,.16,.10):vec3(1.,.92,.75);
        float d=length(p-q), w=mix(.030,.012,sharp);
        float disc=smoothstep(r+w,r-w,d)*(.55+.45*smoothstep(r*.55,r,d));
        float bl=.72+.28*sin(t*(.3+k.y)+f*4.);
        c+=col*disc*bl*(.34+.50*k.y);
        c+=col*exp(-d*6.)*.010;
    }
    return c;
}
// xy: décalage optique, z: masque goutte, w: traînée
vec4 slide(vec2 uv,float t,float scale,float seed){
    uv*=scale; vec2 asp=vec2(5.,1.);
    float col=floor(uv.x*asp.x*.5);
    float sp=.35+.35*hash(vec2(col,seed));
    uv.y+=t*sp*.32+hash(vec2(col,seed+3.))*9.;
    vec2 g=vec2(uv.x*asp.x*.5,uv.y*.8), id=floor(g), f=fract(g)-vec2(.5,0.);
    float n=hash(id+seed);
    if(n<.35) return vec4(0);
    float tt=fract(t*.14*(.7+.6*n)+n*7.);
    float y=.9-.78*(smoothstep(0.,.85,tt)*.8+.2*tt)*1.;
    y=clamp(y,.08,.92);
    float wob=(sin(g.y*9.+n*20.)+.5*sin(g.y*21.+n*5.))*.06;
    float x=(hash(id+seed+8.)-.5)*.5+wob*(1.-abs(f.y-.5));
    vec2 d=(f-vec2(x,y))*vec2(1.,asp.x*.5/.8);
    float R=.12+.07*n;
    d.y*=d.y>0.?.72:1.;
    float m=smoothstep(R,R*.72,length(d))*smoothstep(0.,.06,tt)*smoothstep(1.,.92,tt);
    float tr=smoothstep(R*.75,R*.35,abs(f.x-x))*smoothstep(y,y+.04,f.y)*smoothstep(1.,y+.1,f.y)*smoothstep(0.,.1,tt)*smoothstep(1.,.9,tt);
    float by=fract(f.y*11.)-.5; vec2 bd=vec2(f.x-x,by*.22);
    float beads=smoothstep(.055,.03,length(bd))*tr;
    vec2 off=d/R*m+bd/.055*beads*.7;
    return vec4(off,max(m,beads),tr);
}
vec3 still(vec2 uv,float t,float scale,float seed){
    uv*=scale; vec2 id=floor(uv), f=fract(uv)-.5;
    float n=hash(id+seed);
    vec2 o=(vec2(hash(id+seed+1.),hash(id+seed+2.))-.5)*.6;
    float life=fract(t*.035+n*13.);
    float R=.10+.18*hash(id+seed+5.);
    vec2 d=f-o; float m=smoothstep(R,R*.65,length(d))*smoothstep(0.,.04,life)*smoothstep(1.,.75,life)*step(.4,n);
    return vec3(d/R*m,m);
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime;
    vec4 a=slide(p,t,1.25,1.), b=slide(p*1.+7.3,t*1.15,2.1,20.);
    vec3 s1=still(p,t,9.,3.), s2=still(p+3.1,t,17.,40.);
    vec2 off=a.xy+b.xy*.9+s1.xy*.75+s2.xy*.6;
    float m=clamp(max(max(a.z,b.z),max(s1.z,s2.z)),0.,1.);
    float clear=clamp(max(a.w,b.w),0.,1.);
    vec3 fogged=city(p,0.)*.85+vec3(.020,.026,.036);
    vec3 c=fogged;
    vec2 rp=mix(p,-p*.35+vec2(0.,-.1),m)-off*.62*m;
    if(m>.002||clear>.002){
        vec3 lens=city(rp,1.)*1.9;
        c=mix(fogged,lens,max(m,clear*.55));
    }
    float edge=dot(off,normalize(vec2(-.5,.8)));
    c+=vec3(.75,.85,1.)*smoothstep(.55,.85,edge)*m*.35;
    c*=1.-m*smoothstep(.55,1.,length(off))*.45;
    float fl=pow(max(0.,sin(t*.11)*sin(t*.37)*sin(t*2.9)),18.);
    c+=vec3(.35,.42,.60)*fl*.35*smoothstep(-.6,1.,p.y);
    c=1.-exp(-c*1.75);
    c*=1.-.20*dot(p*.52,p*.52);
    o=vec4(c,1.);
}
