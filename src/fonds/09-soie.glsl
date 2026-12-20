// titre: Soie
float field(vec2 p,float t,out vec2 w){
    for(int i=0;i<5;i++){
        float f=float(i);
        p+=vec2(.62*sin(p.y*1.35+t*.31+f*1.7),.55*cos(p.x*1.15-t*.27+f*2.3))/(1.+f*.32);
        p*=mat2(.96,.28,-.28,.96);
    }
    w=p;
    return sin(p.x*1.6+p.y*.7)*.5+.25*sin(p.y*3.1-p.x*1.2+t*.2);
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y*1.2+iParallax*.05;
    float t=iTime*.55, e=.004; vec2 w,d;
    float h=field(p,t,w), hx=field(p+vec2(e,0),t,d), hy=field(p+vec2(0,e),t,d);
    vec3 n=normalize(vec3(-(hx-h)/e*.42,-(hy-h)/e*.42,1.));
    vec3 c=mix(vec3(.05,.05,.22),vec3(.36,.09,.46),smoothstep(-.7,.2,h));
    c=mix(c,vec3(.93,.30,.36),smoothstep(-.05,.60,h+.18*sin(w.x*.7)));
    c=mix(c,vec3(1.,.68,.40),smoothstep(.42,.85,h+.12*sin(w.y)));
    c=mix(c,vec3(.06,.38,.62),smoothstep(.2,1.2,sin(w.y*.55+1.5-t*.1))*.75);
    vec3 l=normalize(vec3(-.45,.65,.75));
    float df=max(dot(n,l),0.), sp=pow(max(dot(reflect(-l,n),vec3(0,0,1)),0.),26.);
    c*=.30+.95*df;
    c+=vec3(1.,.88,.82)*sp*.24;
    c+=vec3(.45,.32,.75)*pow(1.-n.z,2.5)*.30;
    o=vec4(pow(clamp(c,0.,1.),vec3(.93)),1.);
}
