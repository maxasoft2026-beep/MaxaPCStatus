precision highp float;uniform float t,sc,MX;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return id<0.5?uC[0]:id<1.5?uC[1]:id<2.5?uC[2]:id<3.5?uC[3]:id<4.5?uC[4]:uC[5];}
float load(float id){return id<0.5?uL[0].x:id<1.5?uL[1].x:id<2.5?uL[2].x:id<3.5?uL[3].x:id<4.5?uL[4].x:uL[5].x;}
float brk(float id){return id<0.5?uL[0].y:id<1.5?uL[1].y:id<2.5?uL[2].y:id<3.5?uL[3].y:id<4.5?uL[4].y:uL[5].y;}
float unk(float id){return id<0.5?uL[0].z:id<1.5?uL[1].z:id<2.5?uL[2].z:id<3.5?uL[3].z:id<4.5?uL[4].z:uL[5].z;}
#define PI 3.14159265
float h(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z);}
float fb(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n(p);p=p*2.03+7.1;a*=.5;}return s;}
mat2 R(float a){float c=cos(a),s=sin(a);return mat2(c,-s,s,c);}

float seg(vec2 p,float w){return w/(abs(p.x)+w*.6);}
vec3 jelly(vec2 q,float S,float ph,vec3 A,vec3 B){q/=S;float pl=.5+.5*sin(t*1.6+ph);q.x/=1.-.07*pl;q.y/=1.+.06*pl;vec3 c=vec3(0);float r=length(q*vec2(1.,1.12)),an=atan(q.x,q.y+.25);
float edge=-.18-.05*cos(q.x*26.);float dome=smoothstep(1.,.985,r)*smoothstep(edge-.02,edge+.02,q.y);float rim=pow(clamp(r,0.,1.),7.);
c+=dome*(mix(A,B,.5+.5*q.y)*(.13+.95*rim)+A*.9*pow(.5+.5*cos(an*17.),14.)*(.12+.5*r)+B*.45*fb(vec3(q*4.,t*.25+ph)));c+=dome*vec3(1.,.85,.9)*.05/(dot(q-vec2(0.,.18),q-vec2(0.,.18))+.035);
c+=dome*B*.06/(abs(length((q-vec2(0.,.2))*vec2(1.,1.4))-.42-.03*cos(an*8.+t))+.03);
c+=A*.035/(abs(q.y-edge)+.022)*smoothstep(1.,.9,abs(q.x));
float y=edge-q.y;if(y>0.){for(int k=0;k<9;k++){float f=float(k)-4.;float x=f*.205+.10*sin(y*2.6-t*1.5+f*1.3+ph)*min(y,1.6)+f*.03*y;float ln=3.7-.28*abs(f);c+=mix(A,B,fract(f*.37+.5))*.0085/(abs(q.x-x)+.007)*smoothstep(ln,0.,y)*(.65+.5*sin(y*22.-t*5.+f));}
for(int k=0;k<3;k++){float f=float(k)-1.;float x=f*.2+.08*sin(y*3.6-t*1.2+f*2.);float w=.085*(1.+.6*sin(y*17.+f*2.-t*2.));c+=B*.33*smoothstep(w,w*.3,abs(q.x-x))*smoothstep(2.,0.,y);}}
c+=A*.10*exp(-max(r-1.,0.)*3.2);return c;}
void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5;float Y=u.y/VS.y+.5;vec3 c=mix(vec3(.002,.008,.03),vec3(.005,.10,.20),pow(Y,1.7));
float ra=u.x/(1500.-u.y);float sh=fb(vec3(ra*13.,t*.12,1.));c+=vec3(.05,.42,.5)*pow(sh,3.)*pow(Y,2.2)*1.5;c+=vec3(.02,.10,.22)*pow(fb(vec3(u*.004,t*.08)),2.)*.8;
for(int k=0;k<3;k++){float z=k==0?85.:k==1?52.:30.;vec2 g=(u+vec2(sin(t*.2+float(k))*14.,-t*(9.-float(k)*2.)))/z,d=floor(g),q=fract(g)-.5;float a=h(vec3(d,4.+float(k)));vec2 o=vec2(h(vec3(d,1.)),h(vec3(d,2.)))*.6-.3;if(a>.72)c+=mix(vec3(.15,.85,1.),vec3(.7,.35,1.),step(.93,a))*(.5+.5*sin(t*2.+a*70.))*.0035/(dot(q-o,q-o)+.0035)*smoothstep(.5,.2,length(q));}
c+=jelly(u-J1,52.,1.,vec3(.1,.7,.9),vec3(.25,.25,.95))*.55;c+=jelly(u-J2,38.,3.,vec3(.1,.9,.7),vec3(.1,.35,.9))*.45;
c+=jelly(u-H,152.,0.,vec3(1.,.16,.42),vec3(.62,.16,1.))*(u.y<H.y-325.?mix(.38,1.,smoothstep(H.y-515.,H.y-325.,u.y)):1.);
gl_FragColor=vec4(sqrt(min(c,vec3(4.))*.25)+(h(vec3(gl_FragCoord.xy,1.))-.5)*.008,1.);}