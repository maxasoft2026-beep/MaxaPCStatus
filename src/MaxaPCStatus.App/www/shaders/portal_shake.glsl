// Портал: готовата картина, в която всеки уред трепери на мястото си. Така трепери плавно и когато самият кадър се рисува бавно.
precision highp float;uniform float sc;uniform vec2 VS;uniform sampler2D B;uniform vec2 Z,uQ[6],uW[6];
vec3 T(float x,float y){return texture2D(B,vec2(x,y)/Z).rgb;}
void main(){vec2 g=gl_FragCoord.xy/sc,v=g-VS*.5;for(int i=0;i<6;i++){vec2 q=v-uQ[i];float d=length(q);if(d<190.)g-=uW[i]*smoothstep(188.,132.,d);}
vec2 p=g/VS*Z,c=floor(p-.5)+.5,f=p-c,a=f*(-.5+f*(1.-.5*f)),b=1.+f*f*(-2.5+1.5*f),d=f*(.5+f*(2.-1.5*f)),e=f*f*(-.5+.5*f),m=b+d,l=c-1.,r=c+2.,o=c+d/m;
vec3 s=T(o.x,l.y)*m.x*a.y+T(l.x,o.y)*a.x*m.y+T(o.x,o.y)*m.x*m.y+T(r.x,o.y)*e.x*m.y+T(o.x,r.y)*m.x*e.y;float w=m.x*a.y+a.x*m.y+m.x*m.y+e.x*m.y+m.x*e.y;gl_FragColor=vec4(max(s/w,0.),1.);}
