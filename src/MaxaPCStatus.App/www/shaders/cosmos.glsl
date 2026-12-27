precision highp float;uniform float t,sc,MX,uS[6];uniform vec2 HS,EA;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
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
// Земята за диска с Windows: океани, суша, полюси и облаци. EA: радиус (0 – няма) и колко е червена при проблем.
vec3 globe(vec2 p,vec2 L,float bk,vec3 col){float r=EA.x,d=length(p);vec3 g=mix(vec3(.12,.42,1.),vec3(1.,.08,.12),EA.y);
if(d<r){vec3 N=vec3(p,sqrt(r*r-d*d))/r,q=N,w=N;q.xz*=R(t*.1+2.2);w.xz*=R(t*.14+.6);float e=fb(q*1.55+3.1)+.22*fb(q*5.+9.),land=smoothstep(.565,.6,e);
vec3 sea=mix(vec3(.01,.07,.30),vec3(.03,.28,.55),smoothstep(.42,.58,e)),dry=mix(vec3(.05,.27,.06),vec3(.42,.32,.12),smoothstep(.35,.65,fb(q*3.+20.)));vec3 c=mix(sea,dry,land);
c=mix(c,vec3(.85,.92,1.),smoothstep(.84,.92,abs(q.y)+.12*(fb(q*6.)-.5)));c=mix(c,vec3(.95),smoothstep(.55,.78,fb(w*vec3(2.2,4.2,2.2)+fb(w*3.)*1.3))*.75);
c=mix(c,c*vec3(1.1,.3,.3)+vec3(.30,.0,.02),EA.y*.75);if(bk>.01){float v=1.-abs(fb(q*3.+3.)*2.-1.);c=mix(c,mix(vec3(.05,.01,.03),vec3(1.,.16,.12),smoothstep(.86,.99,v)),bk);}
float l=max(dot(N,normalize(vec3(L,.75))),0.);c*=.2+1.2*l;c*=mix(.68,1.,smoothstep(6.,50.,d));return c+g*pow(1.-N.z,2.5)*1.6;}
return col+g*exp(-(d-r)/14.)*.8;}
vec3 planet(vec2 p,float id,vec3 A,vec3 B,vec2 L,float bk,vec3 col){float r=78.,d=length(p);vec3 g=mix(A,B,.4);
if(d<r){vec3 N=vec3(p,sqrt(r*r-d*d))/r;vec3 q=N;q.xz*=R(t*.12+id);float v=0.;vec3 lava=vec3(0);if(bk>.01){v=1.-abs(fb(q*3.+id)*2.-1.);lava=mix(vec3(.05,.01,.03),vec3(1.,.16,.12),smoothstep(.86,.99,v))+vec3(1.,.7,.4)*smoothstep(.965,1.,v);}
{v=fb(vec3(q.x*1.5,q.y*(id<3.?4.:7.),q.z*1.5)+fb(q*3.+id)*1.6+id*5.);col=mix(mix(A*.35,B,smoothstep(.25,.75,v)),lava,bk);}
float l=max(dot(N,normalize(vec3(L,.75))),0.);col*=.16+1.15*l;col*=mix(.62,1.,smoothstep(8.,60.,d));col+=g*pow(1.-N.z,2.5)*1.5;}
else col+=g*exp(-(d-r)/17.)*.85;return col;}
void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5-H;vec3 c;float b=length(u)/38.;
if(b<11.){mat2 ro=R(-.16);vec2 e=ro*u;vec3 d=normalize(vec3(e/38.,22.)),p=vec3(0,0,-22.)+d*11.;mat2 ti=R(.17);p.yz*=ti;d.yz*=ti;vec3 hh=cross(p,d);float h2=dot(hh,hh);vec3 a=vec3(0);float tr=1.;bool in_=false;
for(int i=0;i<230;i++){float r=length(p);if(r<1.){in_=true;break;}if(r>14.&&dot(p,d)>0.)break;float s=clamp(r*.055,.03,.4);vec3 o=p;d+=-1.5*h2*p/pow(r,5.)*s;p+=d*s;
if(o.y*p.y<0.){vec3 q=mix(o,p,o.y/(o.y-p.y));float R0=length(q.xz);if(R0>2.5&&R0<6.6){float w=HS.x,cs=q.x/R0,sn=q.z/R0;vec2 k=R(w)*vec2(cs,sn);float m=fb(vec3(R0*5.,k*2.6))*.75+n(vec3(R0*17.,k*3.))*.45;float x=(R0-2.5)/4.1;float den=smoothstep(0.,.07,x)*pow(1.-x,1.4)*smoothstep(.22,.85,m)*1.9;
vec3 hc=mix(vec3(1.,.93,.8),vec3(1.,.42,.12),smoothstep(0.,.3,x));hc=mix(hc,vec3(.95,.08,.5),smoothstep(.25,.62,x));hc=mix(hc,vec3(.35,.1,1.),smoothstep(.6,1.,x));vec3 v=vec3(-sn,0.,cs);float dp=pow(1.+.5*dot(v,-normalize(d)),3.);a+=tr*hc*den*dp*1.7;tr*=1.-min(den,1.)*.6;}}}
vec3 bgc=vec3(0);if(!in_){d.yz*=R(-.17);vec2 z=d.z>.05?d.xy/d.z*22.*38.:d.xy*3000.;z=z*ro;bgc=mix(sky(z),sky(u),smoothstep(8.,11.,b));}c=a*(1.+HS.y*.55)+bgc*tr;c+=vec3(.5,.12,.5)*exp(-abs(b-3.6)*.75)*.22*(in_?0.:1.);}
else c=sky(u);
for(int i=0;i<6;i++){vec2 q=u+H-uQ[i];float s=uS[i];if(dot(q,q)<40000.+s*80000.){vec2 g=normalize(H-uQ[i]);float x=dot(q,g),y=dot(q,vec2(-g.y,g.x)),X=max(x,0.),z=X/(1.+1.75*s);y=(y-s*.0017*X*X)*(1.+s*1.9*z/78.);q=g*(min(x,0.)+z)+vec2(-g.y,g.x)*y;
if(i==3&&EA.x>0.)c=globe(q,g*.95,uL[i].y,c);else c=planet(q,float(i),uC[i]*.62,mix(uC[i],vec3(1.),.42),g*.95,uL[i].y,c);c+=vec3(1.,.42,.16)*s*smoothstep(45.,200.,x)*smoothstep(82.,60.,length(q))*1.3;}}
c=1.-exp(-c*1.35);gl_FragColor=vec4(pow(c,vec3(.88)),1.);}