precision highp float;uniform float t,sc,MX;uniform vec4 TU,TV;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return id<0.5?uC[0]:id<1.5?uC[1]:id<2.5?uC[2]:id<3.5?uC[3]:id<4.5?uC[4]:uC[5];}
float load(float id){return id<0.5?uL[0].x:id<1.5?uL[1].x:id<2.5?uL[2].x:id<3.5?uL[3].x:id<4.5?uL[4].x:uL[5].x;}
float brk(float id){return id<0.5?uL[0].y:id<1.5?uL[1].y:id<2.5?uL[2].y:id<3.5?uL[3].y:id<4.5?uL[4].y:uL[5].y;}
float unk(float id){return id<0.5?uL[0].z:id<1.5?uL[1].z:id<2.5?uL[2].z:id<3.5?uL[3].z:id<4.5?uL[4].z:uL[5].z;}
#define PI 3.14159265
float h(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z);}
float fb(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n(p);p=p*2.03+7.1;a*=.5;}return s;}
// „Кораб“: предно стъкло, през което се лети в светещ тунел според натоварването, и табло под него.
float oct(vec2 w,vec2 b,float ch){vec2 q=abs(w);return max(max(q.x-b.x,q.y-b.y),(q.x+q.y-b.x-b.y+ch)*.7071);}
float seam(float d){d=abs(d);return smoothstep(2.6,1.,d);}
float lip(float d){return smoothstep(1.2,0.,abs(d-3.));}
float rivet(vec2 v){float d=length(v);return smoothstep(5.,4.,d)*(.6+.9*smoothstep(4.5,0.,length(v-vec2(-1.3,1.6))));}
vec3 space(vec2 p,float l,float bad){float r=length(p)+.001,a=atan(p.y,p.x)/(2.*PI)+.5;vec3 tint=mix(vec3(.30,.55,1.),vec3(1.,.10,.12),bad);
vec3 c=mix(vec3(.002,.004,.014),vec3(.02,.002,.005),bad);
// Стените на тунела: дълги светли нишки, усукани около посоката, и пръстени, които прелитат покрай кабината.
float an=a*2.*PI+90./(r+70.)+TU.y*.35,z=150./r+TU.x*.8;vec2 e=vec2(cos(an),sin(an));float f1=fb(vec3(e*2.6,z*.45)),f2=n(vec3(e*11.,z*.30+7.)),fil=pow(max(0.,1.-abs(f1-.47)*7.),3.);float fade=smoothstep(14.,120.,r)*(1.-.35*smoothstep(300.,700.,r));
vec3 deep=mix(vec3(.03,.12,.55),vec3(.55,.02,.05),bad),hot=mix(mix(vec3(.20,.62,1.),vec3(.55,.60,1.),l),vec3(1.,.28,.20),bad);
c+=(deep*(.16+smoothstep(.22,.72,f1))*(.55+.8*f2)+hot*fil*(.30+.55*f2))*fade*(.40+.75*l);float rg=fract(z*.32);c+=hot*(smoothstep(.16,.0,abs(rg-.5))*.16+smoothstep(.030,.0,abs(rg-.5))*.34)*fade*(.5+.5*f2);
c+=hot*(.10+.35*l)*exp(-r/(30.+45.*l));c+=mix(vec3(.85,.93,1.),vec3(1.,.7,.6),bad)*(.12+.8*l)*exp(-r/(12.+12.*l));
for(int i=0;i<4;i++){float k=float(i),N=38.+k*27.,g=(a+k*.137)*N,id=floor(g),rn=h(vec3(id,k*7.+1.,2.)),rho=mix(34.,250.,h(vec3(id,k*3.,9.))),x=rho/r*.34+TU.x*(.55+.3*rn)+rn*13.,f=fract(x),ce=h(vec3(id,floor(x),k+5.));
float side=abs(fract(g)-.5-(rn-.5)*.5)*r*2.*PI/N,wd=.7+1.1*smoothstep(20.,260.,r),mn=rho*.34/(r*r)*2.4*wd,len=max(mn,l*.62);float on=step(.35,ce)*smoothstep(wd+.8,wd-.3,side)*smoothstep(0.,mn*.4+.002,f)*smoothstep(len,len*.25,f)*smoothstep(10.,60.,r);
vec3 sc=mix(vec3(1.),mix(vec3(.45,.70,1.),vec3(1.,.80,.50),step(.72,rn)),.65*step(.35,rn));sc=mix(sc,vec3(1.,.42,.42),bad*.8);c+=sc*on*(.5+1.7*ce)*(1.-.35*l)*(.45+.55*smoothstep(20.,200.,r));}
return c;}
vec3 metal(vec2 u){float g=n(vec3(u.x*.012,u.y*.9,1.))*.5+n(vec3(u.x*.05,u.y*2.1,4.))*.5,w=n(vec3(u*.011,8.));return vec3(.095,.114,.150)*(.72+.35*g)*(.75+.5*w);}
void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5;bool wide=VS.x>VS.y*1.12;float l=TV.w,bad=max(max(max(brk(0.),brk(1.)),max(brk(2.),brk(3.))),max(brk(4.),brk(5.))),al=bad*(.55+.45*sin(t*4.));
// Стъклото: почти по цялата ширина, със скосени ъгли и леко извит долен ръб над таблото.
float top=VS.y*.5-14.,bot=(wide?H.y-252.:H.y-196.)+(wide?26.:16.)*(1.-pow(abs(u.x)/(VS.x*.5),2.))-(wide?14.:6.),hx=VS.x*.5-18.;vec2 C=vec2(0.,(top+bot)*.5),B=vec2(hx,(top-bot)*.5),w=u-C;float ch=wide?96.:80.,d=oct(w,B,ch);vec3 glow=mix(vec3(.20,.48,1.),vec3(1.,.10,.12),bad);vec3 c;
if(d<0.){vec2 v=(u-H-TU.zw)*(wide?vec2(.72,1.):vec2(.85,1.));c=space(v,l,bad);float k=w.x*.8+w.y,gl=smoothstep(30.,0.,abs(k-B.x*.30))+.6*smoothstep(9.,0.,abs(k-B.x*.30-60.))+.7*smoothstep(22.,0.,abs(k+B.x*.42));c+=vec3(.5,.65,.9)*gl*.010;c*=.35+.65*smoothstep(0.,-26.,d);
// Подпорите се разтварят надолу, както се виждат от пилотското място.
float h1=(top-u.y)/(top-bot),bx=mix(B.x*.30,B.x*.56,h1),q=abs(abs(u.x)-bx),hw=mix(7.,13.,h1);float m=smoothstep(hw+.6,hw-.6,q);vec3 st=metal(u.yx)*(1.9-1.2*smoothstep(0.,hw,q))+glow*(.03+.06*l)*smoothstep(hw*.3,hw,q);c=mix(c*(1.-.5*smoothstep(hw+9.,hw,q)),st,m);}
else{c=metal(u);
if(d<18.){float e=smoothstep(0.,3.,d)*smoothstep(18.,15.,d),li=dot(normalize(w/B),vec2(-.25,.95));c=metal(u)*(1.7+.8*li*(d<7.?-1.:1.))*(.5+.5*e)+glow*(.04+.12*l)*smoothstep(9.,0.,d);
float mx=mod(u.x+36.,72.)-36.;if(abs(u.x)<B.x-ch+30.)c+=vec3(.20,.24,.31)*rivet(vec2(mx,d-10.));}
else{c*=1.-.6*smoothstep(14.,0.,d-18.);if(u.y<C.y){float y=u.y;
// Таблото: плочи с фуги; най-светло е горе, където пада светлината от тунела.
c*=1.18-.35*smoothstep(0.,460.,bot-y);
if(wide){float xl=H.x-311.,xr=H.x+371.,ys=H.y-454.;bool mid=u.x>xl&&u.x<xr;float a1=max(seam(u.x-xl),seam(u.x-xr));if(mid)a1=max(a1,seam(y-ys));c=mix(c,vec3(.004,.005,.008),a1);c+=vec3(.05,.06,.08)*max(max(lip(u.x-xl),lip(u.x-xr)),mid?lip(y-ys):0.)*(1.-a1);
vec2 r1=vec2(min(abs(u.x-xl),abs(u.x-xr))-14.,min(abs(y-ys),min(abs(y-H.y+288.),abs(y-H.y+622.)))-14.);c+=vec3(.16,.19,.25)*rivet(r1);}
else{float ys=H.y-670.,y1=H.y-363.,y2=H.y-978.,sx=min(abs(u.x-H.x-164.7),abs(u.x-H.x+164.7));if(y<y1&&y>y2){float a1=max(seam(sx),seam(y-ys));c=mix(c,vec3(.004,.005,.008),a1);c+=vec3(.05,.06,.08)*max(lip(sx),lip(y-ys))*(1.-a1);c+=vec3(.16,.19,.25)*rivet(vec2(sx-15.,abs(y-ys)-15.));}float a2=max(seam(y-y1),seam(y-y2));c=mix(c,vec3(.004,.005,.008),a2);}}
c+=glow*(.014+.06*l)*exp(-(d-18.)/80.);}}
c+=vec3(1.,.04,.08)*al*.045*step(0.,d);c*=mix(1.,.62,smoothstep(.55,1.,length(u/VS)*1.4));
gl_FragColor=vec4(sqrt(min(c,vec3(4.))*.25)+(h(vec3(gl_FragCoord.xy,1.))-.5)*.008,1.);}
