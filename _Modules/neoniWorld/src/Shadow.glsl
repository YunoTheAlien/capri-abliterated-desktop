#version 330 compatibility
in vec4 surface;
void main(){
    if(surface.w>=4.5 && surface.w<7.5)discard;
}
