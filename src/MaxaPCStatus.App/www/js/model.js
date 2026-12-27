// Общи данни за всички видове: истинската стойност и плавният преход към нея.
export const IDS=['cpu','mem','gpu','disk','raid','net'];
const BASE={cpu:[.05,.75,1,185],mem:[1,.55,.06,38],gpu:[.1,1,.5,155],disk:[1,.3,.05,22],raid:[.62,.3,1,275],net:[.35,.45,1,222]};
// „Космос“: видеокартата е Венера, затова там цветът ѝ е светложълт, а не зелен.
export const look={venus:false};const VENUS=[1,.86,.52,50];
const RED=[1,.03,.16,345],GREY=[.33,.37,.45,220];
export const rings=IDS.map(id=>({id,x:0,y:0,v:0,to:0,brk:0,unk:0,red:0,state:'unknown',rgb:GREY.slice(0,3),hue:GREY[3],sat:12}));
export function setData(list){for(const r of rings){const d=list.find(x=>x.id===r.id);r.state=d.state;r.to=d.state==='broken'?100:d.state==='unknown'?0:d.value??0;
 const c=d.state==='unknown'?GREY:d.state==='ok'?(look.venus&&r.id==='gpu'?VENUS:BASE[r.id]):RED;r.aim=c;r.hue=c[3];r.sat=d.state==='unknown'?12:100}}
export function step(dt){let moving=false;const k=1-Math.exp(-dt*5);for(const r of rings){if(!r.aim)continue;const b=r.state==='broken'?1:0,u=r.state==='unknown'?1:0;
 const h=b||r.state==='hot'?1:0;
 if(Math.abs(h-r.red)>.004||Math.abs(r.to-r.v)>.5||Math.abs(b-r.brk)>.004||Math.abs(u-r.unk)>.004)moving=true;
 r.v+=(r.to-r.v)*k;r.brk+=(b-r.brk)*k*.6;r.unk+=(u-r.unk)*k;r.red+=(h-r.red)*k;for(let i=0;i<3;i++)r.rgb[i]+=(r.aim[i]-r.rgb[i])*k}return moving}
export const col=(r,l=65,a=1)=>`hsla(${r.hue},${r.sat}%,${l}%,${a})`;
