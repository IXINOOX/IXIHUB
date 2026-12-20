// titre: Synthwave
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n1(float x){ float i=floor(x),f=fract(x); return mix(hash(vec2(i,3.)),hash(vec2(i+1.,3.)),f); }
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y;
    p+=iParallax*vec2(.03,.015);
    float t=iTime, hor=-.18, px=2./iResolution.y;
    vec3 c;
    if(p.y>hor){
        float y=p.y-hor;
        c=mix(vec3(.95,.22,.50),vec3(.22,.05,.36),smoothstep(0.,.45,y));
        c=mix(c,vec3(.025,.012,.085),smoothstep(.3,1.1,y));
        vec2 g=p*42., id=floor(g);
        float h=hash(id);
        if(h>.93) c+=smoothstep(.16,0.,length(fract(g)-.5))*smoothstep(.25,.8,y)*(.5+.5*sin(t*1.5+h*700.))*vec3(.9,.85,1.);
        // soleil
        vec2 sc=vec2(p.x,p.y-.27); float r=length(sc);
        float sun=smoothstep(.46+px,.46-px,r);
        float k=(sc.y+.46)/.92;
        float bands=fract((sc.y*11.)-t*.18);
        float cut=mix(.62,-.1,clamp(k*1.45,0.,1.));
        float w=px*11.;
        float vis=1.-smoothstep(cut+w,cut-w,bands)*step(k,.72);
        c+=vec3(1.,.25,.45)*exp(-max(r-.46,0.)*4.2)*.55;
        c=mix(c,mix(vec3(1.,.16,.52),vec3(1.,.86,.32),smoothstep(.1,.95,k)),sun*vis);
        // montagnes filaires
        float x=p.x*3.2+20.;
        float m=(n1(x)*.75+n1(x*2.)*.25)*.42*smoothstep(.25,1.5,abs(p.x));
        float d=y-m;
        vec3 mc=mix(vec3(.10,.02,.20),vec3(.03,.01,.10),smoothstep(0.,.3,y));
        float lx=abs(fract(x)-.5), ly=abs(fract(x+y*9.)-.5), lz=abs(fract(x-y*9.)-.5);
        float wire=max(max(smoothstep(.47,.5,lx),smoothstep(.46,.5,ly)),smoothstep(.46,.5,lz));
        mc+=wire*vec3(.15,.45,.75)*.45;
        c=mix(c,mc,smoothstep(px,-px,d));
        c+=vec3(.35,.85,1.)*exp(-abs(d)*170.)*step(.01,m)*.9;
    }else{
        float y=hor-p.y, z=.32/(y+.004);
        vec2 g=vec2(p.x*z*2.1,z*2.1+t*.9);
        vec2 fw=vec2(2.1*z*px, 2.1*z/(y+.004)*px)*1.1+.012;
        vec2 a=abs(fract(g-.5)-.5);
        vec2 l=smoothstep(fw*1.6,fw*.3,a);
        vec2 gl=exp(-a*9.);
        float fade=exp(-z*.10);
        c=mix(vec3(.03,.008,.085),vec3(.30,.04,.30),exp(-y*7.));
        c+=vec3(.95,.18,.78)*max(l.x,l.y)*fade*1.15;
        c+=vec3(.55,.06,.60)*(gl.x+gl.y)*fade*.28;
        c+=vec3(1.,.40,.35)*exp(-p.x*p.x*9.)*exp(-y*2.2)*.38*(.8+.2*sin(y*90.-t*3.));
    }
    c+=vec3(1.,.35,.65)*exp(-abs(p.y-hor)*38.)*.6;
    c*=1.-.18*dot(p*.55,p*.55);
    o=vec4(c,1.);
}
