#version 330 compatibility
uniform sampler2D paint,depth;
uniform float units,night,range;
uniform vec2 pixel;
in vec2 uv;
out vec4 result;
float z(vec2 p){return texture(depth,p).x*range;}
vec3 sky(vec2 p){
    vec3 bg=mix(vec3(.74,.805,.793),vec3(.91,.922,.865),p.y);
    return mix(bg,vec3(.1,.135,.205)+.075*p.y,night);
}
vec3 color(vec2 p){vec4 c=texture(paint,p);return mix(sky(p),c.rgb,c.a);}
void main(){
    float d=z(uv);
    vec3 col=color(uv);
    if(d>range-.01){result=vec4(col,1.);return;}
    float occ=0.,edge=0.;
    vec2 dir=vec2(.866,.5);
    float rad=clamp(.24/units,5.,34.);
    for(int j=0;j<12;j++){
        float r=2.+rad*float(j)/12.;
        vec2 q=dir*r*pixel;
        float a=d-z(uv+q),b=d-z(uv-q);
        float weight=r*units;
        float f=a+b;
        float ao=smoothstep(.07,.9,f/(weight+.004));
        occ+=ao*(1.-smoothstep(.085,.65,max(abs(a),abs(b))));
        dir=mat2(-.737,.676,-.676,-.737)*dir;
    }
    vec2 dx=vec2(pixel.x,0.),dy=vec2(0.,pixel.y);
    float x=d-z(uv+dx),y=d-z(uv+dy),u=d-z(uv-dx),v=d-z(uv-dy);
    edge=smoothstep(units*2.5,units*11.,max(abs(x+u),abs(y+v)));
    col=mix(col,(color(uv+dx)+color(uv+dy)+color(uv-dx)+color(uv-dy))*.25,edge*.22);
    col*=1.-edge*.115-occ*.035;
    result=vec4(col,1.);
}
