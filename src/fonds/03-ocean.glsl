// titre: Océan au crépuscule
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<5;i++){ s+=a*noise(p); p=mat2(1.6,1.2,-1.2,1.6)*p+5.; a*=.5; } return s; }
const vec3 SUN=normalize(vec3(.0,.055,1.));
vec3 sky(vec3 rd,float t,bool clouds){
    float y=max(rd.y,0.);
    vec3 c=mix(vec3(1.,.50,.22),vec3(.72,.26,.36),smoothstep(0.,.14,y));
    c=mix(c,vec3(.20,.16,.38),smoothstep(.08,.36,y));
    c=mix(c,vec3(.035,.06,.17),smoothstep(.28,.8,y));
    float s=max(dot(rd,SUN),0.);
    c+=vec3(1.,.50,.18)*pow(s,24.)*.40+vec3(1.,.72,.4)*pow(s,260.)*.7;
    c=mix(c,vec3(1.5,1.2,.8),smoothstep(.99885,.99900,s));
    if(clouds){
        vec2 q=rd.xz/(rd.y+.10);
        float d=fbm(q*vec2(.55,1.5)+vec2(t*.018,t*.01));
        d=smoothstep(.46,.80,d)*smoothstep(.01,.12,rd.y);
        vec3 cc=mix(vec3(.24,.13,.28),vec3(1.,.50,.34),pow(s,6.)*.9+.12);
        c=mix(c,cc,d*.75);
        vec2 g=rd.xy/rd.z*60.; float h=hash(floor(g));
        if(h>.95) c+=smoothstep(.14,0.,length(fract(g)-.5))*smoothstep(.3,.6,rd.y)*(1.-d)*(.5+.5*sin(t+h*500.));
    }
    return c;
}
float waves(vec2 p,float t){
    float h=0.,a=.5; mat2 m=mat2(.8,.6,-.6,.8);
    vec2 d=vec2(.2,1.);
    for(int i=0;i<6;i++){
        float w=1.-abs(sin(dot(p,d)+t+1.8*noise(p*.6+float(i)*7.+t*.15)));
        h+=a*w*w; p=m*p*1.75; t*=1.22; a*=.44;
    }
    return h;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y;
    float t=iTime;
    float bob=sin(t*.35)*.012;
    vec3 rd=normalize(vec3(p.x+iParallax.x*.04,p.y+.12+bob+iParallax.y*.02,1.7));
    vec3 c;
    if(rd.y>0.) c=sky(rd,t,true);
    else{
        float dist=1.6/(-rd.y+.0015);
        vec2 q=rd.xz*dist*1.7; q.y+=t*.35;
        float e=.02+dist*.007;
        float h=waves(q,t*.9), hx=waves(q+vec2(e,0),t*.9), hz=waves(q+vec2(0,e),t*.9);
        float att=1./(1.+dist*.045);
        vec3 n=normalize(vec3((h-hx)/e*.30*att,1.,(h-hz)/e*.30*att));
        vec3 r=reflect(rd,n); r.y=abs(r.y);
        float fr=.03+.97*pow(1.-max(dot(n,-rd),0.),5.);
        vec3 deep=mix(vec3(.010,.035,.075),vec3(.03,.13,.17),h*.8);
        c=mix(deep,sky(r,t,false)*.82,clamp(fr,0.,1.));
        float sp=max(dot(r,SUN),0.);
        c+=vec3(1.,.62,.30)*(pow(sp,380.)*1.6+pow(sp,50.)*.16);
        c+=vec3(.9,.55,.45)*smoothstep(.78,1.05,h)*.16*att;
        c=mix(c,sky(normalize(vec3(rd.x,.002,rd.z)),t,false),1.-exp(-dist*.0035));
    }
    c=c/(1.+c*.28)*1.15;
    c*=1.-.14*dot(p*.5,p*.5);
    o=vec4(c,1.);
}
