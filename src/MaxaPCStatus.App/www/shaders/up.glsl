precision highp float;uniform float sc;uniform vec2 VS;uniform sampler2D B;uniform vec2 Z;
vec3 T(float x,float y){return texture2D(B,vec2(x,y)/Z).rgb;}
void main(){vec2 p=gl_FragCoord.xy/(VS*sc)*Z,c=floor(p-.5)+.5,f=p-c,a=f*(-.5+f*(1.-.5*f)),b=1.+f*f*(-2.5+1.5*f),d=f*(.5+f*(2.-1.5*f)),e=f*f*(-.5+.5*f),m=b+d,l=c-1.,r=c+2.,o=c+d/m;
vec3 s=T(o.x,l.y)*m.x*a.y+T(l.x,o.y)*a.x*m.y+T(o.x,o.y)*m.x*m.y+T(r.x,o.y)*e.x*m.y+T(o.x,r.y)*m.x*e.y;float w=m.x*a.y+a.x*m.y+m.x*m.y+e.x*m.y+m.x*e.y;gl_FragColor=vec4(max(s/w,0.),1.);}
