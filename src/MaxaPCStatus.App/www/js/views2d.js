// Видовете, рисувани без шейдъри: Неон, Реактор, Око и пръстените на Космос. Сиянието е с по-широка бледа линия, защото сянката товари процесора.
import {rings,col} from './model.js';
const T=Math.PI*2,H=(h,l=65,a=1)=>`hsla(${h},100%,${l}%,${a})`;
const rnd=i=>{const x=Math.sin(i*127.1+11.7)*43758.5453;return x-Math.floor(x)};
const glow=(k,w,c1,c2,path)=>{k.beginPath();path();k.lineWidth=w*3.4;k.strokeStyle=c2;k.stroke();k.lineWidth=w;k.strokeStyle=c1;k.stroke()};
function sky(W,Hh,blobs,stars,base){const c=document.createElement('canvas');c.width=Math.ceil(W/2);c.height=Math.ceil(Hh/2);const b=c.getContext('2d');b.scale(.5,.5);b.fillStyle=base;b.fillRect(0,0,W,Hh);b.globalCompositeOperation='lighter';
 for(const [x,y,r,h,a] of blobs){const q=b.createRadialGradient(x,y,0,x,y,r);q.addColorStop(0,H(h,45,a));q.addColorStop(1,H(h,45,0));b.fillStyle=q;b.fillRect(0,0,W,Hh)}
 for(let i=0;i<stars;i++){b.fillStyle=`rgba(215,235,255,${rnd(i)*.85})`;b.beginPath();b.arc(rnd(i+.3)*W,rnd(i+.6)*Hh,.5+rnd(i+.8)**2*1.7,0,T);b.fill()}return c}
const cached=make=>{let c,key;return L=>{const n=L.W.toFixed()+'x'+L.H.toFixed();if(n!==key){c=make(L);key=n}return c}};

export const neon={still:true,draw(k,L){k.fillStyle='#050816';k.fillRect(0,0,L.W,L.H);rings.forEach((r,n)=>{const [x,y]=L.rings[n];k.fillStyle='#0c1430';k.strokeStyle=r.state==='broken'?col(r,60,.8):'#1c3160';k.lineWidth=1.5;k.beginPath();k.roundRect(x-154,y-166,308,350,16);k.fill();k.stroke();
 k.strokeStyle='#2a4a86';k.setLineDash([3,10]);k.lineWidth=1.5;k.beginPath();k.arc(x,y,122,0,T);k.stroke();k.setLineDash([]);k.lineCap='butt';
 k.lineWidth=19;k.strokeStyle='#182650';k.beginPath();if(r.brk<.02)k.arc(x,y,101,0,T);k.stroke();
 if(r.brk>.02){for(let i=0;i<6;i++){const a=i/6*T+.1,m=a+T/12,d=r.brk*(8+rnd(i)*17),z=(rnd(i+9)-.5)*.35*r.brk;glow(k,17,col(r,62),col(r,60,.13),()=>k.arc(x+Math.cos(m)*d,y+Math.sin(m)*d,101,a+z+.05*r.brk,a+z+T/6-.2*r.brk))}}
 else if(r.v>.4){k.lineCap='round';glow(k,17,col(r,60),col(r,60,.13),()=>k.arc(x,y,101,-T/4,-T/4+T*Math.min(.9999,r.v/100)));k.lineCap='butt'}})}};

const rSky=cached(L=>sky(L.W,L.H,[[L.W*.5,L.H*.2,L.W*.45,275,.3],[L.W*.05,L.H*.65,L.W*.4,190,.22],[L.W,L.H*.9,L.W*.4,320,.24]],260,'#03040f'));
export const reactor={draw(k,L,t){k.drawImage(rSky(L),0,0,L.W,L.H);const [X,Y]=L.hero,S=.88;
 for(const [d,c] of [[-14,'77,243,255'],[14,'180,77,255']]){glow(k,2,`rgba(${c},.75)`,`rgba(${c},.18)`,()=>k.ellipse(X,Y,296,64,d*Math.PI/180,0,T));for(let j=0;j<2;j++){const a=t*.45*(d<0?1:-1)+j*Math.PI,ca=Math.cos(d*Math.PI/180),sa=Math.sin(d*Math.PI/180),ex=Math.cos(a)*296,ey=Math.sin(a)*64,px=X+ex*ca-ey*sa,py=Y+ex*sa+ey*ca;k.fillStyle=`rgba(${c},.25)`;k.beginPath();k.arc(px,py,17,0,T);k.fill();k.fillStyle=`rgb(${c})`;k.beginPath();k.arc(px,py,8,0,T);k.fill()}}
 k.fillStyle='#060820';k.beginPath();k.arc(X,Y,172*S,0,T);k.fill();const pulse=.5+.5*Math.sin(t*1.8);
 for(let g=0;g<8;g++)glow(k,4,H(330-g*5,65),H(330-g*5,60,.12+.1*pulse),()=>{for(let i=g*9;i<g*9+9;i++){const a=i/72*T-T/4;k.moveTo(X+Math.cos(a)*150*S,Y+Math.sin(a)*150*S);k.lineTo(X+Math.cos(a)*170*S,Y+Math.sin(a)*170*S)}});
 let q=k.createRadialGradient(X,Y,0,X,Y,136*S);q.addColorStop(0,'#ff5fa8');q.addColorStop(.55,'#7a1c8e');q.addColorStop(1,'#1a0b40');k.fillStyle=q;k.beginPath();k.arc(X,Y,136*S,0,T);k.fill();
 rings.forEach((r,n)=>{const [x,y]=L.rings[n],l=x-152,u=y-166,w=304,h=350,c=28;const card=()=>{k.moveTo(l+c,u);k.lineTo(l+w,u);k.lineTo(l+w,u+h-c);k.lineTo(l+w-c,u+h);k.lineTo(l,u+h);k.lineTo(l,u+c);k.closePath()};
  q=k.createLinearGradient(l,u,l+60,u+h);q.addColorStop(0,'#141a48');q.addColorStop(1,'#070a20');k.fillStyle=q;k.beginPath();card();k.fill();q=k.createLinearGradient(l,u,l+w,u+h);q.addColorStop(0,col(r));q.addColorStop(.45,'#26306a');q.addColorStop(1,col(r));k.strokeStyle=q;k.lineWidth=2;k.beginPath();card();k.stroke();
  const tick=i=>{const a=i/40*T-T/4,d=r.brk*(rnd(i+n*50)-.35)*34,z=a+r.brk*(rnd(i+7)-.5)*.16;k.moveTo(x+Math.cos(z)*(91+d),y+Math.sin(z)*(91+d));k.lineTo(x+Math.cos(z)*(111+d),y+Math.sin(z)*(111+d))};const on=Math.round(r.v/100*40);
  k.lineCap='round';k.lineWidth=6;k.strokeStyle='#27306b';k.beginPath();for(let i=on;i<40;i++)tick(i);k.stroke();if(on)glow(k,6,col(r,66),col(r,60,.16),()=>{for(let i=0;i<on;i++)tick(i)});k.lineCap='butt';
  k.fillStyle='#0a0e2e';k.beginPath();k.arc(x,y,75,0,T);k.fill();k.strokeStyle=col(r,66,.9);k.lineWidth=2;for(let i=0;i<4;i++){const a=t*(r.brk>.5?.9:.3)+i*T/4;k.beginPath();k.arc(x,y,75,a,a+(i%2?.16:1.05));k.stroke()}
  if(r.unk<.5&&r.brk<.5){const a=r.v/100*T-T/4;k.fillStyle=col(r,66,.35);k.beginPath();k.arc(x+Math.cos(a)*75,y+Math.sin(a)*75,14,0,T);k.fill();k.fillStyle='#fff';k.beginPath();k.arc(x+Math.cos(a)*75,y+Math.sin(a)*75,7,0,T);k.fill()}})}};

const eSky=cached(L=>{const [X,Y]=L.hero;return sky(L.W,L.H,[[X,Y,620,285,.34],[X-440,Y-340,430,190,.22],[X+460,Y+400,480,325,.2],[X-400,Y+500,420,230,.24],...[...Array(40)].map((_,i)=>[rnd(i)*L.W,rnd(i+.4)*L.H,60+rnd(i+.7)*170,190+rnd(i+.2)*150,.05])],420,'#02030c')});
const hair=[...Array(300)].map((_,i)=>[rnd(i)*T,rnd(i+.21),rnd(i+.43),rnd(i+.77)]);
// Погледът и клепачът на Окото. Гледа по-често натоварените уреди и мига по-често при товар: на около 8 секунди в покой и под 2 при 100%.
// Дисковете не участват в мигането, защото техният процент е заето място, а не работа.
export const gaze={x:0,y:0,lid:0};let gX=0,gY=0,gT=-9,gAt=0,gNo=-1,bAt=0,bNext=0;
export const blinkEvery=()=>{const m=Math.max(...rings.map(r=>r.state==='broken'?100:r.id==='disk'||r.state==='unknown'?0:r.to));return 8-6.4*Math.min(1,Math.max(0,(m-40)/60))};
function look(L,t){if(t<=2.2){gaze.x=gaze.y=gaze.lid=0;gT=-9;return}
 if(gT<0||t<gT||t-gT>5){gX=gY=0;gNo=-1;gAt=t+1.5;bAt=-9;bNext=t+2.5}const dt=Math.min(.2,t-Math.max(gT,0));gT=t;
 if(t>=gAt){const w=rings.map((r,i)=>i===gNo?0:r.state==='broken'?3:r.state==='unknown'?.2:.4+(r.id==='disk'?0:(r.to/100)**2*2));w.push(gNo<0?0:.6);let q=Math.random()*w.reduce((a,b)=>a+b),i=0;while(i<6&&(q-=w[i])>=0)i++;
  if(i<6){const [x,y]=L.rings[i],a=Math.atan2(y-L.hero[1],x-L.hero[0]);gX=Math.cos(a);gY=Math.sin(a);gNo=i}else{gX=gY=0;gNo=-1}gAt=t+2.2+Math.random()*2.4}
 const k=1-Math.exp(-dt*9);gaze.x+=(gX-gaze.x)*k;gaze.y+=(gY-gaze.y)*k;
 bNext=Math.min(bNext,Math.max(t,bAt)+blinkEvery()*1.25);if(t>=bNext){bAt=t;bNext=t+(Math.random()<.15?.6:blinkEvery()*(.75+Math.random()*.5))}
 const b=t-bAt,u=b<.17?b/.17:b<.25?1:1-(b-.25)/.27;gaze.lid=u<=0?0:u*u*(3-2*u)}
// Два клепача, които се срещат малко под средата. Отворени съвпадат с кръга и не се виждат.
function lids(k,X,Y,c){const R=233,edge=(s,ry)=>{for(let i=0;i<=32;i++){const u=i/16-1;k.lineTo(X+s*u*R,Y-ry*Math.sqrt(Math.max(0,1-u*u)))}};
 for(const [up,ry] of [[-1,-R*(1-c*.84)],[1,R*(1-c*1.16)]]){k.beginPath();edge(1,ry);k.arc(X,Y,R,0,up>0?-Math.PI:Math.PI,up>0);k.closePath();const e=Y-ry,q=k.createLinearGradient(0,Y-up*R,0,e);q.addColorStop(0,'#1a0a34');q.addColorStop(.7,'#3a1560');q.addColorStop(1,'#6b2a8c');k.fillStyle=q;k.fill();
  if(up>0)for(const m of [.86,.7]){k.strokeStyle=H(300,70,.16*c);k.lineWidth=3;k.beginPath();edge(1,ry+(R-ry)*(1-m));k.stroke()}
  glow(k,up>0?4:2.5,H(320,76),H(320,60,.3),()=>edge(1,ry));
  if(up>0){k.strokeStyle=H(315,72,.9);k.lineWidth=3.2;k.beginPath();for(let i=1;i<20;i++){const u=i/10-1,x=X+u*R*.94,y=Y-ry*Math.sqrt(1-(u*.94)**2),l=26+16*(1-u*u);k.moveTo(x,y);k.quadraticCurveTo(x+u*7,y+l*.7,x+u*17,y+l*(1-.25*Math.abs(u)))}k.stroke()}}}
export const eye={draw(k,L,t){look(L,t);k.globalCompositeOperation='source-over';k.drawImage(eSky(L),0,0,L.W,L.H);const [X0,Y0]=L.hero,X=X0+gaze.x*30,Y=Y0+gaze.y*30,PX=X0+gaze.x*42,PY=Y0+gaze.y*42;k.globalCompositeOperation='lighter';rings.forEach((r,n)=>stream(k,r,...L.rings[n],X0,Y0,t));
 let q=k.createRadialGradient(X,Y,90,X,Y,330);q.addColorStop(0,H(325,55,.6));q.addColorStop(.45,H(285,45,.25));q.addColorStop(1,H(270,40,0));k.fillStyle=q;k.beginPath();k.arc(X,Y,330,0,T);k.fill();
 for(const f of hair){const a=f[0]+Math.sin(t*.3+f[1]*9)*.03,l=150+f[1]*50+Math.sin(t*1.3+f[2]*20)*5;k.strokeStyle=H(f[2]<.25?35:290+f[2]*55,58+f[3]*18,.6);k.lineWidth=1+f[3]*2.4;k.beginPath();for(let i=0;i<=5;i++){const u=i/5,d=116+(l-116)*u,e=a+Math.sin(u*5+f[3]*6+t*.6)*.045;k.lineTo(X+Math.cos(e)*d,Y+Math.sin(e)*d)}k.stroke()}
 k.globalCompositeOperation='source-over';q=k.createRadialGradient(PX,PY,40,PX,PY,126);q.addColorStop(0,'#090314');q.addColorStop(.86,'#0a0218');q.addColorStop(1,'rgba(10,2,24,0)');k.fillStyle=q;k.beginPath();k.arc(PX,PY,126,0,T);k.fill();if(gaze.lid>.01)lids(k,X0,Y0,gaze.lid);
 for(const [r,w,h,d,n] of [[208,2.5,325,.2,5],[222,1.4,190,-.14,9]])glow(k,w,H(h,70),H(h,60,.2),()=>{for(let i=0;i<n;i++){const a=t*d+i*T/n;k.moveTo(X0+Math.cos(a)*r,Y0+Math.sin(a)*r);k.arc(X0,Y0,r,a,a+T/n*.7)}});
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
