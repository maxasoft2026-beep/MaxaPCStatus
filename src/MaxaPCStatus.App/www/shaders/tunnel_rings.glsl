precision highp float;uniform float t,sc,MX;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return id<0.5?uC[0]:id<1.5?uC[1]:id<2.5?uC[2]:id<3.5?uC[3]:id<4.5?uC[4]:uC[5];}
float load(float id){return id<0.5?uL[0].x:id<1.5?uL[1].x:id<2.5?uL[2].x:id<3.5?uL[3].x:id<4.5?uL[4].x:uL[5].x;}
float brk(float id){return id<0.5?uL[0].y:id<1.5?uL[1].y:id<2.5?uL[2].y:id<3.5?uL[3].y:id<4.5?uL[4].y:uL[5].y;}
float unk(float id){return id<0.5?uL[0].z:id<1.5?uL[1].z:id<2.5?uL[2].z:id<3.5?uL[3].z:id<4.5?uL[4].z:uL[5].z;}uniform sampler2D B;
#define PI 3.14159265
float h(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z);}
float fb(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n(p);p=p*2.03+7.1;a*=.5;}return s;}
void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5;vec3 c=texture2D(B,gl_FragCoord.xy/(VS*sc)).rgb;c=c*c*4.;
float zs=VS.x>VS.y*1.12?1.613:1.;for(int i=0;i<6;i++){vec2 v=(u-uQ[i])*zs;float d=length(v);if(d<150.){vec3 C=uC[i];float L=clamp(uL[i].x,0.,1.),bk=uL[i].y,uk=uL[i].z;
c*=1.-.6*smoothstep(136.,112.,d-dot(v,vec2(.05,-.08)));
// Скалата започва долу вляво и свършва долу вдясно, 270 градуса.
float an=atan(v.x,v.y)/(2.*PI),sw=(an+.375)/.75;float li=dot(v/max(d,1.),vec2(-.45,.89));
vec3 bz=vec3(.17,.195,.25)*(.55+.55*li*(d>110.?1.:-1.)+.12*n(vec3(v*.5,1.)));float ba=mod(an+.0625,.125)-.0625;bz+=vec3(.16,.19,.24)*smoothstep(3.6,2.6,length(vec2(ba*2.*PI*d,d-111.)))-.05*smoothstep(1.2,.2,abs(d-110.));
float rim=smoothstep(119.,117.5,d);c=mix(c,bz,rim);
vec3 f=mix(vec3(.010,.015,.030),vec3(.030,.004,.010),bk)+C*.030*(1.-uk)*smoothstep(20.,104.,d);float in_=smoothstep(104.5,103.,d);
if(sw>-.02&&sw<1.02){float N=40.,g=sw*N,q=floor(g+.5),big=step(mod(q,5.),.5),x=abs(g-q)/N*.75*2.*PI*d,lit=step(q/N,L+.001)*(1.-uk);
float tk=smoothstep(1.7+big*.9,.8+big*.9,x)*smoothstep(82.-big*6.,84.-big*6.,d)*smoothstep(98.,96.5,d);vec3 on=mix(C*1.5+vec3(.10),vec3(1.9,.10,.22)*(.6+.4*sin(t*9.)),bk);f=mix(f,mix(vec3(.055,.065,.095),on,lit),tk);
f+=C*lit*.10*exp(-abs(d-90.)/9.)*(1.-bk);}
// Стрелката: при повреда трепери.
float na=((L+bk*.012*sin(t*31.)+bk*.02*sin(t*17.)-bk*.05)*.75-.375)*2.*PI;vec2 dr=vec2(sin(na),cos(na));float al=dot(v,dr),ac=abs(dot(v,vec2(dr.y,-dr.x)));float nw=mix(4.2,.9,smoothstep(68.,101.,al)),nd=smoothstep(nw+1.,nw-.2,ac)*smoothstep(66.,68.,al)*smoothstep(102.,100.,al)*(1.-uk);
f*=1.-.5*smoothstep(nw+6.,nw,ac)*step(66.,al)*(1.-uk);f=mix(f,mix(vec3(2.2,2.3,2.5),vec3(2.4,.35,.4),bk),nd);
f+=vec3(.55,.68,.9)*.035*smoothstep(-10.,70.,v.y-v.x*.35)*smoothstep(103.,60.,length(v-vec2(-10.,-26.))*.86);f*=1.-.5*smoothstep(96.,104.,d);
c=mix(c,f,in_);}}
c=c*(2.51*c+.03)/(c*(2.43*c+.59)+.14);c=pow(clamp(c,0.,1.),vec3(.92));gl_FragColor=vec4(c+(h(vec3(gl_FragCoord.xy,1.))-.5)*.012,1.);}