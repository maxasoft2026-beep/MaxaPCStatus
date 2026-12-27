precision highp float;uniform float t,sc,MX;uniform vec4 TU,TV;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return id<0.5?uC[0]:id<1.5?uC[1]:id<2.5?uC[2]:id<3.5?uC[3]:id<4.5?uC[4]:uC[5];}
float load(float id){return id<0.5?uL[0].x:id<1.5?uL[1].x:id<2.5?uL[2].x:id<3.5?uL[3].x:id<4.5?uL[4].x:uL[5].x;}
float brk(float id){return id<0.5?uL[0].y:id<1.5?uL[1].y:id<2.5?uL[2].y:id<3.5?uL[3].y:id<4.5?uL[4].y:uL[5].y;}
float unk(float id){return id<0.5?uL[0].z:id<1.5?uL[1].z:id<2.5?uL[2].z:id<3.5?uL[3].z:id<4.5?uL[4].z:uL[5].z;}
#define PI 3.14159265
float h(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z);}
float fb(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n(p);p=p*2.03+7.1;a*=.5;}return s;}
// „Кораб“: прозорец, през който звездите се източват според натоварването, и метално табло около него.
float oct(vec2 w,vec2 b,float ch){vec2 q=abs(w);return max(max(q.x-b.x,q.y-b.y),(q.x+q.y-b.x-b.y+ch)*.7071);}
float seam(float d){d=abs(d);return smoothstep(2.6,1.,d);}
float lip(float d){return smoothstep(1.2,0.,abs(d-3.));}
float rivet(vec2 v){float d=length(v);return smoothstep(5.,4.,d)*(.6+.9*smoothstep(4.5,0.,length(v-vec2(-1.3,1.6))));}
vec3 space(vec2 p,float l,float bad){float r=length(p)+.001,a=atan(p.y,p.x)/(2.*PI)+.5;vec3 tint=mix(vec3(.30,.55,1.),vec3(1.,.10,.12),bad);
float neb=n(vec3(p*.006,3.+t*.02))*n(vec3(p*.013+4.,t*.03));vec3 c=mix(vec3(.004,.007,.022),vec3(.03,.003,.008),bad)+tint*neb*neb*.30;c+=tint*(.02+.16*l)*exp(-r/(34.+60.*l));c+=mix(vec3(.8,.9,1.),vec3(1.,.6,.5),bad)*l*.5*exp(-r/16.);
for(int i=0;i<4;i++){float k=float(i),N=38.+k*27.,g=(a+k*.137)*N,id=floor(g),rn=h(vec3(id,k*7.+1.,2.)),rho=mix(34.,250.,h(vec3(id,k*3.,9.))),x=rho/r*.34+TU.x*(.55+.3*rn)+rn*13.,f=fract(x),ce=h(vec3(id,floor(x),k+5.));
float side=abs(fract(g)-.5-(rn-.5)*.5)*r*2.*PI/N,wd=.7+1.1*smoothstep(20.,260.,r),mn=rho*.34/(r*r)*2.4*wd,len=max(mn,l*.62);float on=step(.35,ce)*smoothstep(wd+.8,wd-.3,side)*smoothstep(0.,mn*.4+.002,f)*smoothstep(len,len*.25,f)*smoothstep(10.,60.,r);
vec3 sc=mix(vec3(1.),mix(vec3(.45,.70,1.),vec3(1.,.80,.50),step(.72,rn)),.65*step(.35,rn));sc=mix(sc,vec3(1.,.42,.42),bad*.8);c+=sc*on*(.5+1.7*ce)*(1.-.35*l)*(.45+.55*smoothstep(20.,200.,r));}
return c;}
vec3 metal(vec2 u){float g=n(vec3(u.x*.012,u.y*.9,1.))*.5+n(vec3(u.x*.05,u.y*2.1,4.))*.5,w=n(vec3(u*.011,8.));return vec3(.095,.114,.150)*(.72+.35*g)*(.75+.5*w);}
void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5;bool wide=VS.x>VS.y*1.12;float l=TV.w,bad=max(max(max(brk(0.),brk(1.)),max(brk(2.),brk(3.))),max(brk(4.),brk(5.))),al=bad*(.55+.45*sin(t*4.));
vec2 C=wide?H+vec2(10.,5.):H+vec2(0.,73.),B=wide?vec2(262.,156.):vec2(420.,168.),w=u-C;float ch=wide?74.:86.,d=oct(w,B,ch);vec3 glow=mix(vec3(.25,.50,1.),vec3(1.,.10,.12),bad);vec3 c;
if(d<0.){vec2 v=w-TU.zw;c=space(v,l,bad);float gl=smoothstep(26.,0.,abs(w.x*.8+w.y-B.x*.35))+.6*smoothstep(8.,0.,abs(w.x*.8+w.y-B.x*.35-52.));c+=vec3(.5,.65,.9)*gl*.012;c*=.35+.65*smoothstep(0.,-22.,d);
// Двете подпори пред стъклото.
float bx=B.x*.52,q=abs(abs(w.x)-bx-w.y*.13);float m=smoothstep(8.6,7.6,q);vec3 st=metal(u.yx)*(2.4-1.6*smoothstep(0.,8.,q))+glow*.05;c=mix(c*(1.-.45*smoothstep(15.,8.,q)),st,m);}
else{c=metal(u);
// Рамката: скосен метал с нитове.
if(d<20.){float e=smoothstep(0.,3.,d)*smoothstep(20.,17.,d),li=dot(normalize(w/B),vec2(-.45,.89));c=metal(u)*(1.9+.9*li*(d<7.?-1.:1.))*(.5+.5*e)+glow*(.03+.10*l)*smoothstep(9.,0.,d);
vec2 s2=vec2(mod(w.x+27.,54.)-27.,0.),q=abs(w);bool top=q.y-B.y>q.x-B.x&&q.x<B.x-ch+20.,sd=!top&&q.y<B.y-ch+20.;vec2 rv=top?vec2(s2.x,q.y-B.y-12.):sd?vec2(q.x-B.x-12.,mod(w.y+27.,54.)-27.):vec2(99.);c+=vec3(.20,.24,.31)*rivet(rv);}
else{c*=1.-.55*smoothstep(12.,0.,d-20.);
// Табло от плочи: колоните са между уредите.
float cx=wide?H.x+800.:H.x,sy=wide?H.y-172.:H.y-600.,x0=wide?H.x+306.:-9999.,yt=wide?9999.:H.y-262.;float sx=min(abs(u.x-cx-164.7),abs(u.x-cx+164.7));
if(u.x>x0&&u.y<yt){float yb=wide?H.y-560.:H.y-908.;if(u.y>yb){float a=max(seam(sx),seam(u.y-sy));c=mix(c,vec3(.004,.005,.008),a);c+=vec3(.05,.06,.08)*max(lip(sx),lip(u.y-sy))*(1.-a);vec2 r1=vec2(sx-15.,abs(u.y-sy)-15.);c+=vec3(.16,.19,.25)*rivet(r1);}
float a2=max(wide?seam(u.x-x0):0.,max(seam(u.y-yb),wide?0.:seam(u.y-yt+4.)));c=mix(c,vec3(.004,.005,.008),a2);}
c+=glow*(.012+.05*l)*exp(-(d-20.)/70.);}}
c+=vec3(1.,.04,.08)*al*.045*step(0.,d);c*=mix(1.,.62,smoothstep(.55,1.,length(u/VS)*1.4));
gl_FragColor=vec4(sqrt(min(c,vec3(4.))*.25)+(h(vec3(gl_FragCoord.xy,1.))-.5)*.008,1.);}
