precision highp float;uniform float t,sc,MX;uniform vec4 PL;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return id<0.5?uC[0]:id<1.5?uC[1]:id<2.5?uC[2]:id<3.5?uC[3]:id<4.5?uC[4]:uC[5];}
float load(float id){return id<0.5?uL[0].x:id<1.5?uL[1].x:id<2.5?uL[2].x:id<3.5?uL[3].x:id<4.5?uL[4].x:uL[5].x;}
float brk(float id){return id<0.5?uL[0].y:id<1.5?uL[1].y:id<2.5?uL[2].y:id<3.5?uL[3].y:id<4.5?uL[4].y:uL[5].y;}
float unk(float id){return id<0.5?uL[0].z:id<1.5?uL[1].z:id<2.5?uL[2].z:id<3.5?uL[3].z:id<4.5?uL[4].z:uL[5].z;}
#define PI 3.14159265
float h(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z);}
float fb(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n(p);p=p*2.03+7.1;a*=.5;}return s;}
mat2 R(float a){float c=cos(a),s=sin(a);return mat2(c,-s,s,c);}
#define HC vec3(H/122.,0.)

vec3 lq;float lid,lang;
void ringSpace(vec3 p){vec2 g0=uQ[1]/122.;float gy=uQ[4].y/122.;float c=clamp(floor((p.x-g0.x)/2.7+.5),-1.,1.),r=p.y>(g0.y+gy)*.5?0.:1.;lid=c+1.+r*3.;lq=p-vec3(g0.x+c*2.7,r<.5?g0.y:gy,0.);lq.xz*=R(.28*sin(t*.5+lid*1.9)+.12);lq.yz*=R(.16*cos(t*.43+lid*2.3));lang=atan(lq.x,lq.y)/(2.*PI);lang=lang<0.?lang+1.:lang;}
// Девет ключа по пръстена, от върха по часовника: x и y спрямо най-близкия, z – кой е той. Натоварването ги заключва един по един, а следващият мига.
vec3 key(vec3 q,float an){float k=floor(an*9.+.5),a=(an-k/9.)*2.*PI,r=length(q.xy);return vec3(r*sin(a),r*cos(a),k>8.5?0.:k);}
float lit(float k){float f=clamp(load(lid)*9.-k,0.,1.);f=f<.999?f*(.5+.5*sin(t*4.5)):1.;return (brk(lid)>.5?.55+.45*sin(t*9.+k*2.4):f)*(1.-unk(lid));}
// Големият портал: на всеки 45 секунди ключовете му светват един по един, водата изригва напред, прибира се и остава спокойна, после порталът се затваря.
#define HS2 1.46
float hu,hopen,hjet;vec3 hq,hcol;float hang;
void gateTime(){hu=mod(t+29.8,45.);hopen=smoothstep(9.,9.25,hu)*(1.-smoothstep(38.,39.5,hu));float b=hu-9.;hjet=smoothstep(0.,.55,b)*(1.-smoothstep(1.1,3.,b));hcol=mix(vec3(.10,.48,1.),vec3(1.,.10,.06),clamp(PL.w*1.6,0.,1.));}
float hlit(float k){return smoothstep(k+.1,k+.3,hu)*(1.-smoothstep(38.6,39.6,hu));}
float keyW(float y){return .038+.32*(y-.80);}
float tor(vec3 q,float a,float b){return length(vec2(length(q.xy)-a,q.z))-b;}
vec2 gate(vec3 q,float an,float cut){float rr=length(q.xy);vec2 w2=abs(vec2(rr-.845,q.z))-vec2(.105,.055);float a=length(max(w2,0.))+min(max(w2.x,w2.y),0.)-.012;a=max(a,-max(abs(rr-.80)-.036,.045+q.z));a=max(a,cut);
vec3 ky=key(q,an);float b=max(max((abs(ky.x)-keyW(ky.y))*.95,abs(ky.y-.91)-.10),abs(q.z)-.105);b=max(b,cut);return b<a?vec2(b,7.):vec2(a,6.);}
vec2 map(vec3 p){ringSpace(p);vec3 q=lq;float cut=-1.,bk=brk(lid);if(bk>.01){float s=floor(lang*7.),f=fract(lang*7.);float k=h(vec3(s,3.,1.));q.z+=(k-.5)*.5*bk;q.xy*=1.-(k-.3)*.13*bk;cut=(.10*bk-min(f,1.-f))*.75;}
vec2 m=gate(q,lang,cut);
vec3 w=p-HC;float L=length(w),B=1.85+hjet*1.5;w.xz*=R(-.84-.07*sin(t*.4)-PL.z*.25);w.yz*=R(.24+.06*cos(t*.33)+PL.y*.2);hq=w/HS2;hang=atan(hq.x,hq.y)/(2.*PI);hang=hang<0.?hang+1.:hang;if(L>B+.3){m.x=min(m.x,L-B);return m;}
vec2 g=gate(hq,hang,-1.);g.x*=HS2;if(g.x<m.x)m=vec2(g.x,g.y+2.);
if(hopen>.01){float rr=length(hq.xy),d=max(rr-.75*hopen,abs(hq.z)-.012);
if(hjet>.01){float e=hjet*1.3,z=clamp(-hq.z,0.,e),f=z/e;float c=length(vec3(hq.xy,hq.z+z))-(.50-.17*sin(f*2.6)-.02*f)*min(1.,hjet*2.5);c+=.075*sin(hq.x*11.+t*5.)*sin(hq.y*10.-t*6.)*sin(hq.z*9.+t*9.)+.03*sin(hq.x*27.-t*7.)*sin(hq.y*25.)*sin(hq.z*23.+t*11.);d=min(d,c*.55);}
d*=HS2;if(d<m.x)m=vec2(d,3.);}
return m;}
vec3 sky(vec3 d){float v=max(d.y,0.);vec3 c=mix(vec3(.02,.13,.20),vec3(.012,.012,.05),smoothstep(0.,.4,v));c+=vec3(.0,.45,.5)*exp(-v*16.)*.55;vec3 q=d*3.2;float a=fb(q*1.3+3.),b=fb(q*2.+a*2.5+9.);c+=vec3(.42,.05,.55)*pow(b,3.)*.95*smoothstep(-.02,.22,v)+vec3(.02,.35,.55)*pow(a,4.)*1.6;
vec3 md=normalize(vec3(MX,.335,1.));vec3 u=normalize(cross(md,vec3(0,1,0))),w=cross(u,md);vec2 m=vec2(dot(d,u),dot(d,w))/.115;float r=length(m);float mk=0.;if(d.z>0.&&r<1.){vec3 N=vec3(m,sqrt(1.-r*r));float l=max(dot(N,normalize(vec3(-.8,-.25,.35))),0.);c=vec3(.75,.55,.95)*(l*(.5+.8*fb(N*vec3(2.,6.,2.)+4.)))+c*.12;mk=1.;}
for(int k=0;k<2;k++){vec3 g=d*(k==0?130.:240.),i=floor(g);float s=h(i);if(s>.985)c+=(1.-mk)*vec3(.8,.93,1.)*smoothstep(.45,.0,length(fract(g)-.5))*(s-.985)*70.*smoothstep(.0,.12,v);}
float az=d.x/max(d.z,.05);float mt=.035+.10*fb(vec3(az*4.,1.,2.))*fb(vec3(az*11.,5.,1.))*2.+.05*smoothstep(.25,.75,abs(az));if(d.z>0.&&v<mt)c=mix(vec3(.0,.10,.14),vec3(.004,.012,.03),smoothstep(0.,mt,v)*.8+.2);return c;}
vec3 env(vec3 d){vec3 c=sky(d)*1.2;c+=vec3(.5,.85,1.)*smoothstep(.93,.985,dot(d,normalize(vec3(-.5,.8,-.6))))*2.6;c+=vec3(1.,.25,.7)*smoothstep(.88,.98,dot(d,normalize(vec3(.8,.3,-.5))))*1.5;c+=vec3(.1,.5,.9)*smoothstep(.1,.0,abs(d.y+.25+d.x*.2))*.5*step(d.z,0.);return c;}
vec3 nor(vec3 p){vec3 q=vec3(0);for(int i=0;i<4;i++){float k=float(i);vec3 e=vec3(mod(k,2.)*2.-1.,(k>1.5?1.:-1.),0.);e.z=e.x*e.y;q+=e*map(p+e*.0025).x;}return normalize(q);}
vec3 trace(vec3 o,vec3 d,int N,float mx,out float hit){vec3 g=vec3(0);float s=0.;hit=-1.;vec2 m;vec3 p;for(int i=0;i<170;i++){if(i>=N)break;p=o+d*s;m=map(p);if(m.x<.0016){hit=s;break;}
vec3 kg=key(lq,lang);float kl=lit(kg.z);if(kl>.01){vec3 dk=vec3(kg.x,kg.y-.92,lq.z+.10);g+=colr(lid)*kl*min(m.x,.25)*.016/(dot(dk,dk)+.010);}
float L=length(p-HC);if(L<3.6){vec3 kh=key(hq,hang);float hk=hlit(kh.z);if(hk>.01){vec3 dk=vec3(kh.x,kh.y-.92,hq.z+.10);g+=mix(vec3(1.,.36,.05),vec3(1.,.05,.04),PL.w)*hk*min(m.x,.25)*.008/(dot(dk,dk)+.012)*smoothstep(3.4,1.7,L);}float dw=length(vec2(max(length(hq.xy)-.6,0.),max(abs(hq.z)-hjet*1.2,0.)));g+=hcol*hopen*min(m.x,.3)*(.016+.025*hjet)/(dw*dw+.10)*smoothstep(3.4,1.7,L);}s+=m.x*.82;if(s>mx)break;}
if(hit<0.)return g;vec3 N3=nor(p),r=reflect(d,N3);float F=pow(1.-max(dot(-d,N3),0.),5.);map(p);float id=lid,an=lang;vec3 E=env(r),c;vec3 toH=HC-p;float hl=max(dot(N3,normalize(toH)),0.)/(1.+.10*dot(toH,toH));
if(m.y>5.5){bool H2=m.y>7.5;if(H2){m.y-=2.;an=hang;E=mix(E,vec3(dot(E,vec3(.33))),.8)*.7;}vec3 q=H2?hq:lq,k=key(q,an),kc=H2?mix(vec3(1.,.36,.05),vec3(1.,.05,.04),PL.w):colr(id);float rr=length(q.xy),L=H2?hlit(k.z):lit(k.z),un=H2?0.:unk(id),front=smoothstep(-.02,-.04,q.z);c=vec3(.20,.225,.27)*(.35+1.1*max(dot(N3,normalize(vec3(-.35,.65,-.7))),0.))*(.75+.5*n(q*14.))+E*mix(.16,.6,F);
if(m.y<6.5){float tr=front*step(abs(rr-.80),.034),cell=an*36.+(H2?min(hu,9.)*2.5:t*.10),ci=floor(cell);vec2 gv=vec2(fract(cell),(rr-.766)/.068);vec2 gp=floor(gv*vec2(6.,5.));float in2=step(1.,gp.x)*step(gp.x,4.)*step(1.,gp.y)*step(gp.y,3.);float mk=in2*step(.46,h(vec3(min(gp.x,5.-gp.x)+2.,gp.y+3.,mod(ci,36.)+1.)));
c=mix(c,vec3(.045,.055,.075)+E*.06,tr);c+=tr*mk*vec3(.30,.36,.44);c*=1.-.6*front*smoothstep(.006,.002,abs(rr-.905));c+=kc*L*.5*exp(-dot(vec2(k.x,k.y-.92),vec2(k.x,k.y-.92))*42.);}
else{float w=keyW(k.y)-abs(k.x),core=smoothstep(.020,.030,w)*smoothstep(.835,.850,k.y)*smoothstep(.995,.980,k.y)*front;c*=1.25;c=mix(c,vec3(.05,.04,.05)+E*.10+kc*.10*(1.-un),core);c+=core*L*(kc*1.7+vec3(.07));}c+=H2?hcol*hopen*smoothstep(1.,.72,rr)*.5:vec3(0);c=mix(c,vec3(dot(c,vec3(.33)))*.7,un);}
else if(m.y<1.5){c=E;}
else{float rr=length(hq.xy),sp=1.+2.*PL.w;vec3 q=vec3(hq.xy*3.2,t*.45*sp);float a=fb(q+vec3(0.,0.,hq.z*2.)),v=fb(vec3(hq.xy*5.+a*2.4,t*.6*sp+hq.z*4.)),w=.5+.5*sin(rr*26.-t*3.*sp+a*7.),out2=smoothstep(.03,.12,-hq.z);
c=mix(hcol*vec3(.08,.13,.26),hcol*vec3(.45,.72,.85)+.01,smoothstep(.28,.75,v));c+=(hcol*.8+.2)*pow(w,5.)*.30*smoothstep(.2,.6,a);c+=(hcol*.8+.12)*smoothstep(.55,.76,rr)*.45;
c=mix(c,mix(hcol*vec3(.35,.55,.75),vec3(.62,.84,1.)*mix(vec3(1.),vec3(1.,.55,.4),PL.w),smoothstep(.32,.72,v)),out2);c+=E*.12+hcol*F*.8;c*=1.+hjet*.2;}
return c+g;}
void main(){gateTime();vec2 u=gl_FragCoord.xy/sc-VS*.5;vec3 P=vec3(u/122.,0.),o=vec3(0.,-2.5,-13.),d=normalize(P-o);float ht;vec3 c=vec3(0),mul=vec3(1);vec3 ro=o+d*9.8;float mx=8.;const float W=-3.35;
for(int b=0;b<2;b++){vec3 g=trace(ro,d,b==0?170:95,mx,ht);c+=mul*g;if(ht>0.)break;if(b==1||d.y>-.0005){c+=mul*sky(d);break;}
float s=(W-o.y)/d.y;vec3 p=o+d*s;float fd=exp(-s*.018);vec3 q=vec3(p.xz*vec2(1.6,.9),t*.35);vec3 f3=vec3(0);for(int i=0;i<3;i++){float w=fb(q+vec3(i==1?.05:0.,i==2?.05:0.,0.));if(i==0)f3.x=w;else if(i==1)f3.y=w;else f3.z=w;}vec3 N=normalize(vec3((f3.x-f3.y)*1.1*fd,1.,(f3.x-f3.z)*1.1*fd));float F=.32+.68*pow(1.-max(dot(-d,N),0.),4.);
vec3 tH=HC-p;c+=fd*(vec3(.0,.025,.04)+hcol*hopen*(.06+.10*hjet)/(1.+dot(tH,tH)*.06))+(1.-fd)*vec3(.02,.16,.21);mul=F*fd*vec3(.78,.95,1.);d=reflect(d,N);d.y=abs(d.y)+.0006;ro=p+d*.02;mx=24.;}
vec2 q=u/(VS*.5);c*=1.-.28*dot(q,q)*.6;c=c*(2.51*c+.03)/(c*(2.43*c+.59)+.14);c=pow(clamp(c,0.,1.),vec3(.90));gl_FragColor=vec4(c+(h(vec3(gl_FragCoord.xy,1.))-.5)*.012,1.);}