// titre: Pulsation (réagit à la musique)
// iSpectrum[0..63] : du grave à l'aigu, 0..1   iAudio : volume global
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float spec(float x){
    x=clamp(x,0.,1.)*62.; int i=int(x);
    float idle=.07+.05*sin(x*.45+iTime*1.1)+.03*sin(x*1.3-iTime*.7);
    return max(mix(iSpectrum[i],iSpectrum[i+1],fract(x)),idle);
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y+iParallax*.03; float t=iTime;
    float bass=max((iSpectrum[2]+iSpectrum[4]+iSpectrum[6]+iSpectrum[8])*.25,.10+.04*sin(t*1.2));
    float px=2./iResolution.y;
    vec3 c=mix(vec3(.055,.030,.130),vec3(.008,.010,.030),smoothstep(0.,1.9,length(p)));
    // poussière emportée vers l'extérieur
    for(int k=0;k<4;k++){
        float z=fract(float(k)*.25+t*.025); vec2 q=p*mix(9.,1.2,z)+float(k)*13.;
        vec2 id=floor(q), f=fract(q)-.5; float h=hash(id);
        if(h>.55){
            float l=length(f-(vec2(hash(id+2.),hash(id+5.))-.5)*.7);
            c+=mix(vec3(.45,.55,1.),vec3(1.,.45,.75),hash(id+8.))*smoothstep(.045,0.,l)*sin(z*3.14159)*(.45+bass*1.2);
        }
    }
    float r=length(p), a=atan(p.x,p.y), R=.40+bass*.10;
    float s=abs(a)/3.14159, N=72.;
    float seg=(floor(s*N)+.5)/N, v=spec(pow(seg,1.15));
    vec3 col=mix(vec3(1.,.28,.50),vec3(.55,.35,1.),smoothstep(0.,.55,s));
    col=mix(col,vec3(.20,.78,1.),smoothstep(.45,1.,s));
    float len=.015+v*.42;
    // barres
    float bx=abs(fract(s*N)-.5)/N*3.14159*r, hw=.0115*(R+.2);
    float bar=smoothstep(px,-px,bx-hw*.62)*smoothstep(-px,px,r-R-.018)*smoothstep(px,-px,r-R-.018-len);
    c+=col*bar*(.75+.6*(r-R)/max(len,.02));
    float inr=R-.02, il=v*.10;
    c+=col*smoothstep(px,-px,bx-hw*.5)*smoothstep(px,-px,r-inr)*smoothstep(-px,px,r-inr+il)*.35;
    // halo
    c+=col*exp(-max(r-R-len*.6,0.)*6.)*step(R,r)*(.10+.45*v);
    c+=col*exp(-abs(r-R)*95.)*.9;
    // coeur
    if(r<R){
        vec2 q=p/R; float n=0.;
        for(int i=1;i<5;i++){ float f=float(i); q+=vec2(sin(q.y*2.1*f+t*.5+f),cos(q.x*1.9*f-t*.4))*.30/f; }
        n=.5+.5*sin(q.x*3.+q.y*2.+t*.3);
        c=mix(c,mix(vec3(.10,.05,.26),mix(vec3(.80,.20,.55),vec3(.22,.45,1.),q.y*.5+.5),n*n),smoothstep(R*.98,R*.2,r)*(.35+bass*.9));
    }
    // onde sur le sol
    float w=spec(abs(p.x)/2.);
    float y=p.y+.93-w*.16;
    c+=mix(vec3(.55,.35,1.),vec3(.2,.78,1.),abs(p.x)*.5)*(exp(-abs(y)*150.)*.55+smoothstep(0.,-.16,y)*.05+exp(-max(y,0.)*9.)*.06);
    o=vec4(1.-exp(-c*1.35),1.);
}
