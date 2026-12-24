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
for(int i=0;i<6;i++){float k=float(i);vec2 v=u-uQ[i];float d=length(v);if(d<175.){vec3 C=uC[i];float bk=uL[i].y;bool bad=bk>.02;float R=112.+(bad?0.:1.6*sin(atan(v.y,v.x)*3.+t*1.3+k));float ins=smoothstep(R+1.,R-1.,d);float rr=d/R;
c=mix(c,c*.22+vec3(.004,.012,.035),ins);c+=ins*C*(.05+.32*pow(rr,7.));c+=C*.10*exp(-abs(d-R)/16.);
if(!bad){c+=mix(C,vec3(1.),.35)*.9*smoothstep(2.2,.3,abs(d-R));vec2 hl=(v-vec2(-46.,74.))*mat2(.85,.53,-.53,.85);c+=ins*vec3(.8,.95,1.)*.45*smoothstep(1.,.2,length(hl/vec2(33.,9.)));}
float an=atan(v.x,v.y)/(2.*PI);an=an<0.?an+1.:an;float N=36.,id=floor(an*N),L=uL[i].x;float ba=(id+.5)/N*2.*PI,br=94.;if(bad)br+=(h(vec3(id,2.,7.))-.25)*58.*bk;vec2 b=vec2(sin(ba),cos(ba))*br;float e=length(v-b),on=(id+.5)/N<L?1.:0.;if(bad)on=.45+.55*step(.35,h(vec3(id,floor(t*3.),1.)));
float sz=bad?3.+3.*h(vec3(id,5.,5.)):5.6;c+=smoothstep(sz+1.,sz-1.,e)*mix(vec3(.05,.08,.14),C*1.5+.35,on);c+=on*C*(26./(e*e+34.))*smoothstep(26.,8.,e);
if(bad){float cr=abs(d-R-6.*(fb(vec3(v*.06,1.))-.5)*4.);c+=C*.8*smoothstep(2.5,.4,cr)*step(.52,n(vec3(an*17.,1.,3.)));}}}
c=c*(2.51*c+.03)/(c*(2.43*c+.59)+.14);c=pow(clamp(c,0.,1.),vec3(.88));gl_FragColor=vec4(c+(h(vec3(gl_FragCoord.xy,1.))-.5)*.012,1.);}