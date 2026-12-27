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
// Процентът на дисковете е заето място, а не работа, затова при тях скоростта идва от четенето и писането (r.act).
// При уредите ненатовареното едва се движи, а напълно натовареното прави почти оборот в секунда.
export const spin={ph:[0,1,2,3,4,5,6],ch:[0,0,0,0,0,0,0],sp:[0,0,0,0,0,0,0],glow:0,t:0,pl:[0,0,0,0,0,0],at:[0,0]};
export function turn(t){const dt=t>spin.t?Math.min(.2,t-spin.t):0;spin.t=t;const load=rings.map(r=>r.state==='broken'?1:r.id==='disk'||r.state==='unknown'?0:r.v/100),aim=rings.map(r=>r.state==='broken'?1:r.state==='hot'?.6:0);load.push(Math.max(...load));aim.push(Math.max(...aim));
 // Разгарянето на черната дупка: бавно, за да не трепти при кратки скокове.
 spin.glow+=(load[6]-spin.glow)*(t<=2.2?1:1-Math.exp(-dt*.8));
 for(let i=0;i<7;i++){const k=t<=2.2?1:1-Math.exp(-dt*2);spin.ch[i]+=(aim[i]-spin.ch[i])*k;spin.sp[i]=i<6?.04+(rings[i].id==='disk'&&rings[i].state!=='broken'?rings[i].act??0:load[i])**2*5+spin.ch[i]*.6:.35+load[i]**2*3+spin.ch[i]*.6;spin.ph[i]+=dt*spin.sp[i]}
 // Планетата на Портала: въртене, преобръщане в две посоки, хаос и отместване.
 const c=spin.ch[6],p=spin.pl;p[0]=(p[0]+dt*spin.sp[6]*.7*(1+c*.6))%(T*5);p[1]=c*wob(400,t*1.3)*1.3;p[2]=c*wob(401,t*1.5)*1.3;p[3]=c;p[4]=c*wob(402,t*2.2)*13;p[5]=c*wob(403,t*2.5)*11}
const wob=(i,t)=>(Math.sin(t*1.7+i*12.9)+Math.sin(t*3.1+i*4.1)*.6+Math.sin(t*5.7+i*7.7)*.35)/1.95;
// Мястото на топче i по наклонена елипса; при хаос се отклонява и от време на време излита навън.
function fly(X,Y,rx,ry,tilt,a,i,ch,t,min,far){a+=ch*wob(i,t)*1.1;const cs=Math.cos(tilt),sn=Math.sin(tilt),ex=Math.cos(a)*rx,ey=Math.sin(a)*ry;let x=ex*cs-ey*sn,y=ex*sn+ey*cs;if(ch>.02){const u=(t*(.22+rnd(i)*.2)+rnd(i+.4))%1,out=u>.55?Math.sin((u-.55)/.45*Math.PI):0,d=Math.hypot(x,y)||1,n=Math.max(min,d+ch*(wob(i+31,t*1.3)*26+out*far*(.5+rnd(i+.8)*.7))),q=wob(i+63,t)*ch*.5;x*=n/d;y*=n/d;const z=x*Math.cos(q)-y*Math.sin(q);y=x*Math.sin(q)+y*Math.cos(q);x=z}return [X+x,Y+y,ey>0]}
// Топче с опашка. Опашката се удължава със скоростта.
function ball(k,at,R,c,sp){const w=.05+sp*.035;for(let j=4;j>0;j--){const [x,y]=at(j*w);k.fillStyle=c(.34-j*.07);k.beginPath();k.arc(x,y,R*(1-j*.14),0,T);k.fill()}const [x,y]=at(0);k.fillStyle=c(.25);k.beginPath();k.arc(x,y,R*2.1,0,T);k.fill();k.fillStyle=c(1);k.beginPath();k.arc(x,y,R,0,T);k.fill();k.fillStyle='rgba(255,255,255,.85)';k.beginPath();k.arc(x-R*.2,y-R*.2,R*.42,0,T);k.fill()}
const ORB=[[296,64,-14,3,'cpu'],[296,64,14,3,'gpu'],[238,54,-42,3,'mem'],[238,54,42,3,'net'],[182,46,90,2,'disk']];
export const reactor={draw(k,L,t){turn(t);k.drawImage(rSky(L),0,0,L.W,L.H);const [X,Y]=L.hero,S=.88,HP=spin.ph[6],HC=spin.ch[6];
 const front=[];ORB.forEach(([rx,ry,d,m,id],o)=>{const n=rings.findIndex(r=>r.id===id),r=rings[n],ph=spin.ph[n],ch=spin.ch[n],sp=spin.sp[n];const tl=(d+HC*wob(o+90,t)*9)*Math.PI/180;glow(k,2,col(r,66,.6),col(r,60,.14),()=>k.ellipse(X,Y,rx,ry,tl,0,T));
  for(let j=0;j<m;j++){const i=o*5+j+200,dir=o%2?-1:1,at=lag=>fly(X,Y,rx,ry,tl,dir*(ph*(1+o*.13)-lag*(.3+sp*.4))+j*T/m+o,i,ch,t-lag*ch,150,120),go=()=>ball(k,at,o<2?8:6.5,a=>col(r,70,a),sp);at(0)[2]?front.push(go):go()}});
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
  for(let j=0;j<3;j++){const i=n*9+o*3+j,dir=o%2?-1:1;ball(k,lag=>fly(x,y,136,117,tl,dir*(spin.ph[n]*(1+o*.17)-lag*(.3+sp*.4))+j*T/3+o*.7,i,ch,t-lag*ch,84,95),4.6+rnd(i)*2,a=>col(r,j?70:80,a*dim),sp)}}})}};

const eSky=cached(L=>{const [X,Y]=L.hero;return sky(L,[[X,Y,620,285,.34],[X-440,Y-340,430,190,.22],[X+460,Y+400,480,325,.2],[X-400,Y+500,420,230,.24],...[...Array(40)].map((_,i)=>[rnd(i)*L.W,rnd(i+.4)*L.H,60+rnd(i+.7)*170,190+rnd(i+.2)*150,.05])],420,'#02030c')});
const hair=[...Array(300)].map((_,i)=>[rnd(i)*T,rnd(i+.21),rnd(i+.43),rnd(i+.77)]);
// Погледът и клепачът на Окото. Гледа по-често натоварените уреди и мига по-често при товар: на около 8 секунди в покой и под 2 при 100%.
// Дисковете не участват в мигането, защото техният процент е заето място, а не работа.
export const gaze={x:0,y:0,lid:0,load:0};let gNow=-1,gX=0,gY=0,gT=-9,gAt=0,gNo=-1,bAt=0,bNext=0,since=0,flashAt=-9;
// 0 – спокоен, 1 – напълно натоварен.
const strain=()=>Math.min(1,Math.max(0,(Math.max(...rings.map(r=>r.state==='broken'?100:r.id==='disk'||r.state==='unknown'?0:r.to))-40)/60));
export const blinkEvery=()=>8-6.4*strain();
function look(L,t){if(t<=2.2){gaze.x=gaze.y=gaze.lid=0;gaze.load=strain();gT=-9;return}
 if(gT<0||t<gT||t-gT>5){gX=gY=0;gNo=-1;gAt=t+1.5;bAt=flashAt=-9;since=0;bNext=t+2.5}const dt=Math.min(.2,t-Math.max(gT,0));gT=t;
 if(t>=gAt){const w=rings.map((r,i)=>i===gNo?0:r.state==='broken'?3:r.state==='unknown'?.2:.4+(r.id==='disk'?0:(r.to/100)**2*2));w.push(gNo<0?0:.12*since);let q=Math.random()*w.reduce((a,b)=>a+b),i=0;while(i<6&&(q-=w[i])>=0)i++;
  if(i<6){const [x,y]=L.rings[i],a=Math.atan2(y-L.hero[1],x-L.hero[0]);gX=Math.cos(a);gY=Math.sin(a);gNo=i;since++}else{gX=gY=0;gNo=-1;since=0;flashAt=t+.28;bNext=Math.max(bNext,t+1.3)}gAt=t+(gNo<0?1.3+Math.random()*.6:2.6+Math.random()*2.2)}
 const k=1-Math.exp(-dt*15);gaze.x+=(gX-gaze.x)*k;gaze.y+=(gY-gaze.y)*k;gaze.load+=(strain()-gaze.load)*(1-Math.exp(-dt*1.5));gNow=gNo;
 bNext=Math.min(bNext,Math.max(t,bAt)+blinkEvery()*1.25);if(t>=bNext){bAt=t;bNext=t+(Math.random()<.15?.6:blinkEvery()*(.75+Math.random()*.5))}
 const b=t-bAt,u=b<.17?b/.17:b<.25?1:1-(b-.25)/.27;gaze.lid=u<=0?0:u*u*(3-2*u)}
// Окото: бяло, ирис, зеница, клепачи и мигли. При товар зеницата се разширява, бялото се зачервява, а клепачите се отварят повече.
const EW=234,RB=EW*1.08;
// Капилярите лежат върху очната ябълка: s е разстоянието от средата по повърхността ѝ, y – височината. Всеки се разклонява и изтънява до нищо.
const veins=(()=>{const out=[];let q=1;const r=()=>rnd(q+=1.37),grow=(d,s,y,h,len,w,deep)=>{const n=deep?7:14,v=[];for(let i=0;i<=n;i++){const u=i/n;v.push([s,y,w*(1-u)**.85]);if(deep<2&&i>1&&i<n-1&&r()<(deep?.3:.42))grow(d,s,y,h+(r()<.5?-1:1)*(.45+r()*.5),len*(1-u)*(.35+r()*.35),w*(1-u)*.7,deep+1);h=h*.9+(r()-.5)*.85;s-=Math.cos(h)*len/n;y+=Math.sin(h)*len/n}out.push([d,v,deep])};
 for(let i=0;i<40;i++){const y=(r()-.5)*165;grow(i%2?1:-1,RB*1.5,y,y/75*.42,115+r()*155,1.8+r()*2,0)}return out})();
const lid=(k,X,Y,h,from=-1,to=1)=>{for(let i=0;i<=40;i++){const u=from+(to-from)*i/40;k.lineTo(X+u*EW,Y-h*(1-u*u))}};
const near=(L,n)=>L.rings[n].map((v,i)=>v+pull.at[n][i]);
export const eye={draw(k,L,t){look(L,t);k.globalCompositeOperation='source-over';k.drawImage(eSky(L),0,0,L.W,L.H);const [X,Y]=L.hero,s=gaze.load,c=gaze.lid+(1-gaze.lid)*.13*(1-s),open_=1-gaze.lid,up=164-c*210-gaze.y*24*open_,low=126-c*80+gaze.y*20*open_,IX=X+gaze.x*92,IY=Y+gaze.y*58,PX=X+gaze.x*104,PY=Y+gaze.y*66,R=134,far=Math.min(1,Math.hypot(gaze.x,gaze.y)),P=43+s*17+Math.sin(t*.9)*1.5;
 k.globalCompositeOperation='lighter';rings.forEach((r,n)=>{for(let i=n===gNow&&far>.5?3:1;i--;)stream(k,r,...near(L,n),X,Y,t)});
 let q=k.createRadialGradient(X,Y,90,X,Y,330);q.addColorStop(0,H(325,55,.5));q.addColorStop(.45,H(285,45,.25));q.addColorStop(1,H(270,40,0));k.fillStyle=q;k.beginPath();k.arc(X,Y,330,0,T);k.fill();k.globalCompositeOperation='source-over';
 const open=()=>{lid(k,X,Y,up);lid(k,X,Y,-low,1,-1);k.closePath()};
 if(up+low>1){k.save();k.beginPath();open();k.clip();
  q=k.createRadialGradient(X,Y,60,X,Y,EW);q.addColorStop(0,'#efe6ff');q.addColorStop(.62,'#c3b0ee');q.addColorStop(1,'#5a3590');k.fillStyle=q;k.fillRect(X-EW,Y-170,EW*2,310);
  // Кървясало: зачервено към ъглите и разклонени жилки. Вижда се и в покой, а при товар се засилва.
  for(const d of [-1,1]){q=k.createRadialGradient(X+d*EW,Y,8,X+d*EW,Y,150);q.addColorStop(0,`rgba(215,20,50,${.5+s*.35})`);q.addColorStop(.5,`rgba(225,40,75,${.2+s*.25})`);q.addColorStop(1,'rgba(225,40,75,0)');k.fillStyle=q;k.fillRect(X-EW,Y-170,EW*2,310)}
  const yaw=Math.asin(gaze.x*92/RB),thick=1+s*.45;
  for(const deep of [2,1,0]){k.fillStyle=`rgba(${deep?208:190},${deep?28:12},${deep?62:44},${(.68-deep*.1)*(.88+s*.4)})`;k.beginPath();
   for(const [d,v,g] of veins){if(g!==deep)continue;const L_=[],R_=[];let ox,oy;for(const [a,y,w] of v){const e=Math.max(-1.5,Math.min(1.5,d*a/RB+yaw)),c=Math.cos(e),x=X+RB*Math.sin(e),z=Y+y+gaze.y*58*c;if(ox!=null){const l=Math.hypot(x-ox,z-oy)||1,m=w*thick*(.45+.55*c)/2,nx=-(z-oy)/l*m,ny=(x-ox)/l*m;L_.push(x+nx,z+ny);R_.push(x-nx,z-ny)}ox=x;oy=z}
    k.moveTo(L_[0],L_[1]);for(let i=2;i<L_.length;i+=2)k.lineTo(L_[i],L_[i+1]);for(let i=R_.length-2;i>=0;i-=2)k.lineTo(R_[i],R_[i+1]);k.closePath()}k.fill()}
  // Погледнато настрани, кръглото се вижда като елипса, сплескана по посока на погледа.
  const turnTo=Math.atan2(gaze.y,gaze.x);k.save();k.translate(IX,IY);k.rotate(turnTo);k.scale(1-.2*far,1);k.rotate(-turnTo);k.translate(-IX,-IY);
  q=k.createRadialGradient(IX,IY,P*.8,IX,IY,R);q.addColorStop(0,'#2a0648');q.addColorStop(.45,'#8a1fb0');q.addColorStop(.82,'#5b1494');q.addColorStop(1,'#16042c');k.fillStyle=q;k.beginPath();k.arc(IX,IY,R,0,T);k.fill();
  k.globalCompositeOperation='lighter';for(const f of hair){const a=f[0]+Math.sin(t*.3+f[1]*9)*.02,l=P+(R-10-P)*(.45+f[1]*.55);k.strokeStyle=H(f[2]<.22?32:290+f[2]*55,52+f[3]*20,.55);k.lineWidth=.9+f[3]*1.8;k.beginPath();for(let i=0;i<=4;i++){const u=i/4,d=P-4+(l-P+4)*u,e=a+Math.sin(u*5+f[3]*6+t*.5)*.028;k.lineTo(IX+Math.cos(e)*d,IY+Math.sin(e)*d)}k.stroke()}
  if(gNow>=0){const r=rings[gNow],[x,y]=L.rings[gNow],a=Math.atan2(y-Y,x-X),f=far;k.lineCap='round';for(const [w,al] of [[13,.22],[4,.75]]){k.strokeStyle=col(r,70,al*f*(1-r.unk*.5));k.lineWidth=w;k.beginPath();k.arc(PX,PY,P+13,a-.55,a+.55);k.stroke()}k.lineCap='butt'}
  k.globalCompositeOperation='source-over';k.strokeStyle='rgba(18,3,38,.85)';k.lineWidth=9;k.beginPath();k.arc(IX,IY,R-3,0,T);k.stroke();
  q=k.createRadialGradient(PX,PY,P*.6,PX,PY,P+7);q.addColorStop(0,'#04010b');q.addColorStop(.88,'#080213');q.addColorStop(1,'rgba(8,2,19,0)');k.fillStyle=q;k.beginPath();k.arc(PX,PY,P+7,0,T);k.fill();k.restore();
  // Проблясване, когато погледне право към човека: ирисът светва, а в зеницата пламва звезда.
  const fu=(t-flashAt)/.95;if(fu>0&&fu<1){const z=fu<.22?fu/.22:((1-fu)/.78)**2,sx=IX-18,sy=IY-20;k.globalCompositeOperation='lighter';
   q=k.createRadialGradient(IX,IY,P,IX,IY,R);q.addColorStop(0,`rgba(255,190,255,${.75*z})`);q.addColorStop(1,'rgba(200,70,255,0)');k.fillStyle=q;k.beginPath();k.arc(IX,IY,R,0,T);k.moveTo(IX+P+3,IY);k.arc(IX,IY,P+3,0,T,true);k.fill();
   q=k.createRadialGradient(sx,sy,0,sx,sy,60);q.addColorStop(0,`rgba(255,255,255,${z})`);q.addColorStop(.25,`rgba(255,225,255,${.55*z})`);q.addColorStop(1,'rgba(255,120,255,0)');k.fillStyle=q;k.beginPath();k.arc(sx,sy,60,0,T);k.fill();
   k.fillStyle=`rgba(255,255,255,${z})`;for(let i=0;i<4;i++){const a=i*T/8+fu*.5,l=(i%2?55:125)*z,c=Math.cos(a),n=Math.sin(a);k.beginPath();k.moveTo(sx+c*l,sy+n*l);k.lineTo(sx-n*5,sy+c*5);k.lineTo(sx-c*l,sy-n*l);k.lineTo(sx+n*5,sy-c*5);k.fill()}k.globalCompositeOperation='source-over'}
  for(const [x,y,a,b,al] of [[-50,-60,22,14,.92],[56,54,10,6,.45]]){k.fillStyle=`rgba(255,255,255,${al})`;k.beginPath();k.ellipse(X+gaze.x*70+x,Y+gaze.y*44+y,a,b,-.6,0,T);k.fill()}
  k.lineWidth=46;for(let i=0;i<3;i++){k.strokeStyle='rgba(14,3,34,.2)';k.lineWidth=60-i*18;k.beginPath();lid(k,X,Y,up);k.stroke()}k.restore()}
 // Кожата около отвора: горният и долният клепач. Навън се губи в тъмното.
 k.beginPath();k.ellipse(X,Y,EW+4,212,0,-Math.PI,0);k.ellipse(X,Y,EW+4,178,0,0,Math.PI);k.closePath();if(up+low>1){k.moveTo(X-EW,Y);open()}
 q=k.createRadialGradient(X,Y-10,60,X,Y-10,222);q.addColorStop(0,'#7a35a0');q.addColorStop(.6,'#4c1d78');q.addColorStop(.86,'rgba(38,13,70,.9)');q.addColorStop(1,'rgba(20,6,44,0)');k.fillStyle=q;k.fill('evenodd');
 k.strokeStyle=H(300,72,.4);k.lineWidth=3;k.beginPath();lid(k,X,Y,Math.max(up+26,70+up*.45),-.9,.9);k.stroke();
 glow(k,2.2,H(322,74),H(320,60,.25),()=>lid(k,X,Y,-low));glow(k,4.5,H(320,78),H(320,60,.35),()=>lid(k,X,Y,up));
 k.lineCap='round';k.strokeStyle=H(312,76,.95);k.lineWidth=3.4;k.beginPath();for(let i=0;i<21;i++){const u=(i/20-.5)*1.86,x=X+u*EW,y=Y-up*(1-u*u),l=(30+14*(1-u*u))*(1-1.75*gaze.lid);k.moveTo(x,y);k.quadraticCurveTo(x+u*10,y-l*.55,x+u*34,y-l)}k.stroke();
 k.strokeStyle=H(312,70,.6);k.lineWidth=2;k.beginPath();for(let i=0;i<15;i++){const u=(i/14-.5)*1.6,x=X+u*EW,y=Y+low*(1-u*u);k.moveTo(x,y);k.quadraticCurveTo(x+u*4,y+7,x+u*14,y+15)}k.stroke();k.lineCap='butt';
 rings.forEach((r,n)=>orb(k,r,...near(L,n),n,t));
 // Уредът, към който гледа, светва.
 if(gNow>=0&&far>.3){const r=rings[gNow],[x,y]=near(L,gNow);k.globalCompositeOperation='lighter';for(const [w,al] of [[26,.16],[12,.3],[4,.9]]){k.strokeStyle=col(r,72,al*far*(1-r.unk*.4));k.lineWidth=w;k.beginPath();k.arc(x,y,102,0,T);k.stroke()}k.globalCompositeOperation='source-over'}}};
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

// Лавата на Портала: при критичен или повреден уред планетата я хвърля по целия екран. Капката лепва, стича се и изстива.
let drops=[],spots=[],lT=0,lNext=0,lDebt=0;
const hot=(h,a=1)=>`hsla(${6+h*44},100%,${16+h*52}%,${a})`;
function throwLava(L,big){const R=Math.random;let x=R()*L.W,y=R()*L.H*.96;for(const [a,b] of L.rings){const d=Math.hypot(x-a,y-b);if(d<120){const q=Math.atan2(y-b,x-a);x=a+Math.cos(q)*(120+R()*25);y=b+Math.sin(q)*(120+R()*25)}}
 const a=Math.atan2(y-L.hero[1],x-L.hero[0])+(R()-.5)*.9;drops.push({x0:L.hero[0]+Math.cos(a)*95,y0:L.hero[1]+Math.sin(a)*95,x,y,s:0,d:.75+R()*.8,r:big?9+R()*13:3+R()*6})}
function splash(p){const R=Math.random,r=p.r*1.3,n=14,e=[...Array(n)].map((_,i)=>r*(i%2?.62+R()*.25:.85+R()*.75));spots.push({x:p.x,y:p.y,r,s:0,o:R()*T,life:4+R()*3.5,edge:e,dots:[...Array(3+Math.floor(R()*4))].map(()=>[R()*T,r*(1.7+R()*1.3),r*(.08+R()*.13)]),drips:r>10?[...Array(1+Math.floor(R()*2.6))].map(()=>[(R()-.5)*r*1.1,r*(1.4+R()*4.2),r*(.15+R()*.13)]):[]})}
// Петното е една гладка неправилна форма; струйките се стесняват и завършват с капка.
function blob(k,p,g,m){const n=p.edge.length,P=p.edge.map((d,i)=>{const a=p.o+i/n*T;return [p.x+Math.cos(a)*d*g*m,p.y+Math.sin(a)*d*g*m*.88]}),mid=(a,b)=>[(a[0]+b[0])/2,(a[1]+b[1])/2];k.beginPath();k.moveTo(...mid(P[n-1],P[0]));for(let i=0;i<n;i++)k.quadraticCurveTo(...P[i],...mid(P[i],P[(i+1)%n]));k.closePath();k.fill();
 for(const [x,l,w] of p.drips){const e=l*Math.min(1,p.s/2.6)**.6,X=p.x+x,W=w*m,Y=p.y+p.r*.35;k.beginPath();k.moveTo(X-W*2.3,Y-p.r*.2);k.quadraticCurveTo(X-W*.7,Y+e*.25,X-W*.75,Y+e);k.arc(X,Y+e,W*1.2,Math.PI*.85,Math.PI*.15,true);k.quadraticCurveTo(X+W*.7,Y+e*.25,X+W*2.3,Y-p.r*.2);k.fill()}
 if(m===1)for(const [a,d,r] of p.dots){k.beginPath();k.arc(p.x+Math.cos(a)*d*g,p.y+Math.sin(a)*d*g,r,0,T);k.fill()}}
function halo(k,x,y,r,h,a){const q=k.createRadialGradient(x,y,0,x,y,r);q.addColorStop(0,hot(h,a));q.addColorStop(1,hot(h,0));k.fillStyle=q;k.beginPath();k.arc(x,y,r,0,T);k.fill()}
export const lava={draw(k,L,t){k.clearRect(0,0,L.W,L.H);const dt=t>lT?Math.min(.12,t-lT):0,c=spin.ch[6];lT=t;if(t<=2.2){drops=[];spots=[];return}
 if(c>.3){lDebt+=dt*c*c*20;while(lDebt>=1){lDebt--;if(drops.length<70)throwLava(L,Math.random()<.45)}if(t>=lNext){for(let i=0;i<c*16;i++)throwLava(L,i%3===0);lNext=t+1.6+Math.random()*2.6/c}}
 for(const p of spots)p.s+=dt;spots=spots.filter(p=>p.s<p.life);if(spots.length>70)spots.splice(0,spots.length-70);
 for(const p of spots){const h=Math.max(0,1-p.s/p.life),a=Math.min(1,h*3.2),g=Math.min(1,.45+p.s*5);halo(k,p.x,p.y,p.r*3.2,h*.7,.45*a*h);k.fillStyle=hot(h*.42,a*.95);blob(k,p,g,1);k.fillStyle=hot(h*.7,a*h);blob(k,p,g,.74);k.fillStyle=hot(h,a*h*h);blob(k,p,g,.45)}
 const left=[];for(const p of drops){p.s+=dt;if(p.s>=p.d){splash(p);continue}left.push(p);const G=520,at=s=>{const u=Math.max(0,s)/p.d;return [p.x0+(p.x-p.x0)*u,p.y0+(p.y-p.y0)*u-.5*G*p.d*p.d*u*(1-u),p.r*(.45+u*.75)]};
  for(let j=14;j>0;j--){const [x,y,r]=at(p.s-j*.011);k.fillStyle=hot(.8-j*.045,.34-j*.021);k.beginPath();k.arc(x,y,r*(1.05-j*.055),0,T);k.fill()}
  const [x,y,r]=at(p.s);halo(k,x,y,r*3,.6,.55);k.fillStyle=hot(.6);k.beginPath();k.arc(x,y,r,0,T);k.fill();k.fillStyle=hot(1);k.beginPath();k.arc(x-r*.15,y-r*.15,r*.58,0,T);k.fill()}drops=left}};

// Тунелът взима цвета на най-натоварения уред и се ускорява, усуква и люлее с товара. Скоростта е до 3,4, защото над това при 20 кадъра шарката изглежда, че върви назад.
export const ride={z:0,a:0,tint:0,twist:0,zoom:0,rgb:[.6,.3,.9],load:0,t:0,grow:[0,0,0,0,0,0]};
// Уредите треперят от 70% нагоре, силно при критично натоварване и най-силно при повреда („Тунел“, „Портал“ и „Око“). Дискът трепери само при критично.
export const shake=t=>rings.forEach((r,n)=>{const A=r.state==='broken'?14:r.state==='hot'?6+Math.max(0,r.v-90)*.6:r.id==='disk'||r.state==='unknown'?0:Math.min(1,Math.max(0,(r.v-70)/20))*3.5,o=pull.at[n],q=t<=2.2?0:A;o[0]=q*wob(n+610,t*7);o[1]=q*wob(n+620,t*8)});
export function rush(t){const dt=t>ride.t?Math.min(.2,t-ride.t):0,k=t<=2.2?1:1-Math.exp(-dt*2);ride.t=t;let top=null,best=0;const power=r=>r.state==='broken'?1.2:r.state==='hot'?1:r.id==='disk'||r.state==='unknown'?0:r.v/100;
 for(const r of rings){const p=power(r);if(p>best){best=p;top=r}}const m=Math.min(1,best),c=spin.ch[6];ride.load+=(m-ride.load)*k;const l=ride.load**2;ride.z+=dt*(.55+l*2.2+c*.6);ride.a+=dt*(.05+l*.75+c*.5);
 const tint=Math.min(1,Math.max(0,(ride.load-.35)/.4));ride.tint=tint;if(top)for(let i=0;i<3;i++)ride.rgb[i]+=(top.rgb[i]-ride.rgb[i])*k;ride.twist=l*(.5+.75*Math.sin(t*.8))+c*wob(601,t)*.5;ride.zoom=l*.16*Math.sin(t*1.7)+c*wob(602,t*1.4)*.1;
 shake(t);rings.forEach((r,n)=>{const g=r.state==='broken'?1:r.state==='hot'?.55+Math.min(1,Math.max(0,r.v-90)/10)*.25:0;ride.grow[n]+=(g-ride.grow[n])*(t<=2.2?1:1-Math.exp(-dt*.9))});
 return [l*62*Math.sin(t*1.1)+c*wob(603,t*1.5)*22,l*44*Math.sin(t*1.45+1)+c*wob(604,t*1.6)*18]}
// Пукнатини от пръстена навън и малко навътре. Растат бавно и се затварят, когато уредът се успокои.
const crackOf=rings.map((_,n)=>[...Array(11)].flatMap((_,i)=>{const s=n*100+i*13,a0=i/11*T+rnd(s)*.4,out=i%4!==3,lines=[];const walk=(x,y,a,len,w,from,d)=>{const p=[[x,y]];let q=0;for(let j=0;q<len;j++){const e=9+rnd(s+j*3+d*50)*13;a+=(j%2?1:-1)*rnd(s+j*3+1+d*50)*.75;x+=Math.cos(a)*e;y+=Math.sin(a)*e;q+=e;p.push([x,y]);if(d<2&&j>0&&rnd(s+j*3+2+d*50)>.62)walk(x,y,a+(rnd(s+j)>.5?.8:-.8),(len-q)*.6,w*.6,from+q,d+1)}lines.push({p,w,from,len})};
 walk(Math.cos(a0)*(out?90:98),Math.sin(a0)*(out?90:98),out?a0:a0+Math.PI,out?85+rnd(s+5)*130:34,2.6,0,0);return lines}));
export const cracks={draw(k,L){k.clearRect(0,0,L.W,L.H);k.lineJoin='bevel';k.lineCap='round';rings.forEach((r,n)=>{const g=ride.grow[n];if(g<.03)return;const x=L.rings[n][0]+pull.at[n][0],y=L.rings[n][1]+pull.at[n][1],reach=g*235;
 const trace=(c,l,off)=>{k.beginPath();let left=reach-c.from;if(left<=0)return false;k.moveTo(x+c.p[0][0]+off,y+c.p[0][1]+off);for(let i=1;i<c.p.length&&left>0;i++){const [a,b]=c.p[i-1],[e,f]=c.p[i],d=Math.hypot(e-a,f-b),u=Math.min(1,left/d);k.lineTo(x+a+(e-a)*u+off,y+b+(f-b)*u+off);left-=d}k.lineWidth=l;k.stroke();return true};
 for(const c of crackOf[n]){k.strokeStyle=col(r,58,.2*Math.min(1,g*2));trace(c,c.w*5,0);k.strokeStyle='rgba(2,2,10,.92)';trace(c,c.w*1.9,0);k.strokeStyle=col(r,82,.95);trace(c,c.w*.5,1.1)}});k.lineCap='butt';k.lineJoin='miter'}};

// Пръстените и прашинките на Космос – над шейдъра с черната дупка и планетите.
// Засмукването: 0 до 50% товар, после расте; при критичен уред е силно, при повреден – най-силно. Уредът се приближава до дупката и се разтяга към нея.
export const pull={s:[0,0,0,0,0,0],at:rings.map(()=>[0,0]),ph:[0,0,0,0,0,0],t:0};
export function drawIn(L,t){const dt=t>pull.t?Math.min(.2,t-pull.t):0,k=t<=2.2?1:1-Math.exp(-dt*1.6);pull.t=t;rings.forEach((r,n)=>{const aim=r.state==='broken'?1:r.state==='hot'?.8:r.state==='unknown'||r.id==='disk'?0:Math.min(1,Math.max(0,(r.v-50)/40))*.5;const s=pull.s[n]+=(aim-pull.s[n])*k;pull.ph[n]+=dt*(.05+s*.2);
  const [x,y]=L.rings[n],a=Math.atan2(L.hero[1]-y,L.hero[0]-x),d=s*44+s*s*wob(n+500,t*1.6)*6,q=s*s*wob(n+510,t*2)*6;pull.at[n][0]=Math.cos(a)*d-Math.sin(a)*q;pull.at[n][1]=Math.sin(a)*d+Math.cos(a)*q})}
// Точка около уреда (x по посоката към дупката), разтеглена както в шейдъра.
const stretch=(px,py,a,s,m)=>{const c=Math.cos(a),n=Math.sin(a);let x=px*c+py*n,y=-px*n+py*c;if(x>0){y/=1+s*1.9*x/78*m;x*=1+1.75*s*m;y-=s*.0017*x*x}return [x*c-y*n,x*n+y*c]};
// Луните на „Дискове“: по една за всеки диск. Колкото по-пълен е дискът, толкова по-бързо обикаля. Ъгълът се натрупва, за да не прескача.
export const earth={on:false,r:62};
const diskMoons=new Map(),moons=diskMoons,cardMoons=new Map();let moonAt=0,cardAt=0,cardSpots=[];
export function setMoons(list,moons=diskMoons){const seen=new Set();list.slice(0,12).forEach((d,i)=>{let key=d.tag+d.name;while(seen.has(key))key+='+';seen.add(key); // два дяла или огледало: едно име, отделни луни
 const m=moons.get(key)??{ph:i*2.4,v:d.percent??0};moons.set(key,Object.assign(m,{i,to:d.percent??0,id:d.id,on:d.on,tag:d.tag,r:d.r,skin:d.skin,soft:d.soft,state:d.state}))});for(const k of moons.keys())if(!seen.has(k))moons.delete(k)}
// Двете видеокарти: съвсем бавно, една срещу друга, по цяла обиколка на около две минути.
export const setCards=list=>setMoons(list,cardMoons);
function flyCards(L,x,y,t){const dt=t>cardAt?Math.min(.2,t-cardAt):0,rx=Math.min(128,x-24,L.W-x-24),ry=rx*.5,tl=-.2,n=cardMoons.size,out=[];cardAt=t;cardTurn=(cardTurn+dt*.05)%T;
 for(const m of cardMoons.values()){m.v+=(m.to-m.v)*(1-Math.exp(-dt*2));const a=cardTurn+m.i/n*T,ex=Math.cos(a)*rx,ey=Math.sin(a)*ry,z=Math.sin(a);out.push({m,z,x:x+ex*Math.cos(tl)-ey*Math.sin(tl),y:y+ex*Math.sin(tl)+ey*Math.cos(tl),r:m.r*(1+z*.12),rx,ry,tl})}cardSpots=out.map(o=>({id:o.m.id,x:o.x,y:o.y,r:o.r,hidden:o.z<0&&Math.hypot(o.x-x,o.y-y)<70}));return out.sort((a,b)=>a.z-b.z)}
let cardTurn=.5;
// Коя видеокарта е на това място от екрана.
export const cardAtPoint=(x,y)=>cardSpots.find(c=>!c.hidden&&Math.hypot(c.x-x,c.y-y)<c.r+8)?.id;
const MOON={cloud:212,virtual:268,card:50};
function flyMoons(L,x,y,t){const dt=t>moonAt?Math.min(.2,t-moonAt):0,far=Math.min(196,L.W-x-40),near=Math.min(earth.on?138:148,far),n=moons.size,out=[];moonAt=t;for(const m of moons.values()){m.v+=(m.to-m.v)*(1-Math.exp(-dt*2));m.ph=(m.ph+dt*(.04+(m.v/100)**2*.5))%T;
  const f=n>1?m.i/(n-1):1,rx=near+(far-near)*f,ry=rx*(.4+(m.i%3)*.09),tl=[-.32,.24,-.06,.42][m.i%4],ex=Math.cos(m.ph)*rx,ey=Math.sin(m.ph)*ry,z=Math.sin(m.ph);out.push({m,z,x:x+ex*Math.cos(tl)-ey*Math.sin(tl),y:y+ex*Math.sin(tl)+ey*Math.cos(tl),r:m.r*(1+z*.12),rx,ry,tl})}return out.sort((a,b)=>a.z-b.z)}
// Другите дялове и дискове: първият е Луната, следващите – Йо, Европа и Титан.
const skins=[];
function skinOf(n){if(skins[n])return skins[n];const c=document.createElement('canvas'),z=160,b=c.getContext('2d');c.width=c.height=z;b.translate(80,80);b.beginPath();b.arc(0,0,79,0,T);b.clip();
 const [base,dark,lite]=[['#a9a8a4','#6b6c70','#d8d7d2'],['#c9a63c','#8a4a1c','#f0dd8a'],['#c3bfb2','#8b5f45','#eceae2'],['#b9782c','#8f5518','#d99a4a']][n];b.fillStyle=base;b.fillRect(-80,-80,z,z);
 const dot=(x,y,r,f,a)=>{b.globalAlpha=a;b.fillStyle=f;b.beginPath();b.arc(x,y,r,0,T);b.fill()};
 if(n===0){for(const [x,y,r] of [[-28,-34,24],[-44,-6,22],[-20,2,17],[10,-36,16],[24,-18,17],[42,-6,13],[50,-28,9]])for(let q=0;q<4;q++)dot(x,y,r*(1.1-q*.13),dark,.3);for(let i=0;i<46;i++){const a=rnd(i+3)*T,d=Math.sqrt(rnd(i+5.5))*76,x=Math.cos(a)*d,y=Math.sin(a)*d,r=1.5+rnd(i+8.2)**3*8;dot(x,y,r,lite,.45);dot(x+r*.15,y+r*.15,r*.75,'#84848a',.6)}for(let i=0;i<12;i++){const a=i/12*T;b.globalAlpha=.28;b.strokeStyle=lite;b.lineWidth=2;b.beginPath();b.moveTo(-6,54);b.lineTo(-6+Math.cos(a)*(18+rnd(i)*26),54+Math.sin(a)*(18+rnd(i)*26));b.stroke()}dot(-6,54,6,'#f4f3ee',.95)}
 else if(n===1)for(let i=0;i<34;i++){const x=(rnd(i+1.3)-.5)*150,y=(rnd(i+2.9)-.5)*150,r=2+rnd(i+4.4)**2*13;dot(x,y,r,i%3?lite:dark,.5);if(i%3===0)dot(x,y,r*.4,'#2a120a',.8)}
 else if(n===2)for(let i=0;i<16;i++){const a=rnd(i+.7)*T,d=(rnd(i+3.1)-.5)*130;b.globalAlpha=.55;b.strokeStyle=dark;b.lineWidth=1+rnd(i)*2.4;b.beginPath();b.arc(Math.cos(a)*(d+190),Math.sin(a)*(d+190),190,0,T);b.stroke()}
 else for(let i=0;i<9;i++){b.globalAlpha=.3;b.fillStyle=i%2?dark:lite;b.fillRect(-80,-80+i*18+rnd(i)*8,z,9+rnd(i+2)*7)}
 b.globalAlpha=1;const g=b.createRadialGradient(-30,-34,8,0,0,82);g.addColorStop(0,'rgba(255,255,255,.18)');g.addColorStop(.5,'rgba(0,0,0,.12)');g.addColorStop(1,'rgba(0,0,8,.86)');b.fillStyle=g;b.fillRect(-80,-80,z,z);return skins[n]=c}
function moon(k,o){const {m,x,y,r}=o,h=m.state==='hot'||m.state==='broken'?345:MOON[m.soft]??22,g=k.createRadialGradient(x-r*.4,y-r*.45,r*.1,x,y,r);g.addColorStop(0,H(h,62));g.addColorStop(.55,H(h,34));g.addColorStop(1,H(h,12));
 if(m.skin==null||h===345){k.fillStyle=H(h,60,.14);k.beginPath();k.arc(x,y,r*1.55,0,T);k.fill()}if(m.skin!=null){k.drawImage(skinOf(m.skin),x-r,y-r,r*2,r*2);if(h===345){k.fillStyle='rgba(255,20,50,.5)';k.beginPath();k.arc(x,y,r,0,T);k.fill()}}else{k.fillStyle=g;k.beginPath();k.arc(x,y,r,0,T);k.fill()}k.lineWidth=m.soft?2.5:3.5;k.strokeStyle='rgba(150,170,240,.28)';k.beginPath();k.arc(x,y,r+3,0,T);k.stroke();k.strokeStyle=H(h,72);k.beginPath();k.arc(x,y,r+3,-T/4,-T/4+T*Math.min(.9999,m.v/100));k.stroke();
 if(m.on){k.lineWidth=2;k.strokeStyle='#fff';k.beginPath();k.arc(x,y,r+7,0,T);k.stroke()}
 k.font=`700 ${Math.round(Math.min(r,23)*(m.tag.length>2?.75:1))}px "Segoe UI",sans-serif`;k.textAlign='center';k.textBaseline='middle';k.lineWidth=3;k.strokeStyle='rgba(2,3,14,.75)';k.strokeText(m.tag,x,y+1);k.fillStyle='#fff';k.fillText(m.tag,x,y+1)}
export const cosmosRings={draw(k,L,t){k.clearRect(0,0,L.W,L.H);const [X,Y]=L.hero;rings.forEach((r,n)=>{const s=pull.s[n],x=L.rings[n][0]+pull.at[n][0],y=L.rings[n][1]+pull.at[n][1],a0=Math.atan2(y-Y,x-X),D=Math.hypot(x-X,y-Y)-100,N=34+Math.round(s*110),end=180-s*88;
 const D0=D+s*30,path=(u,j)=>{const d=D0*(1-u)+(end-5)*u,a=a0+u*u*1.1*(1-s)+s*(u*.12+u*u*u*2.3),z=j*(1-u*.85);return [X+Math.cos(a)*d-Math.sin(a)*z,Y+Math.sin(a)*d+Math.cos(a)*z,d]};
 if(r.unk<=.5)for(let i=0;i<N;i++){const u=(rnd(i+n*7)+pull.ph[n]*(.8+rnd(i+.6)*.5))%1,j=(rnd(i+.3)-.5)*(20+s*34),[px,py,d]=path(u,j);if(d<end)continue;const al=Math.sin(Math.PI*Math.min(1,u*.95+.05)),z=(1.7+r.brk*.6+s*.5)*(.4+rnd(i+.9)*.8),hotter=s*u;
  k.fillStyle=k.strokeStyle=hotter>.4?`rgba(255,${Math.round(235-hotter*70)},${Math.round(205-hotter*110)},${.85*al})`:col(r,72,.75*al);if(s>.12){k.lineWidth=z*1.2;k.lineCap='round';k.beginPath();k.moveTo(px,py);for(let q=1;q<4;q++){const e=path(Math.min(1,u+q*(.008+s*.016)),j);k.lineTo(e[0],e[1])}k.stroke();k.lineCap='butt'}else{k.beginPath();k.arc(px,py,z,0,T);k.fill()}}
 const ah=Math.atan2(Y-y,X-x),E=earth.on&&r.id==='disk',R=E?earth.r+1:79,f=E?.84:1;k.save();k.beginPath();k.rect(0,0,L.W,L.H);for(let i=0;i<=48;i++){const a=-i/48*T,[u,v]=stretch(Math.cos(a)*R,Math.sin(a)*R,ah,s,1);i?k.lineTo(x+u,y+v):k.moveTo(x+u,y+v)}k.closePath();k.clip('evenodd');const mo=r.id==='disk'&&moons.size?flyMoons(L,x,y,t):r.id==='gpu'&&cardMoons.size?flyCards(L,x,y,t):[];for(const o of mo){k.strokeStyle=H(MOON[o.m.soft]??22,70,.13);k.lineWidth=1;k.beginPath();k.ellipse(x,y,o.rx,o.ry,o.tl,0,T);k.stroke()}for(const o of mo)if(o.z<0)moon(k,o);band(k,r,x,y,x<X?-.3:.3,false,ah,s,t,f);k.restore();band(k,r,x,y,x<X?-.3:.3,true,ah,s,t,f);if(E){k.font='400 18px "Segoe UI",sans-serif';k.textAlign='center';k.textBaseline='middle';k.lineWidth=3;k.strokeStyle='rgba(2,3,14,.7)';k.strokeText('C:',x,y-37);k.fillStyle='#fff';k.fillText('C:',x,y-37)}for(const o of mo)if(o.z>=0)moon(k,o)})}};
// Непровереното е сива планета без пръстен: няма какво да се покаже на него.
function band(k,r,x,y,tl,front,ah,su,t,f0=1){if(r.unk>.5)return;const c=Math.cos(tl),s=Math.sin(tl);const seg=(lit,rx)=>{for(let i=0;i<60;i++){const a=i/60*T+T/4;if((Math.sin(a)>=0)!==front||(i/60<r.v/100)!==lit||(r.brk>.4&&(i*7)%5<2))continue;for(const [e,mv] of [[a,1],[a+.075,0]]){const px=Math.cos(e)*rx,py=Math.sin(e)*rx*.3,m=r.brk*Math.sin(i*12.9)*13;const f=su>.55?(su-.55)*wob(i,t*1.5)*34:0,[ux,uy]=stretch(px*c-py*s,px*s+py*c+m,ah,su,.38),A=[x+ux+f,y+uy+f*.6];mv?k.moveTo(...A):k.lineTo(...A)}}};
 // Истинските пръстени на Сатурн са вътре, а натоварването е отвън.
 if(r.id==='cpu')for(const [rx,w,al] of [[92,4,.3],[98,6,.6],[105,6,.75],[113,3,.4]]){k.strokeStyle=r.red>.5?`rgba(255,130,120,${al})`:`rgba(232,205,150,${al})`;k.lineWidth=w;k.beginPath();seg(true,rx);seg(false,rx);k.stroke()}
 for(const [rx,w] of [[122*f0,6],[134*f0,2]]){k.strokeStyle='rgba(150,170,240,.3)';k.lineWidth=w;k.beginPath();seg(false,rx);k.stroke();glow(k,w,col(r,72),col(r,62,.2),()=>seg(true,rx))}}
