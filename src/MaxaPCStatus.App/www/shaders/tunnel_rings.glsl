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
for(int i=0;i<6;i++){float k=float(i);vec2 v=u-uQ[i];float d=length(v);if(d<190.){vec3 C=uC[i];float bk=uL[i].y;float an=atan(v.x,v.y)/(2.*PI);an=an<0.?an+1.:an;float L=uL[i].x,R0=98.;bool bad=bk>.02;float gap=1.;
if(bad){float sg=floor(an*7.),f=fract(an*7.);R0+=(h(vec3(sg,3.,1.))-.4)*30.*bk;gap=mix(1.,smoothstep(.05,.13,min(f,1.-f)),bk);}
float in_=smoothstep(92.,84.,d);float rip=sin(d*.22-t*3.+fb(vec3(v*.03,t*.4))*9.);vec3 pud=C*(.10+.16*fb(vec3(v*.028,t*.5+k)))+C*.13*pow(.5+.5*rip,5.)+vec3(.6,.8,1.)*.10*pow(.5+.5*rip,14.);if(bad)pud=mix(pud,vec3(.09,.0,.02)+C*.10*pow(fb(vec3(v*.05,t)),2.),bk);c=mix(c,pud*(1.-.35*smoothstep(80.,0.,d)),in_);
float m=smoothstep(13.,11.,abs(d-R0-4.))*gap;float ng=smoothstep(-1.,1.,(d-R0-4.)/12.);vec3 met=mix(vec3(.05,.06,.12),vec3(.62,.7,.9),pow(.5+.5*sin(ng*9.+an*12.566+.6),3.));met*=.55+.45*step(.18,fract(an*36.));c=mix(c,(met+C*.12)*(an<L?1.:.4),m);
float on=an<L?1.:0.;float fo=exp(-pow(abs(d-R0)/17.,1.5));float jit=(fb(vec3(cos(an*2.*PI)*5.+k,sin(an*2.*PI)*5.,t*4.))-.5)*26.;float b1=abs(d-R0+1.),b2=abs(d-R0+1.-jit);c+=fo*C*on*gap*(2.2/(b1+1.1)+1.5/(b2+.8));c+=fo*vec3(1.)*on*gap*(.35/(b1+.7)+.45/(b2+.6));c+=C*.30*exp(-abs(d-R0)/20.)*smoothstep(190.,130.,d);}}
c=c*(2.51*c+.03)/(c*(2.43*c+.59)+.14);c=pow(clamp(c,0.,1.),vec3(.92));gl_FragColor=vec4(c+(h(vec3(gl_FragCoord.xy,1.))-.5)*.012,1.);}