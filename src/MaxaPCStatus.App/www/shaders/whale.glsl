#define V 3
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
float dots(vec2 p,float th){vec2 g=floor(p),f=fract(p)-.5;float a=h(vec3(g,6.));vec2 o=vec2(h(vec3(g,1.)),h(vec3(g,2.)))*.5-.25;return step(th,a)*(.55+.45*sin(t*2.+a*50.))*.02/(dot(f-o,f-o)+.012);}
vec3 fin_(float in_,float ed,vec3 A,vec3 B,vec2 q){return in_*(mix(B,A,smoothstep(.22,.0,ed))*(.12+.95*exp(-max(ed,0.)*9.))+B*.45*fb(vec3(q*3.5,t*.2)))+A*.6*smoothstep(.022,.004,abs(ed));}
vec3 jelly(vec2 q,float S,float ph,vec3 A,vec3 B){q/=S;vec3 c=vec3(0);
#if V==1
q/=1.25;float x=abs(q.x),fl=sin(t*1.3+ph-x*1.5);float cy=.12-.20*x*x+.13*fl*x*x;float th=.46*pow(max(1.-x/1.62,0.),1.25)+.03*step(x,1.6);float ed=min(th-abs(q.y-cy),1.62-x);float in_=smoothstep(0.,.015,ed);c+=fin_(in_,ed,A,B,q);c+=in_*A*dots(vec2(q.x*9.,(q.y-cy)*9.),.55)*.9;c+=in_*vec3(1.,.9,.95)*.018/(q.x*q.x+pow(q.y-.12,2.)*.35+.02);
c+=in_*B*.02/(abs(sin(x*7.+q.y*5.))+.05);float hx=abs(x-.17-.05*sin((q.y-.5)*6.));c+=A*.9*smoothstep(.05,.01,hx)*smoothstep(.78,.7,q.y)*smoothstep(.42,.5,q.y);
float y=-.30-q.y;if(y>0.)c+=A*.011/(abs(q.x-.09*sin(y*3.5-t*1.7)*y)+.008)*smoothstep(2.,0.,y);
#elif V==2
q*=.92;q.y=-q.y;q=mat2(.94,.34,-.34,.94)*q;float r=length(q)+.0001,a=atan(q.y,q.x);a=a<0.?a+2.*PI:a;float b=1.12;float lr=log(r)/b-(a/(2.*PI)-1.);float ed=(exp(b*(a/(2.*PI)-1.))-r);float in_=smoothstep(0.,.012,ed);float w=fract(lr),k=floor(lr);float th=a+2.*PI*k;
float sp=fract(th*2.55+.55*sin(w*PI));float sl=min(sp,1.-sp);c+=in_*(mix(B,A,w)*(.10+.42*sl)*(.5+.7*w)+A*.028/(sl+.03)*.42+vec3(1.,.8,.5)*.018/(min(w,1.-w)+.02)*.5);c+=in_*mix(A,vec3(1.),.4)*.006/(r*r+.008);c+=A*.7*smoothstep(.03,.005,abs(ed));c+=in_*B*dots(vec2(th*3.,w*4.),.8)*.5;
if(q.y<0.0||a<.9){float y=a<PI?q.y:0.;for(int n1=0;n1<8;n1++){float f=float(n1);float x=.40+f*.072+.10*sin(y*4.-t*1.5+f)*y;if(q.x>0.&&q.y>0.)c+=mix(A,vec3(1.,.3,.5),f/8.)*max(.0095/(abs(q.x-x)+.008)-.10,0.)*smoothstep(1.45+.2*sin(f*3.),0.,y);}}
#else
q/=1.22;q.y-=.07*sin(q.x*1.6-t*.9+ph);float s=clamp((q.x+1.45)/2.75,0.,1.);float cy=.10*s*s;float th=max(.47*pow(max(sin(PI*pow(s,.52)),0.),.75),.035*step(.8,s));float ed=th-abs(q.y-cy)*(q.y<cy?1.:1.25);float in_=smoothstep(0.,.015,ed)*step(-1.45,q.x)*step(q.x,1.29);
vec2 f=vec2(q.x-1.40,abs(q.y-.10)-.17);f=mat2(.80,.60,-.60,.80)*f;float fe=1.-length(f/vec2(.085,.25));float ft=smoothstep(0.,.08,fe);vec2 pf=mat2(.8,.6,-.6,.8)*(q-vec2(-.42,-.50));float pe=1.-length(pf/vec2(.13,.36));float pi_=smoothstep(0.,.05,pe);
c+=fin_(in_,ed,A,B,q)*step(-1.45,q.x)*step(q.x,1.3);c+=(ft*(.35+.6*exp(-max(fe,0.)*5.))+pi_*(.3+.6*exp(-max(pe,0.)*5.)))*mix(B,A,.6)*.9;c+=in_*vec3(.85,.95,1.)*dots(q*8.,.5)*.95;c+=in_*A*smoothstep(-.02,-.15,q.y-cy)*smoothstep(.1,-.5,q.x)*.028/(abs(sin((q.y-cy)*46.))+.05);
float e=length(q-vec2(-1.02,-.06));c+=vec3(1.)*smoothstep(.035,.02,e)+A*.004/(e*e+.004);float y=q.y-.42;if(y>0.)for(int n1=0;n1<4;n1++){float g=float(n1)-1.5;c+=A*.009/(abs(q.x+.85-g*.16*y*2.-.05*sin(y*8.-t*3.+g))+.01)*smoothstep(.62,0.,y);}
#endif
return c+A*.05*exp(-length(q)*1.4);}
void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5;float Y=u.y/VS.y+.5;vec3 c=mix(vec3(.003,.015,.04)*.35,vec3(.04,.20,.36)*.8,pow(Y,1.7));
float ra=u.x/(1500.-u.y);float sh=fb(vec3(ra*13.,t*.12,1.));c+=vec3(.35,.75,.95)*.75*pow(sh,3.)*pow(Y,2.2)*1.5;c+=vec3(.02,.10,.22)*pow(fb(vec3(u*.004,t*.08)),2.)*.8;
for(int k=0;k<3;k++){float z=k==0?85.:k==1?52.:30.;vec2 g=(u+vec2(sin(t*.2+float(k))*14.,-t*(9.-float(k)*2.)))/z,d=floor(g),q=fract(g)-.5;float a=h(vec3(d,4.+float(k)));vec2 o=vec2(h(vec3(d,1.)),h(vec3(d,2.)))*.6-.3;if(a>.72)c+=mix(vec3(.15,.85,1.),vec3(.7,.35,1.),step(.93,a))*(.5+.5*sin(t*2.+a*70.))*.0035/(dot(q-o,q-o)+.0035)*smoothstep(.5,.2,length(q));}
c+=jelly(u-J1,52.,1.,vec3(.6,.9,1.),vec3(.15,.4,.9))*.55;c+=jelly(u-J2,38.,3.,vec3(.6,.9,1.),vec3(.15,.4,.9))*.45;
c+=jelly(u-H,152.,0.,vec3(1.,.28,.42),vec3(.16,.42,1.))*(u.y<H.y-325.?mix(.38,1.,smoothstep(H.y-515.,H.y-325.,u.y)):1.);
gl_FragColor=vec4(sqrt(min(c,vec3(4.))*.25)+(h(vec3(gl_FragCoord.xy,1.))-.5)*.008,1.);}