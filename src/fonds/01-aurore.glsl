// titre: Aurore boréale
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<5;i++){ s+=a*noise(p); p=p*2.03+17.; a*=.5; } return s; }

float curtain(vec2 p,float t){
    float a=noise(p*.8+t*.06); p+=.9*vec2(a,1.-a)+.12*sin(p.yx*2.3+t*.1);
    float r=1.-abs(2.*noise(p*vec2(1.,.55)+t*.035)-1.);
    float rays=.55+.45*noise(p*vec2(8.,3.)+vec2(t*.25,0.));
    return pow(r,10.)*rays*smoothstep(.2,.65,noise(p*.35-t*.03+4.));
}
vec3 aurora(vec3 rd,float t,float dither){
    vec3 c=vec3(0);
    for(int i=0;i<24;i++){
        float f=(float(i)+dither)/24.;
        vec2 q=rd.xz/(rd.y+.16)*(1.+f*.75);
        float d=curtain(q*.75+vec2(0.,t*.02),t);
        vec3 col=mix(vec3(.10,1.,.50),vec3(.08,.65,.85),smoothstep(0.,.35,f));
        col=mix(col,vec3(.62,.16,.85),smoothstep(.3,.9,f));
        c+=d*col*exp(-f*2.4)*smoothstep(0.,.06,f);
    }
    return c*.40*smoothstep(0.,.2,rd.y);
}
vec3 stars(vec3 rd,float t){
    vec3 c=vec3(0);
    vec2 uv=rd.xy/rd.z;
    for(int k=0;k<2;k++){
        vec2 g=uv*(55.+45.*float(k)), id=floor(g), f=fract(g)-.5;
        float h=hash(id+float(k)*31.);
        if(h>.86){
            vec2 o=(vec2(hash(id+3.),hash(id+7.))-.5)*.6;
            float tw=.65+.35*sin(t*(1.+2.*hash(id+1.))+h*90.);
            c+=mix(vec3(.75,.85,1.),vec3(1.,.9,.8),hash(id+5.))*smoothstep(.11,0.,length(f-o))*tw*(h-.86)*6.;
        }
    }
    return c;
}
vec3 sky(vec3 rd,float t,float d){
    vec3 c=mix(vec3(.018,.05,.085),vec3(.006,.012,.035),smoothstep(0.,.6,rd.y));
    c+=stars(rd,t);
    return c+aurora(rd,t,d);
}
float ridge(float x,float s,float h){ return h*(fbm(vec2(x*s,s*7.))*1.25-.12); }
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y;
    float t=iTime, hor=-.42;
    p+=iParallax*vec2(.03,.015);
    float y=p.y-hor; bool water=y<0.;
    vec2 q=vec2(p.x,abs(y));
    if(water){
        float depth=1./(q.y+.04);
        q.x+=(noise(vec2(p.x*3.,depth*2.5+t*.6))-.5)*.05;
        q.y+=(noise(vec2(p.x*5.+3.,depth*5.-t*.8))-.5)*.10*smoothstep(0.,.25,q.y);
        q.y=abs(q.y);
    }
    vec3 rd=normalize(vec3(q.x,q.y+.02,1.5));
    vec3 c=sky(rd,t,hash(fc+fract(t)));
    float m1=ridge(q.x+3.+iParallax.x*.02,1.1,.42), m2=ridge(q.x+9.+iParallax.x*.05,1.9,.24);
    vec3 haze=vec3(.02,.075,.085);
    float snow=smoothstep(.45,.75,fbm(vec2(q.x*9.,q.y*14.)+3.));
    vec3 mc=mix(vec3(.012,.026,.04),vec3(.06,.13,.15),snow*smoothstep(.06,.3,q.y));
    c=mix(c,mix(haze,mc,smoothstep(0.,.25,q.y)),smoothstep(.003,-.003,q.y-m1));
    c=mix(c,mix(haze*.5,vec3(.004,.010,.016),smoothstep(0.,.12,q.y)),smoothstep(.003,-.003,q.y-m2));
    if(water){ c*=vec3(.50,.62,.70)*mix(1.,.55,smoothstep(0.,.6,-y)); c+=vec3(.0,.012,.016); }
    c+=vec3(.02,.09,.08)*exp(-abs(y)*26.);
    c=1.-exp(-c*1.5);
    o=vec4(pow(c,vec3(.85)),1.);
}
