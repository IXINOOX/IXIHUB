// titre: Pluie numérique
float hash(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
// glyphe inventé : traits sur une grille 3x4
float glyph(vec2 f,float id){
    f=(f-vec2(.16,.10))/vec2(.68,.80);
    if(f.x<0.||f.x>1.||f.y<0.||f.y>1.) return 0.;
    vec2 g=f*vec2(2.,3.); float d=9.;
    for(int i=0;i<7;i++){
        float k=float(i);
        vec2 a=floor(vec2(hash(vec2(id,k))*3.,hash(vec2(id,k+9.))*4.));
        a=min(a,vec2(2.,3.));
        float dir=hash(vec2(id,k+20.));
        vec2 b=a+(dir<.42?vec2(1,0):dir<.84?vec2(0,1):vec2(1,-1));
        b=clamp(b,vec2(0),vec2(2.,3.));
        vec2 pa=g-a, ba=b-a; float l=dot(ba,ba);
        float h=l>0.?clamp(dot(pa,ba)/l,0.,1.):0.;
        if(l>0.) d=min(d,length((pa-ba*h)*vec2(1.,.9)));
    }
    return smoothstep(.27,.13,d);
}
vec3 layer(vec2 p,float s,float seed,float t){
    vec2 g=vec2(p.x*s*1.35,p.y*s); float col=floor(g.x);
    vec3 c=vec3(0);
    float r=hash(vec2(col,seed));
    float row=floor(g.y);
    vec2 f=fract(g);
    float chg=floor(t*(1.+3.*hash(vec2(col,row+seed)))*.6+hash(vec2(row,col))*10.);
    float gl=glyph(f,hash(vec2(col*1.7+chg*.13,row+seed))*97.);
    for(int k=0;k<2;k++){
        float sp=(4.+8.*hash(vec2(col,seed+float(k)*5.)));
        float len=10.+24.*hash(vec2(col,seed+2.+float(k)));
        float span=s*2.+len+14.;
        float head=s+2.-mod(t*sp+r*span*(1.+float(k)*1.7),span);
        float d=row-floor(head);
        if(d>=0.&&d<len){
            float a=pow(1.-d/len,1.5);
            vec3 q=mix(vec3(.03,.50,.24),vec3(.15,1.,.48),a)*a;
            if(d<.5) q=vec3(.80,1.,.90)*1.5;
            c+=q*(gl+.10*exp(-dot(f-.5,f-.5)*7.));
        }
    }
    return c;
}
void mainImage(out vec4 o,in vec2 fc){
    vec2 p=(2.*fc-iResolution.xy)/iResolution.y; float t=iTime;
    vec3 c=mix(vec3(.004,.022,.016),vec3(.002,.007,.010),length(p)*.5);
    c+=layer(p+iParallax*.01,34.,3.,t*.6)*.22;
    c+=layer(p+iParallax*.03+.37,22.,11.,t*.8)*.48;
    c+=layer(p+iParallax*.06+.71,13.,27.,t)*.95*smoothstep(.15,.65,hash(vec2(floor((p.x+iParallax.x*.06+.71)*17.55),5.)));
    c*=1.-.22*dot(p*.52,p*.52);
    o=vec4(1.-exp(-c*1.5),1.);
}
