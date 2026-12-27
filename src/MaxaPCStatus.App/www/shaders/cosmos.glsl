precision highp float;uniform float t,sc,MX,uS[6],uE[6];uniform float HL;uniform vec2 HS,EA;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return id<0.5?uC[0]:id<1.5?uC[1]:id<2.5?uC[2]:id<3.5?uC[3]:id<4.5?uC[4]:uC[5];}
float load(float id){return id<0.5?uL[0].x:id<1.5?uL[1].x:id<2.5?uL[2].x:id<3.5?uL[3].x:id<4.5?uL[4].x:uL[5].x;}
float brk(float id){return id<0.5?uL[0].y:id<1.5?uL[1].y:id<2.5?uL[2].y:id<3.5?uL[3].y:id<4.5?uL[4].y:uL[5].y;}
float unk(float id){return id<0.5?uL[0].z:id<1.5?uL[1].z:id<2.5?uL[2].z:id<3.5?uL[3].z:id<4.5?uL[4].z:uL[5].z;}
float h(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z);}
float fb(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n(p);p=p*2.03+7.1;a*=.5;}return s;}
vec3 sky(vec2 u){float a=fb(vec3(u*.0042,1.)),b=fb(vec3(u*.006+a*2.,5.));vec3 c=vec3(.012,.012,.045)+vec3(.30,.05,.42)*pow(a,3.)*1.5+vec3(.0,.25,.42)*pow(b,4.)*2.2;
for(int k=0;k<2;k++){float z=k==0?26.:11.;vec2 g=floor(u/z),q=fract(u/z)-.5;float r=h(vec3(g,3.+float(k)));vec2 o=vec2(h(vec3(g,8.)),h(vec3(g,9.)))*.6-.3;if(r>.86)c+=vec3(.8,.9,1.)*smoothstep(k==0?.09:.11,0.,length(q-o))*(r-.86)*7.;}return c;}
mat2 R(float a){float c=cos(a),s=sin(a);return mat2(c,-s,s,c);}
// Готовите повърхности от img/planeti.jpg: 2 на 4 клетки. EA: радиус на Земята (0 – няма) и колко е червена при проблем.
uniform sampler2D TX;
vec3 skin(float id,vec3 q){vec2 e=clamp(vec2(atan(q.x,q.z)/6.2831853+.5,acos(clamp(q.y,-1.,1.))/3.1415927),.002,.998);return texture2D(TX,(vec2(mod(id,2.),floor(id*.5+.01))+e)/vec2(2.,4.)).rgb;}
// p – точка в планетата, r – радиусът ѝ, E – Земя ли е.
vec3 planet(vec2 p,float r,bool E,float id,float rd,float un,vec3 g,vec2 L,float bk){float d=length(p);vec3 N=vec3(p,sqrt(max(r*r-d*d,0.)))/r,q=N,w=N;q.xz*=R(E?t*.1+2.2:t*.12+id);
vec3 c=skin(id,q);if(E){w.xz*=R(t*.14+.6);c=mix(c,vec3(.95),skin(7.,w).r);}else c=mix(c,skin(6.,q),un);
c=mix(c,c*vec3(1.05,.28,.28)+vec3(.28,0.,.02),rd*.75);if(bk>.01){float v=1.-abs(fb(q*3.+id)*2.-1.);c=mix(c,mix(vec3(.05,.01,.03),vec3(1.,.16,.12),smoothstep(.86,.99,v))+vec3(1.,.7,.4)*smoothstep(.965,1.,v),bk);}
float l=max(dot(N,normalize(vec3(L,.75))),0.);c*=.18+1.17*l;c*=mix(.65,1.,smoothstep(7.,55.,d));return c+g*pow(1.-N.z,2.5)*1.5;}
void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5-H;vec3 c;float b=length(u)/33.;
if(b<11.){mat2 ro=R(-.16);vec2 e=ro*u;vec3 d=normalize(vec3(e/33.,22.)),p=vec3(0,0,-22.)+d*11.;mat2 ti=R(.17);p.yz*=ti;d.yz*=ti;vec3 hh=cross(p,d);float h2=dot(hh,hh);vec3 a=vec3(0);float tr=1.;bool in_=false;
for(int i=0;i<230;i++){float r=length(p);if(r<1.){in_=true;break;}if(r>14.&&dot(p,d)>0.)break;float s=clamp(r*.055,.03,.4);vec3 o=p;d+=-1.5*h2*p/pow(r,5.)*s;p+=d*s;
if(o.y*p.y<0.){vec3 q=mix(o,p,o.y/(o.y-p.y));float R0=length(q.xz);if(R0>2.5&&R0<6.6){float w=HS.x,cs=q.x/R0,sn=q.z/R0;vec2 k=R(w)*vec2(cs,sn);float m=fb(vec3(R0*5.,k*2.6))*.75+n(vec3(R0*17.,k*3.))*.45;float x=(R0-2.5)/4.1;float den=smoothstep(0.,.07,x)*pow(1.-x,1.4)*smoothstep(.22,.85,m)*1.9;
// Нажежен газ: най-горещ и почти бял отвътре, жълт, оранжев и тъмночервен навън. С натоварването белият край се разширява.
float T=x/(.62+.75*HL);vec3 hc=mix(vec3(1.,.95,.86),vec3(1.,.72,.34),smoothstep(0.,.35,T));hc=mix(hc,vec3(1.,.40,.10),smoothstep(.3,.75,T));hc=mix(hc,vec3(.62,.13,.03),smoothstep(.75,1.4,T));vec3 v=vec3(-sn,0.,cs);float dp=pow(1.+.5*dot(v,-normalize(d)),3.);a+=tr*hc*den*dp*1.7;tr*=1.-min(den,1.)*.6;}}}
vec3 bgc=vec3(0);if(!in_){d.yz*=R(-.17);vec2 z=d.z>.05?d.xy/d.z*22.*33.:d.xy*3000.;z=z*ro;bgc=mix(sky(z)*vec3(.35,.8,.9),sky(u),smoothstep(6.,11.,b));}c=a*(.5+1.1*HL)*(1.+HS.y*.55)+bgc*tr;c+=vec3(.55,.24,.07)*(.45+.9*HL)*exp(-abs(b-3.6)*.75)*.22*(in_?0.:1.);}
else c=sky(u);
// Всяка точка е най-много в една планета: тя се намира тук, а повърхността се смята само веднъж след цикъла.
float I=-1.,S=0.,RD=0.,UN=0.,BK=0.,RR=78.;vec2 Q=vec2(0),G=vec2(0);vec3 K=vec3(0);
for(int i=0;i<6;i++){vec2 q=u+H-uQ[i];float s=uS[i];if(dot(q,q)<40000.+s*80000.){vec2 g=normalize(H-uQ[i]);float x=dot(q,g),y=dot(q,vec2(-g.y,g.x)),X=max(x,0.),z=X/(1.+1.75*s);y=(y-s*.0017*X*X)*(1.+s*1.9*z/78.);q=g*(min(x,0.)+z)+vec2(-g.y,g.x)*y;
bool E=i==3&&EA.x>0.;float r=E?EA.x:78.,d=length(q);vec3 k=E?mix(vec3(.12,.42,1.),vec3(1.,.08,.12),EA.y):mix(uC[i]*.62,mix(uC[i],vec3(1.),.42),.4);
// Сияние има само Земята; при другите то е червено предупреждение за проблем.
float w=E?1.:max(uE[i],uL[i].y);
if(d<r){I=float(i);S=s*smoothstep(45.,200.,x)*smoothstep(82.,60.,d);Q=q;G=g*.95;K=k*w;RR=r;RD=uE[i];UN=uL[i].z;BK=uL[i].y;}else c+=k*w*.83*exp(-(d-r)/(E?14.:17.));}}
if(I>=0.)c=mix(c,planet(Q,RR,EA.x>0.&&I>2.5&&I<3.5,I,RD,UN,K,G,BK)+vec3(1.,.42,.16)*S*1.3,smoothstep(0.,1.3,RR-length(Q)));
c=1.-exp(-c*1.35);gl_FragColor=vec4(pow(c,vec3(.88)),1.);}