// titre: Trou noir
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float noise(vec2 p){
    vec2 i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
// bruit périodique en angle (a dans [0,1], per entier)
float pnoise(float r,float a,float per){
    vec2 p=vec2(r,a*per), i=floor(p), f=fract(p); f=f*f*(3.-2.*f);
    float y0=mod(i.y,per), y1=mod(i.y+1.,per);
    return mix(mix(hash(vec2(i.x,y0)),hash(vec2(i.x+1.,y0)),f.x),mix(hash(vec2(i.x,y1)),hash(vec2(i.x+1.,y1)),f.x),f.y);
}
vec3 stars(vec3 d){
    vec3 c=vec3(0); vec2 uv=vec2(atan(d.z,d.x)/6.28318,asin(clamp(d.y,-1.,1.))/3.14159);
    for(int k=0;k<3;k++){
        float s=90.+70.*float(k);
        vec2 g=uv*vec2(2.*s,s), id=floor(g), f=fract(g)-.5; float h=hash(id+float(k)*17.);
        if(h>.92) c+=mix(vec3(.7,.82,1.),vec3(1.,.82,.65),hash(id+4.))*smoothstep(.16,0.,length(f-(vec2(hash(id+1.),hash(id+2.))-.5)*.5))*(h-.92)*10.;
    }
    float n=noise(uv*vec2(14.,9.))*noise(uv*vec2(30.,22.)+5.);
    return c+vec3(.05,.035,.09)*n*n*1.8+vec3(.02,.03,.06)*n;
}
vec4 disk(vec3 p,vec3 rd,float t){
    float r=length(p.xz);
    if(r<2.7||r>11.) return vec4(0);
    float a=atan(p.z,p.x)/6.28318;
    float w=.9/pow(r,1.5), d=0., T=t*.55;
    // deux phases fondues : la rotation différentielle ne s'enroule jamais à l'infini
    for(int k=0;k<2;k++){
        float ph=fract(T/24.+.5*float(k)), tt=(ph-.5)*24.;
        float ang=fract(a+w*tt+float(k)*.37+1000.);
        float n=pnoise(r*3.2,ang,18.)*.55+pnoise(r*8.,ang,40.)*.30+pnoise(r*19.,ang,64.)*.15;
        d+=n*(1.-abs(2.*ph-1.));
    }
    d=pow(smoothstep(.18,.88,d),1.5);
    float prof=smoothstep(2.7,3.4,r)*smoothstep(11.,5.2,r);
    vec3 v=normalize(vec3(-p.z,0.,p.x));
    float dop=pow(1.+.50*dot(v,-rd),3.);
    float temp=clamp(1.5*pow(3./r,1.15),0.,1.5);
    vec3 col=mix(vec3(.85,.16,.03),vec3(1.,.55,.18),smoothstep(.1,.7,temp));
    col=mix(col,vec3(1.,.90,.75),smoothstep(.7,1.4,temp));
    return vec4(col*(d*2.3+.12)*temp*dop,clamp(d*1.4+.12,0.,1.))*prof;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime;
    float yaw=t*.015+iParallax.x*.10, pit=.13+.03*sin(t*.06)+iParallax.y*.05;
    vec3 ro=vec3(sin(yaw)*cos(pit),sin(pit),-cos(yaw)*cos(pit))*17.;
    vec3 f=normalize(-ro), r0=normalize(cross(vec3(.22,1.,0.),f)), u=cross(f,r0);
    vec3 rd=normalize((p.x+.12)*r0+(p.y)*u+2.*f), pos=ro, v=rd;
    vec3 hv=cross(pos,v); float h2=dot(hv,hv);
    vec3 c=vec3(0); float T=1., glow=0.; bool dead=false;
    for(int i=0;i<170;i++){
        float r=length(pos);
        if(r<1.){ dead=true; break; }
        if(r>22.&&dot(pos,v)>0.) break;
        float st=clamp(r*.085,.03,1.2);
        if(abs(pos.y)<st*1.5&&r<12.) st=max(st*.6,.03);
        v+=-1.5*h2*pos/pow(r,5.)*st;
        vec3 np=pos+v*st;
        if(np.y*pos.y<0.){
            vec3 q=mix(pos,np,pos.y/(pos.y-np.y));
            vec4 d=disk(q,normalize(v),t);
            c+=T*d.rgb; T*=1.-d.a*.80;
        }
        glow+=st*exp(-abs(pos.y)*2.2)*smoothstep(11.,3.,r)*smoothstep(1.4,3.,r);
        pos=np;
        if(T<.02) break;
    }
    if(!dead) c+=T*stars(normalize(v));
    c+=vec3(1.,.42,.14)*glow*.018;
    c=1.-exp(-c*1.25);
    o=vec4(pow(c,vec3(.92)),1.);
}
