// Къде стои всичко. Виртуални единици; екранът се мащабира. Широк прозорец – порталите са вдясно, висок – като на снимките.
export function layout(kind,cw,ch){
 const wide=cw/ch>1.12,sym=kind==='sym',mw=wide?1600:1000,mh=wide?(sym?905:kind==='ship'?900:860):(sym?1440:kind==='reactor'?1560:1490);
 const s=Math.min(cw/mw,ch/mh),W=cw/s,Hh=ch/s,ox=(W-mw)/2,oy=(Hh-mh)/2,L={s,W,H:Hh,wide};
 const at=(x,y)=>[x+ox,y+oy],box=(x,y,w,h)=>[x+ox,y+oy,w,h];
 if(sym){const rows=wide?[150,443,736]:[190,490,790];const X=[165,835];
  L.rings=[at(X[0],rows[0]),at(X[1],rows[0]),at(X[0],rows[1]),at(X[1],rows[1]),at(X[1],rows[2]),at(X[0],rows[2])];
  L.hero=at(500,rows[1]);L.msg=wide?box(1080,60,480,200):box(60,955,880,150);L.top=wide?box(1080,300,480,340):box(60,1125,880,230);L.unk=wide?box(1080,690,480,130):box(60,1370,880,55)}
 else{const cx=wide?1110:500,card=kind==='neon'||kind==='reactor',ry=wide?[180,560]:kind==='neon'?[385,752]:card?[735,1102]:[745,1055];L.rings=[0,1,2,3,4,5].map(i=>at(cx+(i%3-1)*329.4,ry[i<3?0:1]));
  const neon=kind==='neon';L.hero=at(wide?310:500,wide?(kind==='reactor'?205:200):(kind==='reactor'?215:285));
  L.msg=wide?box(40,neon?20:395,560,neon?170:140):box(60,neon?30:card?395:420,880,145);L.top=wide?box(40,neon?215:555,560,neon?600:285):neon?box(60,960,880,440):card?box(60,1300,880,200):box(60,1205,880,215);L.unk=wide?box(690,770,850,60):box(60,Hh-oy-62,880,55)}
 // „Кораб“: горе е предното стъкло, долу – процесите вляво, уредите в средата и екранът със състоянието вдясно.
 if(kind==='ship'&&wide){L.rings=[0,1,2,3,4,5].map(i=>at(612+i%3*214,i<3?642:818));L.hero=at(800,262);L.top=box(40,550,430,326);L.msg=box(1190,550,370,206);L.unk=box(1190,768,370,108)}else if(kind==='ship')L.hero=at(500,215);
 // Към координатите на шейдърите: център в средата, y нагоре.
 L.u=([x,y])=>[x-W/2,Hh/2-y];
 L.j1=wide?[-W/2+75,Hh/2-70]:[-395,Hh/2-230];L.j2=wide?[ox*0-W/2+ox+585,Hh/2-60]:[385,Hh/2-190];L.moon=wide?-.16:-.265;return L}
