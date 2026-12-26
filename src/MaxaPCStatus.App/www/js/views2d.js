// Видовете, рисувани без шейдъри: Неон, Реактор, Око и пръстените на Космос. Сиянието е с по-широка бледа линия, защото сянката товари процесора.
import {rings,col} from './model.js';
const T=Math.PI*2,H=(h,l=65,a=1)=>`hsla(${h},100%,${l}%,${a})`;
const rnd=i=>{const x=Math.sin(i*127.1+11.7)*43758.5453;return x-Math.floor(x)};
const glow=(k,w,c1,c2,path)=>{k.beginPath();path();k.lineWidth=w*3.4;k.strokeStyle=c2;k.stroke();k.lineWidth=w;k.strokeStyle=c1;k.stroke()};
function sky({W,H:Hh,s=.5,d=1},blobs,stars,base){const z=Math.max(.5,Math.min(2,s*d));const c=document.createElement('canvas');c.width=Math.ceil(W*z);c.height=Math.ceil(Hh*z);const b=c.getContext('2d');b.scale(z,z);b.fillStyle=base;b.fillRect(0,0,W,Hh);b.globalCompositeOperation='lighter';
 for(const [x,y,r,h,a] of blobs){const q=b.createRadialGradient(x,y,0,x,y,r);q.addColorStop(0,H(h,45,a));q.addColorStop(1,H(h,45,0));b.fillStyle=q;b.fillRect(0,0,W,Hh)}
 for(let i=0;i<stars;i++){b.fillStyle=`rgba(215,235,255,${rnd(i)*.85})`;b.beginPath();b.arc(rnd(i+.3)*W,rnd(i+.6)*Hh,.5+rnd(i+.8)**2*1.7,0,T);b.fill()}return c}
const cached=make=>{let c,key;return L=>{const n=[L.W,L.H,L.s*L.d*100].map(Math.round).join();if(n!==key){c=make(L);key=n}return c}};

export const neon={still:true,draw(k,L){k.fillStyle='#050816';k.fillRect(0,0,L.W,L.H);rings.forEach((r,n)=>{const [x,y]=L.rings[n];k.fillStyle='#0c1430';k.strokeStyle=r.state==='broken'?col(r,60,.8):'#1c3160';k.lineWidth=1.5;k.beginPath();k.roundRect(x-154,y-166,308,350,16);k.fill();k.stroke();
 k.strokeStyle='#2a4a86';k.setLineDash([3,10]);k.lineWidth=1.5;k.beginPath();k.arc(x,y,122,0,T);k.stroke();k.setLineDash([]);k.lineCap='butt';
 k.lineWidth=19;k.strokeStyle='#182650';k.beginPath();if(r.brk<.02)k.arc(x,y,101,0,T);k.stroke();
 if(r.brk>.02){for(let i=0;i<6;i++){const a=i/6*T+.1,m=a+T/12,d=r.brk*(8+rnd(i)*17),z=(rnd(i+9)-.5)*.35*r.brk;glow(k,17,col(r,62),col(r,60,.13),()=>k.arc(x+Math.cos(m)*d,y+Math.sin(m)*d,101,a+z+.05*r.brk,a+z+T/6-.2*r.brk))}}
 else if(r.v>.4){k.lineCap='round';glow(k,17,col(r,60),col(r,60,.13),()=>k.arc(x,y,101,-T/4,-T/4+T*Math.min(.9999,r.v/100)));k.lineCap='butt'}})}};

const rSky=cached(L=>sky(L,[[L.W*.5,L.H*.2,L.W*.45,275,.3],[L.W*.05,L.H*.65,L.W*.4,190,.22],[L.W,L.H*.9,L.W*.4,320,.24]],260,'#03040f'));
// Движението в Реактора. Скоростта следва товара; ъгълът се натрупва, за да не прескача, когато товарът се смени.
// Хаосът е 0 в покой, около 0,6 при критичен уред и 1 при повреден: топчетата напускат орбитите си и се връщат.
// Процентът на дисковете е заето място, а не работа, затова не ускорява нищо.
export const spin={ph:[0,1,2,3,4,5,6],ch:[0,0,0,0,0,0,0],sp:[0,0,0,0,0,0,0],t:0};
function turn(t){const dt=t>spin.t?Math.min(.2,t-spin.t):0;spin.t=t;const load=rings.map(r=>r.state==='broken'?1:r.id==='disk'||r.state==='unknown'?0:r.v/100),aim=rings.map(r=>r.state==='broken'?1:r.state==='hot'?.6:0);load.push(Math.max(...load));aim.push(Math.max(...aim));
 for(let i=0;i<7;i++){const k=t<=2.2?1:1-Math.exp(-dt*2);spin.ch[i]+=(aim[i]-spin.ch[i])*k;spin.sp[i]=.35+load[i]**2*3+spin.ch[i]*.6;spin.ph[i]+=dt*spin.sp[i]}}
const wob=(i,t)=>(Math.sin(t*1.7+i*12.9)+Math.sin(t*3.1+i*4.1)*.6+Math.sin(t*5.7+i*7.7)*.35)/1.95;
// Мястото на топче i по наклонена елипса; при хаос се отклонява и от време на време излита навън.
function fly(X,Y,rx,ry,tilt,a,i,ch,t,min,far){a+=ch*wob(i,t)*1.1;const cs=Math.cos(tilt),sn=Math.sin(tilt),ex=Math.cos(a)*rx,ey=Math.sin(a)*ry;let x=ex*cs-ey*sn,y=ex*sn+ey*cs;if(ch>.02){const u=(t*(.22+rnd(i)*.2)+rnd(i+.4))%1,out=u>.55?Math.sin((u-.55)/.45*Math.PI):0,d=Math.hypot(x,y)||1,n=Math.max(min,d+ch*(wob(i+31,t*1.3)*26+out*far*(.5+rnd(i+.8)*.7))),q=wob(i+63,t)*ch*.5;x*=n/d;y*=n/d;const z=x*Math.cos(q)-y*Math.sin(q);y=x*Math.sin(q)+y*Math.cos(q);x=z}return [X+x,Y+y,ey>0]}
// Топче с опашка. Опашката се удължава със скоростта.
function ball(k,at,R,c,sp){const w=.05+sp*.035;for(let j=4;j>0;j--){const [x,y]=at(j*w);k.fillStyle=c(.34-j*.07);k.beginPath();k.arc(x,y,R*(1-j*.14),0,T);k.fill()}const [x,y]=at(0);k.fillStyle=c(.25);k.beginPath();k.arc(x,y,R*2.1,0,T);k.fill();k.fillStyle=c(1);k.beginPath();k.arc(x,y,R,0,T);k.fill();k.fillStyle='rgba(255,255,255,.85)';k.beginPath();k.arc(x-R*.2,y-R*.2,R*.42,0,T);k.fill()}
const ORB=[[296,64,-14,3,'77,243,255'],[296,64,14,3,'180,77,255'],[238,54,-42,3,'255,95,168'],[238,54,42,3,'95,176,255'],[182,46,90,2,'255,196,92']];
export const reactor={draw(k,L,t){turn(t);k.drawImage(rSky(L),0,0,L.W,L.H);const [X,Y]=L.hero,S=.88,HP=spin.ph[6],HC=spin.ch[6],HS=spin.sp[6];
 const front=[];ORB.forEach(([rx,ry,d,m,c],o)=>{const tl=(d+HC*wob(o+90,t)*9)*Math.PI/180;glow(k,2,`rgba(${c},.6)`,`rgba(${c},.14)`,()=>k.ellipse(X,Y,rx,ry,tl,0,T));
  for(let j=0;j<m;j++){const i=o*5+j+200,dir=o%2?-1:1,at=lag=>fly(X,Y,rx,ry,tl,dir*(HP*(1+o*.13)-lag*(1+HS*.3))+j*T/m+o,i,HC,t-lag*HC,150,120),go=()=>ball(k,at,o<2?8:6.5,a=>`rgba(${c},${a})`,HS);at(0)[2]?front.push(go):go()}});
 k.fillStyle='#060820';k.beginPath();k.arc(X,Y,172*S,0,T);k.fill();const pulse=.5+.5*Math.sin(HP*2.4);
 for(let g=0;g<8;g++)glow(k,4,H(330-g*5,65),H(330-g*5,60,.12+.1*pulse),()=>{for(let i=g*9;i<g*9+9;i++){const a=i/72*T-T/4+HP*.22,e=HC*wob(i+300,t*2)*13;k.moveTo(X+Math.cos(a)*150*S,Y+Math.sin(a)*150*S);k.lineTo(X+Math.cos(a)*(170*S+e),Y+Math.sin(a)*(170*S+e))}});
 let q=k.createRadialGradient(X,Y,0,X,Y,136*S);q.addColorStop(0,'#ff5fa8');q.addColorStop(.55,'#7a1c8e');q.addColorStop(1,'#1a0b40');k.fillStyle=q;k.beginPath();k.arc(X,Y,136*S,0,T);k.fill();for(const go of front)go();
 rings.forEach((r,n)=>{const [x,y]=L.rings[n],l=x-152,u=y-166,w=304,h=350,c=28;const card=()=>{k.moveTo(l+c,u);k.lineTo(l+w,u);k.lineTo(l+w,u+h-c);k.lineTo(l+w-c,u+h);k.lineTo(l,u+h);k.lineTo(l,u+c);k.closePath()};
  q=k.createLinearGradient(l,u,l+60,u+h);q.addColorStop(0,'#141a48');q.addColorStop(1,'#070a20');k.fillStyle=q;k.beginPath();card();k.fill();q=k.createLinearGradient(l,u,l+w,u+h);q.addColorStop(0,col(r));q.addColorStop(.45,'#26306a');q.addColorStop(1,col(r));k.strokeStyle=q;k.lineWidth=2;k.beginPath();card();k.stroke();
  const tick=i=>{const a=i/40*T-T/4,d=r.brk*(rnd(i+n*50)-.35)*34,z=a+r.brk*(rnd(i+7)-.5)*.16;k.moveTo(x+Math.cos(z)*(91+d),y+Math.sin(z)*(91+d));k.lineTo(x+Math.cos(z)*(111+d),y+Math.sin(z)*(111+d))};const on=Math.round(r.v/100*40);
  k.lineCap='round';k.lineWidth=6;k.strokeStyle='#27306b';k.beginPath();for(let i=on;i<40;i++)tick(i);k.stroke();if(on)glow(k,6,col(r,66),col(r,60,.16),()=>{for(let i=0;i<on;i++)tick(i)});k.lineCap='butt';
  k.fillStyle='#0a0e2e';k.beginPath();k.arc(x,y,75,0,T);k.fill();k.strokeStyle=col(r,66,.9);k.lineWidth=2;for(let i=0;i<4;i++){const a=spin.ph[n]*.9+i*T/4+spin.ch[n]*wob(n*4+i,t*1.4)*.8;k.beginPath();k.arc(x,y,75,a,a+(i%2?.16:1.05));k.stroke()}
  if(r.unk<.5&&r.brk<.5){const a=r.v/100*T-T/4;k.fillStyle=col(r,66,.35);k.beginPath();k.arc(x+Math.cos(a)*75,y+Math.sin(a)*75,14,0,T);k.fill();k.fillStyle='#fff';k.beginPath();k.arc(x+Math.cos(a)*75,y+Math.sin(a)*75,7,0,T);k.fill()}});
 // Топчетата на уредите са най-отгоре, за да може изхвръкналото да мине и над съседите.
 rings.forEach((r,n)=>{const [x,y]=L.rings[n],ch=spin.ch[n],sp=spin.sp[n],dim=1-r.unk*.55;for(let o=0;o<3;o++){const tl=o*Math.PI/3+ch*wob(n*3+o,t)*.3;k.strokeStyle=col(r,66,.2*dim);k.lineWidth=1.4;k.beginPath();k.ellipse(x,y,136,117,tl,0,T);k.stroke();
  for(let j=0;j<3;j++){const i=n*9+o*3+j,dir=o%2?-1:1;ball(k,lag=>fly(x,y,136,117,tl,dir*(spin.ph[n]*(1+o*.17)-lag*(1+sp*.3))+j*T/3+o*.7,i,ch,t-lag*ch,84,95),4.6+rnd(i)*2,a=>col(r,j?70:80,a*dim),sp)}}})}};

const eSky=cached(L=>{const [X,Y]=L.hero;return sky(L,[[X,Y,620,285,.34],[X-440,Y-340,430,190,.22],[X+460,Y+400,480,325,.2],[X-400,Y+500,420,230,.24],...[...Array(40)].map((_,i)=>[rnd(i)*L.W,rnd(i+.4)*L.H,60+rnd(i+.7)*170,190+rnd(i+.2)*150,.05])],420,'#02030c')});
const hair=[...Array(300)].map((_,i)=>[rnd(i)*T,rnd(i+.21),rnd(i+.43),rnd(i+.77)]);
// Погледът и клепачът на Окото. Гледа по-често натоварените уреди и мига по-често при товар: на около 8 секунди в покой и под 2 при 100%.
// Дисковете не участват в мигането, защото техният процент е заето място, а не работа.
export const gaze={x:0,y:0,lid:0,load:0};let gNow=-1,gX=0,gY=0,gT=-9,gAt=0,gNo=-1,bAt=0,bNext=0;
// 0 – спокоен, 1 – напълно натоварен.
const strain=()=>Math.min(1,Math.max(0,(Math.max(...rings.map(r=>r.state==='broken'?100:r.id==='disk'||r.state==='unknown'?0:r.to))-40)/60));
export const blinkEvery=()=>8-6.4*strain();
function look(L,t){if(t<=2.2){gaze.x=gaze.y=gaze.lid=0;gaze.load=strain();gT=-9;return}
 if(gT<0||t<gT||t-gT>5){gX=gY=0;gNo=-1;gAt=t+1.5;bAt=-9;bNext=t+2.5}const dt=Math.min(.2,t-Math.max(gT,0));gT=t;
 if(t>=gAt){const w=rings.map((r,i)=>i===gNo?0:r.state==='broken'?3:r.state==='unknown'?.2:.4+(r.id==='disk'?0:(r.to/100)**2*2));w.push(gNo<0?0:.6);let q=Math.random()*w.reduce((a,b)=>a+b),i=0;while(i<6&&(q-=w[i])>=0)i++;
  if(i<6){const [x,y]=L.rings[i],a=Math.atan2(y-L.hero[1],x-L.hero[0]);gX=Math.cos(a);gY=Math.sin(a);gNo=i}else{gX=gY=0;gNo=-1}gAt=t+2.2+Math.random()*2.4}
 const k=1-Math.exp(-dt*9);gaze.x+=(gX-gaze.x)*k;gaze.y+=(gY-gaze.y)*k;gaze.load+=(strain()-gaze.load)*(1-Math.exp(-dt*1.5));gNow=gNo;
 bNext=Math.min(bNext,Math.max(t,bAt)+blinkEvery()*1.25);if(t>=bNext){bAt=t;bNext=t+(Math.random()<.15?.6:blinkEvery()*(.75+Math.random()*.5))}
 const b=t-bAt,u=b<.17?b/.17:b<.25?1:1-(b-.25)/.27;gaze.lid=u<=0?0:u*u*(3-2*u)}
// Окото: бяло, ирис, зеница с надписа, клепачи и мигли. При товар зеницата се разширява, бялото се зачервява, а клепачите се отварят повече.
const EW=234,veins=[...Array(26)].map((_,i)=>[i%2?1:-1,rnd(i+2.1)*1.5-.75,.45+rnd(i+5.3)*.5,rnd(i+8.7)]);
const lid=(k,X,Y,h,from=-1,to=1)=>{for(let i=0;i<=40;i++){const u=from+(to-from)*i/40;k.lineTo(X+u*EW,Y-h*(1-u*u))}};
export const eye={draw(k,L,t){look(L,t);k.globalCompositeOperation='source-over';k.drawImage(eSky(L),0,0,L.W,L.H);const [X,Y]=L.hero,s=gaze.load,c=gaze.lid+(1-gaze.lid)*.13*(1-s),up=164-c*210,low=126-c*80,IX=X+gaze.x*46,IY=Y+gaze.y*24,PX=X+gaze.x*52,PY=Y+gaze.y*27,R=162,P=84+s*10+Math.sin(t*.9)*1.5;
 k.globalCompositeOperation='lighter';rings.forEach((r,n)=>stream(k,r,...L.rings[n],X,Y,t));
 let q=k.createRadialGradient(X,Y,90,X,Y,330);q.addColorStop(0,H(325,55,.5));q.addColorStop(.45,H(285,45,.25));q.addColorStop(1,H(270,40,0));k.fillStyle=q;k.beginPath();k.arc(X,Y,330,0,T);k.fill();k.globalCompositeOperation='source-over';
 const open=()=>{lid(k,X,Y,up);lid(k,X,Y,-low,1,-1);k.closePath()};
 if(up+low>1){k.save();k.beginPath();open();k.clip();
  q=k.createRadialGradient(X,Y,60,X,Y,EW);q.addColorStop(0,'#efe6ff');q.addColorStop(.62,'#c3b0ee');q.addColorStop(1,'#5a3590');k.fillStyle=q;k.fillRect(X-EW,Y-170,EW*2,310);
  if(s>.05){k.lineWidth=1.5;for(const [d,y,l,p] of veins){k.strokeStyle=`rgba(225,25,75,${(.25+p*.5)*s})`;k.beginPath();for(let i=0;i<=7;i++){const u=i/7;k.lineTo(X+d*(EW-u*l*95),Y+y*(26+u*62)+Math.sin(u*9+p*20)*5)}k.stroke()}}
  q=k.createRadialGradient(IX,IY,P*.8,IX,IY,R);q.addColorStop(0,'#2a0648');q.addColorStop(.45,'#8a1fb0');q.addColorStop(.82,'#5b1494');q.addColorStop(1,'#16042c');k.fillStyle=q;k.beginPath();k.arc(IX,IY,R,0,T);k.fill();
  k.globalCompositeOperation='lighter';for(const f of hair){const a=f[0]+Math.sin(t*.3+f[1]*9)*.02,l=P+(R-10-P)*(.45+f[1]*.55);k.strokeStyle=H(f[2]<.22?32:290+f[2]*55,52+f[3]*20,.55);k.lineWidth=.9+f[3]*1.8;k.beginPath();for(let i=0;i<=4;i++){const u=i/4,d=P-4+(l-P+4)*u,e=a+Math.sin(u*5+f[3]*6+t*.5)*.028;k.lineTo(IX+Math.cos(e)*d,IY+Math.sin(e)*d)}k.stroke()}
  if(gNow>=0){const r=rings[gNow],[x,y]=L.rings[gNow],a=Math.atan2(y-Y,x-X),f=Math.min(1,Math.hypot(gaze.x,gaze.y));k.lineCap='round';for(const [w,al] of [[13,.22],[4,.75]]){k.strokeStyle=col(r,70,al*f*(1-r.unk*.5));k.lineWidth=w;k.beginPath();k.arc(PX,PY,P+13,a-.55,a+.55);k.stroke()}k.lineCap='butt'}
  k.globalCompositeOperation='source-over';k.strokeStyle='rgba(18,3,38,.85)';k.lineWidth=9;k.beginPath();k.arc(IX,IY,R-3,0,T);k.stroke();
  q=k.createRadialGradient(PX,PY,P*.6,PX,PY,P+7);q.addColorStop(0,'#04010b');q.addColorStop(.88,'#080213');q.addColorStop(1,'rgba(8,2,19,0)');k.fillStyle=q;k.beginPath();k.arc(PX,PY,P+7,0,T);k.fill();
  for(const [x,y,a,b,al] of [[-62,-74,25,16,.92],[70,68,11,7,.45]]){k.fillStyle=`rgba(255,255,255,${al})`;k.beginPath();k.ellipse(IX+x,IY+y,a,b,-.6,0,T);k.fill()}
  k.lineWidth=46;for(let i=0;i<3;i++){k.strokeStyle='rgba(14,3,34,.2)';k.lineWidth=60-i*18;k.beginPath();lid(k,X,Y,up);k.stroke()}k.restore()}
 // Кожата около отвора: горният и долният клепач. Навън се губи в тъмното.
 k.beginPath();k.ellipse(X,Y,EW+4,212,0,-Math.PI,0);k.ellipse(X,Y,EW+4,178,0,0,Math.PI);k.closePath();if(up+low>1){k.moveTo(X-EW,Y);open()}
 q=k.createRadialGradient(X,Y-10,60,X,Y-10,222);q.addColorStop(0,'#7a35a0');q.addColorStop(.6,'#4c1d78');q.addColorStop(.86,'rgba(38,13,70,.9)');q.addColorStop(1,'rgba(20,6,44,0)');k.fillStyle=q;k.fill('evenodd');
 k.strokeStyle=H(300,72,.4);k.lineWidth=3;k.beginPath();lid(k,X,Y,Math.max(up+26,70+up*.45),-.9,.9);k.stroke();
 glow(k,2.2,H(322,74),H(320,60,.25),()=>lid(k,X,Y,-low));glow(k,4.5,H(320,78),H(320,60,.35),()=>lid(k,X,Y,up));
 k.lineCap='round';k.strokeStyle=H(312,76,.95);k.lineWidth=3.4;k.beginPath();for(let i=0;i<21;i++){const u=(i/20-.5)*1.86,x=X+u*EW,y=Y-up*(1-u*u),l=(30+14*(1-u*u))*(1-1.75*gaze.lid);k.moveTo(x,y);k.quadraticCurveTo(x+u*10,y-l*.55,x+u*34,y-l)}k.stroke();
 k.strokeStyle=H(312,70,.6);k.lineWidth=2;k.beginPath();for(let i=0;i<15;i++){const u=(i/14-.5)*1.6,x=X+u*EW,y=Y+low*(1-u*u);k.moveTo(x,y);k.quadraticCurveTo(x+u*4,y+7,x+u*14,y+15)}k.stroke();k.lineCap='butt';
 rings.forEach((r,n)=>orb(k,r,...L.rings[n],n,t))}};
function stream(k,r,x,y,X,Y,t){const D=x<X?1:-1,x0=x+D*100,a=Math.atan2(y-Y,x-X),x1=X+Math.cos(a)*200,y1=Y+Math.sin(a)*200,N=Math.abs(y-Y)<50,cx=x0+D*(N?15:90),dd=N?212:290,dx=X+Math.cos(a)*dd,dy=Y+Math.sin(a)*dd;
 const pt=(u,j)=>{const m=1-u,w=(N?.8:1)*Math.sin(u*Math.PI)*Math.sin(u*9+t*1.6+j*1.7)*(5+j*2.2);return [m*m*m*x0+3*m*m*u*cx+3*m*u*u*dx+u*u*u*x1,m*m*m*y+3*m*m*u*y+3*m*u*u*dy+u*u*u*y1+w]};const dim=1-r.unk*.6;
 for(let j=0;j<5;j++){k.strokeStyle=col(r,66,(.28+(j===0)*.5)*dim);k.lineWidth=j===0?2.6:1.1;k.beginPath();for(let i=0;i<=24;i++){const u=i/24,p=pt(u,j);(r.brk>.3&&u>.38&&u<.62)||i===0?k.moveTo(...p):k.lineTo(...p)}k.stroke()}
 if(r.unk<.5)for(let i=0;i<9;i++){const u=(i/9+t*.09)%1;if(r.brk>.3&&u>.36)continue;const p=pt(u,i%4);k.fillStyle=col(r,65,.35);k.beginPath();k.arc(...p,7,0,T);k.fill();k.fillStyle='#fff';k.beginPath();k.arc(...p,2.6,0,T);k.fill()}}
function orb(k,r,x,y,n,t){const R=88;let q=k.createRadialGradient(x,y,R*.7,x,y,R*1.75);q.addColorStop(0,col(r,55,.4));q.addColorStop(1,col(r,55,0));k.fillStyle=q;k.beginPath();k.arc(x,y,R*1.75,0,T);k.fill();
 k.save();k.beginPath();k.arc(x,y,R,0,T);k.clip();q=k.createRadialGradient(x,y-20,5,x,y,R);q.addColorStop(0,'#101842');q.addColorStop(1,'#04061a');k.fillStyle=q;k.fillRect(x-R,y-R,2*R,2*R);
 if(r.brk<.5){if(r.v>.3){const ly=y+R-2*R*r.v/100;for(const [o,al,am] of [[1.8,.4,7],[0,.95,5]]){q=k.createLinearGradient(0,ly,0,y+R);q.addColorStop(0,col(r,62,al));q.addColorStop(1,col(r,26,al));k.fillStyle=q;k.beginPath();k.moveTo(x-R,y+R);for(let i=-R;i<=R;i+=8)k.lineTo(x+i,ly-o*3+Math.sin(i*.045+t*1.8+o)*am);k.lineTo(x+R,y+R);k.fill()}
  k.strokeStyle='rgba(255,255,255,.6)';k.lineWidth=1.2;for(let i=0;i<9;i++){const b=rnd(i+n*20),by=y+R-((rnd(i+.5+n)+t*.08*(1+b))%1)*2*R*r.v/100;k.beginPath();k.arc(x-R*.7+rnd(i+n*9+.2)*R*1.4,by,1.5+b*4,0,T);k.stroke()}}}
 else{q=k.createRadialGradient(x,y,0,x,y,R);q.addColorStop(0,col(r,40,.75));q.addColorStop(1,col(r,20,.15));k.fillStyle=q;k.fillRect(x-R,y-R,2*R,2*R);for(const [a,s] of [[.5,1],[2.4,3],[3.9,5],[5.5,8]])glow(k,2.4,'#ffd0de',col(r,60,.4),()=>{for(let i=0;i<7;i++){const d=R-i*9,e=a+Math.sin(s*7+i*2.3)*.13;k.lineTo(x+Math.cos(e)*d,y+Math.sin(e)*d)}})}
 q=k.createLinearGradient(0,y-R,0,y-R*.2);q.addColorStop(0,'rgba(255,255,255,.4)');q.addColorStop(1,'rgba(255,255,255,0)');k.fillStyle=q;k.beginPath();k.ellipse(x,y-R*.58,R*.62,R*.32,0,0,T);k.fill();k.restore();
 if(r.brk>.02)glow(k,3,col(r,72),col(r,60,.25),()=>{for(let i=0;i<7;i++){const a=i/7*T,m=a+T/14,d=r.brk*(4+rnd(i+3)*13);k.moveTo(x+Math.cos(m)*d+Math.cos(a+.07)*R,y+Math.sin(m)*d+Math.sin(a+.07)*R);k.arc(x+Math.cos(m)*d,y+Math.sin(m)*d,R,a+.07,a+T/7-.09)}});
 else glow(k,2.6,col(r,72),col(r,60,.25),()=>k.arc(x,y,R,0,T));
 k.lineWidth=3;k.strokeStyle=col(r,65,.75);for(let i=0;i<3;i++){const a=t*.35*(n%2?-1:1)+i*T/3;k.beginPath();k.arc(x,y,R+(r.brk>.5?20:11),a,a+1.25);k.stroke()}}

// Пръстените и прашинките на Космос – над шейдъра с черната дупка и планетите.
export const cosmosRings={draw(k,L,t){k.clearRect(0,0,L.W,L.H);const [X,Y]=L.hero;rings.forEach((r,n)=>{const [x,y]=L.rings[n];
 for(let i=0;i<34;i++){const u=(i/34+t*.05)%1,a0=Math.atan2(y-Y,x-X),D=Math.hypot(x-X,y-Y)-100,d=D*(1-u)+200*u;if(d<205||r.unk>.5)continue;const a=a0+u*u*1.1,j=Math.sin(i*41.7)*9*(1-u*.5);k.fillStyle=col(r,72,.75*Math.sin(Math.PI*Math.min(1,u*1.05)));k.beginPath();k.arc(X+Math.cos(a)*d+j,Y+Math.sin(a)*d+j*.7,(1.7+r.brk*.9)*(.5+Math.abs(Math.sin(i*9.1))),0,T);k.fill()}
 k.save();k.beginPath();k.rect(0,0,L.W,L.H);k.arc(x,y,79,0,T,true);k.clip();band(k,r,x,y,x<X?-.3:.3,false);k.restore();band(k,r,x,y,x<X?-.3:.3,true)})}};
function band(k,r,x,y,tl,front){const c=Math.cos(tl),s=Math.sin(tl);const seg=(lit,rx)=>{for(let i=0;i<60;i++){const a=i/60*T+T/4;if((Math.sin(a)>=0)!==front||(i/60<r.v/100)!==lit||(r.brk>.4&&(i*7)%5<2))continue;for(const [e,mv] of [[a,1],[a+.075,0]]){const px=Math.cos(e)*rx,py=Math.sin(e)*rx*.3,m=r.brk*Math.sin(i*12.9)*13;const A=[x+px*c-py*s,y+px*s+py*c+m];mv?k.moveTo(...A):k.lineTo(...A)}}};
 for(const [rx,w] of [[122,6],[134,2]]){k.strokeStyle='rgba(150,170,240,.3)';k.lineWidth=w;k.beginPath();seg(false,rx);k.stroke();glow(k,w,col(r,72),col(r,62,.2),()=>seg(true,rx))}}
