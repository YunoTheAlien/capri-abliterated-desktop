#version 330 compatibility
uniform mat4 sun;
uniform sampler2D map;
uniform float night,grid,town;
uniform vec3 eye;
uniform float plotTint;
uniform vec2 plotMin,plotMax,accessTile;
uniform vec3 lamps[8];
in vec3 pos,nrm;
in vec4 surface;
out vec4 result;
float hash(vec2 p){
    vec3 n=fract(vec3(p.xyx)*vec3(.1031,.11369,.13787));
    n+=dot(n,n.yzx+19.19);
    return fract((n.x+n.y)*n.z);
}
float noise(vec2 p){
    vec2 a=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    return mix(mix(hash(a),hash(a+vec2(1,0)),f.x),mix(hash(a+vec2(0,1)),hash(a+1.),f.x),f.y);
}
float shadow(vec3 p){
    float s=0.;
    vec3 uv=(sun*vec4(p,1.)).xyz*.5+.5;
    for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++)
        s+=step(uv.z-mix(.00029,.00007,town),texture(map,uv.xy+vec2(x,y)/1730.).r);
    return s*.04;
}
void main(){
    vec3 n=normalize(nrm);
    int m=int(surface.w+.5);
    vec3 c=surface.rgb;
    vec2 uv=abs(n.y)>.58?pos.xz:(abs(n.x)>.58?pos.zy:pos.xy);
    if(m==11){
        c*=.98+.09*noise(pos.xz*vec2(.55,9.))+.09*noise(uv*.38);
    }else if(m==12){
        c*=.85+.22*noise(uv*.45)+.1*noise(uv*16.);
    }else if(m==13){
        c*=.93+.09*noise(uv*4.)+.06*noise(uv*14.);
    }else if(m==1){
        float bend=noise(uv*vec2(.73,2.4));
        float a=noise(uv*vec2(2.,86.)+bend*4.);
        c*=.93+.09*a+.08*noise(uv*vec2(.4,12.)+bend*3.);
    }else if(m==2){
        float a=noise(uv*2.7+noise(uv*3.2));
        c*=.955+.06*noise(uv*130.)+.035*a-.07*(1.-smoothstep(0.,.03,abs(a-.5)));
    }else if(m==3||m==8){
        c*=.97+.052*noise(uv*180.);
    }
    vec3 l=normalize(vec3(-10.,16.,-7.));
    float diff=max(dot(n,l),0.);
    float vis=diff>.0?shadow(pos+n*.012):0.;
    vec3 hemi=mix(vec3(.67,.58,.55),vec3(.95,.97,1.),n.y*.5+.5);
    float window=exp(-.095*pos.x*pos.x)+exp(-.24*pow(abs(pos.x-2.5),2.)-.08*pos.z*pos.z);
    vec3 day=hemi*.88+vec3(1.,.90,.72)*(.32*diff*vis+.065*window)+.07*max(n.z,0.);
    float glow=0.;
    for(int i=0;i<8 && night>.0;i++){
        vec3 delta=lamps[i]-pos;
        glow+=max(.25,dot(n,normalize(delta)))/(1.+dot(delta,delta)*.36);
    }
    vec3 light=mix(day,vec3(.31,.36,.52)+vec3(1.,.68,.37)*glow*.98,night);
    if(town>.5)light=mix(day,vec3(.48,.49,.68)+vec3(.26,.12,.02)*max(.0,n.z),night);
    c*=light;
    float spec=pow(max(0.,dot(n,normalize(eye+l))),28.);
    c+=(m==4?.36:m==2?.09:.022)*spec*vis;
    if(m==4)c+=.075*(1.-abs(dot(n,eye)));
    if(m==5)c=surface.rgb*(1.15+.09*night);
    if(m==6)c=surface.rgb;
    if(m==14)c=mix(c,surface.rgb*vec3(1.15,.84,.55),night);
    if(m==15)c=surface.rgb*mix(vec3(.86,.82,.83)+.29*max(dot(n,normalize(vec3(.1,1.,.51))),0.),light,.36);
    if(m==7)c=mix(surface.rgb*(1.+.05*pos.y),vec3(.13,.21,.34),night);
    if(m==9 && grid>.5){
        if(grid>1.){
            vec2 b=abs(fract(pos.xz*grid-.5)-.5)/max(fwidth(pos.xz*grid),vec2(.0001));
            c=mix(c,vec3(.32,.23,.17),.37*(1.-smoothstep(.15,.85,min(b.x,b.y))));
        }
        vec2 a=abs(fract(pos.xz-.5)-.5)/max(fwidth(pos.xz),vec2(.0001));
        c=mix(c,vec3(1.,.97,.78),.8*(1.-smoothstep(.2,1.3,min(a.x,a.y))));
    }
    if(m==9||m==10){
        c*=.94+.08*noise(pos.xz*vec2(.8,100.)+noise(pos.xz)*3.)+.04*noise(pos.xz*vec2(.75,8.));
    }
    if(abs(plotTint)>.5 && pos.y<3.65){
        vec2 edge=min(pos.xz-plotMin,plotMax-pos.xz);
        float d=min(edge.x,edge.y);
        vec2 bay=abs(pos.xz-accessTile);
        if(d>0.)c=mix(c,plotTint>0.?vec3(.11,.87,.61):vec3(1.,.24,.15),d<.055?.96:.44);
        else if(max(bay.x,bay.y)<.48)c=mix(c,vec3(.13,.74,1.),.66);
    }
    result=vec4(c,1.);
}
