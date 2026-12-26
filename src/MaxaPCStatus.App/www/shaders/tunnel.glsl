precision highp float;uniform float t,sc,MX;uniform vec4 TU,TV;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return id<0.5?uC[0]:id<1.5?uC[1]:id<2.5?uC[2]:id<3.5?uC[3]:id<4.5?uC[4]:uC[5];}
float load(float id){return id<0.5?uL[0].x:id<1.5?uL[1].x:id<2.5?uL[2].x:id<3.5?uL[3].x:id<4.5?uL[4].x:uL[5].x;}
float brk(float id){return id<0.5?uL[0].y:id<1.5?uL[1].y:id<2.5?uL[2].y:id<3.5?uL[3].y:id<4.5?uL[4].y:uL[5].y;}
float unk(float id){return id<0.5?uL[0].z:id<1.5?uL[1].z:id<2.5?uL[2].z:id<3.5?uL[3].z:id<4.5?uL[4].z:uL[5].z;}
#define PI 3.14159265
float h(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z);}
float fb(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n(p);p=p*2.03+7.1;a*=.5;}return s;}
mat2 R(float a){float c=cos(a),s=sin(a);return mat2(c,-s,s,c);}

void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5;vec2 p=(u-H)/520.;float r=length(p)*(1.+TV.w)+.0001,a=atan(p.y,p.x)+(.55+TU.w)/(r+.35)+TU.y;float z=.62/r+TU.x;
vec3 dir=vec3(cos(a),sin(a),0.);float w=fb(vec3(dir.xy*2.2,z*.8));vec2 g=vec2(a/(2.*PI)*18.,z*2.2);g.x+=mod(floor(g.y),2.)*.5;vec2 id=floor(g),q=fract(g)-.5;float e=max(abs(q.x),abs(q.y));float rn=h(vec3(mod(id.x,18.),id.y,2.));
float bev=smoothstep(.5,.36,e);vec3 hue=.5+.5*cos(vec3(0.,1.9,3.9)+z*.55+w*3.);vec3 c=vec3(.03,.025,.07)*(.4+bev)+hue*vec3(.55,.25,.9)*pow(w,2.)*.55*bev;
c+=hue*.013/(abs(e-.46)+.018)*(.2+.8*w);c+=hue*step(.8,rn)*(.5+.5*sin(t*3.+rn*60.))*smoothstep(.34,.1,e)*.9;
c+=vec3(1.,.5,.85)*.10*smoothstep(.18,.0,abs(q.y+.35))*step(.6,rn);
c*=smoothstep(.02,.30,r)*(.35+.75*smoothstep(1.9,.35,r));
for(int i=0;i<3;i++){float k=float(i);float f=fb(vec3(cos(a*1.+k*2.1)*1.6,sin(a+k*2.1)*1.6,z*.55-t*.6+k*9.))-.5;c+=mix(vec3(.3,.65,1.),vec3(1.,.2,.65),k*.5)*.0022/(abs(f)+.005)*smoothstep(1.35,.15,r);}
float st=pow(max(0.,n(vec3(dir.xy*34.,floor(z*.4)))-.70),2.)*8.;c+=vec3(.75,.88,1.)*st*smoothstep(1.3,.2,r);
float ly=dot(c,vec3(.36,.46,.3));c=mix(c,TV.rgb*ly*2.1+ly*.14,TU.z*.88);c*=.62;c+=mix(vec3(1.,.22,.42),TV.rgb,TU.z)*.011/(r*r+.012)+vec3(1.,.7,.45)*.0032/(r*r+.0016);float rp=abs(r-.23-.012*sin(a*9.+t*3.));c+=vec3(1.,.15,.42)*.006/(rp+.004);
c*=mix(1.,.42,smoothstep(250.,650.,length(u-H)));
gl_FragColor=vec4(sqrt(min(c,vec3(4.))*.25)+(h(vec3(gl_FragCoord.xy,1.))-.5)*.008,1.);}