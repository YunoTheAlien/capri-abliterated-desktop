#version 330 compatibility
uniform mat4 vp;
out vec3 pos,nrm;
out vec4 surface;
void main(){
    gl_Position=vp*gl_Vertex;
    pos=gl_Vertex.xyz;
    surface=gl_Color;
    nrm=gl_Normal;
}
