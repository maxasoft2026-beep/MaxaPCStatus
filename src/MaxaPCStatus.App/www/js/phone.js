// На телефона няма прозорец на Windows: този файл стои на негово място и взима същите съобщения от компютъра през мрежата. Само чете.
(()=>{const on=[],emit=data=>{for(const f of on)f({data})},get=async u=>{const r=await fetch(u,{cache:'no-store',signal:AbortSignal.timeout(12000)});if(!r.ok)throw new Error(r.status);return r.json()};
const mem={get(k){try{return localStorage.getItem(k)}catch{return null}},set(k,v){try{localStorage.setItem(k,v)}catch{}}};
let pc='',own={crashAt:0,crashShow:false},page='home',timer=0,busy=false,again=false,failed=0,donate='';
const of=u=>u+(pc?(u.includes('?')?'&':'?')+'pc='+encodeURIComponent(pc):'');
async function start(){try{const m=await get('api/init');donate=m.donate;const s=m.settings;s.view=mem.get('view')??'plain';s.motion=mem.get('motion')??'eco';s.netUnit=mem.get('unit')??'bit';s.theme=mem.get('theme')??'dark';if(mem.get('seen')===String(s.crashAt))s.crashShow=false;document.title=m.computer+' – MaxaPCStatus';own=s;m.other=mem.get('pc');emit(m);poll()}catch{setTimeout(start,3000)}}
async function poll(){clearTimeout(timer);if(document.hidden)return;if(busy){again=true;return}busy=true;
 const at=pc;try{const m=await get(of('api/data?page='+page));if(at===pc){failed=0;emit({type:'data',pc:at,snap:m.snap,net:m.net});emit(m.share);emit({type:'lost',on:false})}}catch{if(at===pc&&++failed>1)emit({type:'lost',on:true})}
 busy=false;timer=setTimeout(poll,again?0:2000);again=false}
document.addEventListener('visibilitychange',()=>{emit({type:'visible',on:!document.hidden});poll()});
window.maxaPhone={addEventListener:(_,f)=>on.push(f),postMessage(m){
 if(m.type==='ready')start();else if(m.type==='page'){page=m.page;poll()}
 else if(m.type==='box')get(of(`api/box?src=${m.src}&span=${m.span}&end=${m.end}&n=${m.n}`)).then(emit,()=>{});
 else if(m.type==='pcs')get('api/pcs').then(emit,()=>{});
 else if(m.type==='pc'){pc=m.id;failed=0;mem.set('pc',pc);if(!pc)emit({type:'crash',at:own.crashAt,show:false});else{const at=pc;get(of('api/init')).then(x=>{if(at===pc)emit({type:'crash',at:x.settings.crashAt,show:false})},()=>{})}poll()}
 else if(m.type==='settings'){mem.set('view',m.view);mem.set('motion',m.motion);mem.set('unit',m.netUnit);mem.set('theme',m.theme)}
 else if(m.type==='crashSeen')mem.set('seen',m.at);else if(m.type==='donate')open(donate,'_blank','noopener')}}})();
