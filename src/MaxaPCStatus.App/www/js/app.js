import {T,loadLanguage,setUnit,pct,bytes,speed,bits,fix,order} from './i18n.js';
import {rings,setData,step} from './model.js';
import {layout} from './layout.js';
import {glView,idle,gpuName,MOTION} from './gl.js';
import {neon,reactor,eye,cosmosRings} from './views2d.js';
const $=s=>document.querySelector(s),PHONE=!!window.maxaPhone,host=window.maxaPhone??window.chrome?.webview,post=m=>host?.postMessage(m);
const el=(tag,cls,txt,p)=>{const e=document.createElement(tag);if(cls)e.className=cls;if(txt!=null)e.textContent=txt;p?.append(e);return e};
const VIEWS={plain:{kind:'plain'},neon:{kind:'neon',d2:neon},reactor:{kind:'reactor',d2:reactor},eye:{kind:'sym',d2:eye},cosmos:{kind:'sym',gl:['cosmos'],d2:cosmosRings},portal:{kind:'side',gl:['portal']},tunnel:{kind:'side',gl:['tunnel','tunnel_rings']},ocean:{kind:'side',gl:['ocean','ocean_rings']},manta:{kind:'side',gl:['manta','ocean_rings']},nautilus:{kind:'side',gl:['nautilus','ocean_rings']},whale:{kind:'side',gl:['whale','ocean_rings']}};
const S={view:'neon',motion:'auto',page:'home',snap:null,visible:true,scenarios:[],sort:'cpu',desc:true,group:true,q:'',measuring:false,panel:'cpu',net:'off',unit:'bit',tray:true,warn:true,box:true,hw:'',past:'',at:0,crashAt:0,share:'',pcs:null};
const PANELS=PHONE?{cpu:'cpu',mem:'memory'}:{cpu:'cpu',mem:'memory',net:'net'};
if(PHONE)document.body.classList.add('phone');
const cGl=$('#gl'),c2=$('#c2'),k=c2.getContext('2d');
let L,shown=null,draw3=null,frames=0,token=0,raf=0,last=0,dirty=true,start=performance.now(),busy=0;

// ---- рисуване ----
function resize(){const b=$('#home').getBoundingClientRect();if(b.width<10)return;const v=VIEWS[shown??S.view];if(v.kind==='plain')return plain();L=layout(v.kind,b.width,b.height);L.cw=b.width;L.ch=b.height;const d=Math.min(devicePixelRatio||1,1.5);c2.width=Math.round(b.width*d);c2.height=Math.round(b.height*d);L.d=d;
 const D=$('#dom');D.style.width=L.W+'px';D.style.height=L.H+'px';D.style.transform=`scale(${L.s})`;const put=(id,[x,y,w,h])=>Object.assign($(id).style,{left:x+'px',top:y+'px',width:w+'px',height:h+'px'});put('#msg',L.msg);put('#top',L.top);put('#unk',L.unk);$('#hero').style.left=L.hero[0]+'px';$('#hero').style.top=L.hero[1]+'px';
 rings.forEach((r,i)=>{r.el.style.left=L.rings[i][0]+'px';r.el.style.top=L.rings[i][1]+'px'});document.body.classList.toggle('tall',!L.wide);dirty=true;paintTop();wake()}
// „Чист“: само текст и редове. Браузърът ги подрежда сам, нищо не се рисува и няма цикъл.
function plain(){for(const e of [$('#dom'),$('#msg'),$('#top'),$('#unk'),$('#hero')])e.removeAttribute('style');for(const r of rings){r.el.style.left=r.el.style.top=''}L={wide:true};document.body.classList.remove('tall');paintTop()}
function loop(now){raf=0;if(!S.visible||S.page!=='home'||!shown||VIEWS[shown].kind==='plain')return;const v=VIEWS[shown],M=MOTION[S.motion],gap=draw3?.gap??M.flat;const animated=!v.d2?.still&&S.motion!=='off';
 if(now-last>=gap-3||(!animated&&now-last>=30)){const dt=Math.min(.2,(now-last)/1000);last=now;const moving=step(dt);
  if(animated||moving||dirty){dirty=false;frames++;const t0=performance.now(),t=S.motion==='off'?2.2:2.2+(now-start)/1000;if(draw3)draw3.frame(t,L,L.cw,L.ch,S.motion);if(v.d2){k.setTransform(L.s*L.d,0,0,L.s*L.d,0,0);v.d2.draw(k,L,t)}busy+=performance.now()-t0}
  else return}
 raf=requestAnimationFrame(loop)}
function wake(){if(!raf&&VIEWS[shown]?.kind!=='plain'&&S.visible&&S.page==='home'){last=performance.now()-40;raf=requestAnimationFrame(loop)}}

async function show(id){if(!shown&&VIEWS[id].gl)await show('neon');const my=++token,v=VIEWS[id];$('#load').textContent=T('loading',{v:T('view.'+id)});const slow=setTimeout(()=>{if(my===token)$('#load').hidden=false},250);let g=null;
 try{if(v.gl)g=await glView(cGl,...v.gl)}catch(e){post({type:'log',text:`${id}: ${e.message}`});clearTimeout(slow);if(my!==token)return;$('#load').hidden=true;toast(T('err.gl',{v:T('view.'+id)}));return id==='neon'?null:show('neon')}
 clearTimeout(slow);if(my!==token){g?.dispose();return}$('#load').hidden=true;draw3?.dispose();draw3=g;shown=id;cGl.hidden=!v.gl;c2.hidden=!v.d2;document.body.dataset.view=id;document.body.dataset.kind=v.kind;resize();paint()}
cGl.addEventListener('webglcontextlost',e=>{e.preventDefault();post({type:'log',text:'webgl context lost'});location.reload()});

// ---- начален екран ----
function build(){for(const e of document.querySelectorAll('[data-t]'))e.textContent=T(e.dataset.t);
 for(const r of rings){const b=el('button','ring',null,$('#rings'));el('span','name',T('ring.'+r.id),b);el('span','val','',b);el('span','sub','',b);if(r.id==='disk')el('span','sats',null,b);b.onclick=()=>PANELS[r.id]?panel(r.id):r.id==='disk'?page('disks'):detail(r.id);r.el=b}
 for(const b of document.querySelectorAll('nav button[data-page]'))b.onclick=()=>page(b.dataset.page);$('#donate').textContent='❤ '+T('donate');$('#donate').title=T('donate.text');$('#donate').onclick=()=>post({type:'donate'});$('#testoff').onclick=()=>scenario('');$('#crashgo').onclick=()=>{seen();page('processes');past('crash')};$('#crashoff').onclick=seen;buildSettings();buildProcesses();
 $('#help').append(el('h1','',T('help.title')));for(const i of [1,2,3,4,6,7,8,5]){el('h2','',T(`help.${i}.t`),$('#help'));el('p','',T(`help.${i}`),$('#help'))}
 el('h2','','❤ '+T('donate'),$('#help'));el('p','',T('donate.text'),$('#help'));const db=el('button','primary donate',T('donate.open'),$('#help'));db.onclick=()=>post({type:'donate'})}
const set=(e,t)=>{if(e.textContent!==t)e.textContent=t};
function paint(){const s=S.snap;if(!s)return;for(const d of s.rings){const r=rings.find(x=>x.id===d.id),e=r.el,un=d.state==='unknown';e.dataset.state=d.state;e.dataset.id=d.id;e.style.setProperty('--p',(d.value??0)+'%');
  const val=un?'?':(d.state==='broken'||d.id==='raid')&&d.badge?T(d.badge.key,d.badge.args):d.value==null?'–':pct(d.value);set(e.children[1],val);e.children[1].classList.toggle('long',val.length>4);e.children[1].classList.toggle('longer',val.length>6);set(e.children[2],T(d.sub.key,d.sub.args));if(PANELS[d.id])e.setAttribute('aria-pressed',S.panel===d.id);e.setAttribute('aria-label',`${T('ring.'+d.id)}: ${un?'':val} ${d.state==='hot'?T('state.hot'):''} ${e.children[2].textContent}`)}paintSats(s);
 const p=s.problems,m=$('#msg'),hot=s.rings.some(r=>r.state==='hot'),bad=p.some(x=>!x.notice);m.classList.toggle('hot',!bad&&(hot||p.length>0));m.classList.toggle('bad',bad);const key=JSON.stringify(p)+hot;if(m.dataset.k!==key){m.dataset.k=key;m.replaceChildren();if(p.length){const h=el('div','t',T(p[0].key,p[0].args),m);if(p.length>1){const b=el('button','more',T('andMore',{n:p.length-1}),h);b.onclick=()=>detail(null)}el('div','a',T(p[0].key+'.advice',p[0].args),m)}else{el('div','t',T(hot?'hot.title':'ok.title'),m);el('div','a',T(hot?'hot.more':'ok.more'),m)}}
 set($('#hero'),bad?T('attention'):hot?T('strained'):T('calm'));
 const u=$('#unk');const uk=s.unknown.join();if(u.dataset.k!==uk){u.dataset.k=uk;u.replaceChildren();if(s.unknown.length){el('b','',T('unknown.title'),u);for(const x of s.unknown)el('span','',T('unknown.'+x),u)}}
 $('#testbar').hidden=!s.testScenario;paintTop()}
// Спътниците: по един за всеки диск около портала „Дискове“. При един диск ги няма.
const diskTag=d=>d.letters[0]??'#'+d.number;
function paintSats(s){const b=$('.sats'),all=s.diskCards.length>1?s.diskCards:[],n=all.length>5?4:all.length,R=['neon','reactor'].includes(document.body.dataset.kind)?128:142,list=all.slice(0,n),count=n+(all.length>n?1:0);while(b.children.length>count)b.lastChild.remove();while(b.children.length<count)el('i','','',b);
 [...b.children].forEach((e,i)=>{const d=list[i],a=(i-(count-1)/2)*.47;e.style.left=125+Math.cos(a)*R+'px';e.style.top=125+Math.sin(a)*R+'px';e.dataset.state=d?.state??'ok';e.style.setProperty('--p',(d?.percent??0)+'%');set(e,d?diskTag(d):'+'+(all.length-n));e.title=d?`${d.name} ${d.percent==null?'':pct(d.percent)}`:''})}
// Екранът „Дискове“: цял портал за всеки диск.
let diskKey='';
function lifeOf(d,c){const l=d.life;if(l?.left!=null){const w=el('div','life'+(l.left<=10?' low':''),null,c);el('p','',T('disk.left',{n:l.left}),w);const b=el('i','',null,w);el('span','',null,b).style.width=l.left+'%'}else if(d.kind==='SSD')el('p','dim',T('disk.noLife'),c);
 if(l?.badSectors>0)el('p','bad',T('disk.sectors',{n:l.badSectors}),c);if(l?.hours)el('p','dim',T('disk.hours',{n:new Intl.NumberFormat(S.language).format(l.hours)}),c)}
function paintDisks(){const s=S.snap,b=$('#disks');if(!s||S.page!=='disks')return;const key=JSON.stringify([s.diskCards,s.problems,s.raw.raids]);if(key===diskKey)return;diskKey=key;b.replaceChildren();el('h1','',T('ring.disk'),b);
 for(const p of s.problems)if(p.ring==='disk'||p.ring==='raid'){const x=el('div','prob'+(p.notice?' note':''),null,b);el('b','',T(p.key,p.args),x);el('p','',T(p.key+'.advice',p.args),x)}
 if(!s.diskCards.length)el('p','dim',T('cannotCheck'),b);const g=el('div','disks',null,b);for(const d of s.diskCards){const c=el('article','disk',null,g);c.dataset.state=d.state;const o=el('div','orb',null,c);o.style.setProperty('--p',(d.percent??0)+'%');el('b','',d.percent==null?'–':pct(d.percent),o);el('span','',d.temp!=null?T('sub.temp',{t:d.temp}):T('disk.noTemp'),o);
  el('h2','',d.letters.join(' ')||T('disk.noLetter'),c);el('p','dim',`${d.name} · ${[d.kind,bytes(d.size)].filter(Boolean).join(' · ')}`,c);if(d.percent!=null)el('p','',T('detail.free',{free:d.free,total:s.raw.drives.filter(v=>d.letters.includes(v.name)).reduce((a,v)=>a+v.total,0)}),c);
  el('p','health',[T('detail.healthy'),T('detail.warning'),T('detail.bad')][d.health]??T('cannotCheck'),c);lifeOf(d,c);const m=s.raw.raids.find(r=>r.disks.includes(d.number));if(m)el('p','health',T('sub.raidOk',{d:m.name}),c)}
 const v=s.raw.drives.filter(v=>v.virtual);if(v.length){el('h3','',T('disk.virtual'),b);for(const x of v)line(b,`${x.name} ${x.label}`,T('detail.free',{free:x.free,total:x.total}))}}
// ---- другите компютри ----
const ago=t=>{const m=Math.round((t-Date.now()/1000)/60),f=new Intl.RelativeTimeFormat(S.language,{numeric:'auto'});return m>-60?f.format(Math.min(0,m),'minute'):m>-1440?f.format(Math.round(m/60),'hour'):f.format(Math.round(m/1440),'day')};
function share(m){S.share=m.folder;S.pcs=m.state;const nav=$('nav [data-page=computers]');nav.hidden=!S.share;nav.classList.toggle('alarm',!!S.pcs?.computers.some(c=>!c.mine&&(c.silent||c.status.state==='on'&&c.status.problems.length)));if(!S.share&&S.page==='computers')page('settings');paintShare();paintComputers()}
const shareNote=()=>({noFolder:'share.noFolder',readOnly:'share.readOnly'})[S.pcs?.health];
function paintShare(){const t=$('#sht');if(!t)return;t.hidden=!S.share;t.textContent=T('share.folder',{path:S.share});const n=shareNote();$('#shn').hidden=!n;$('#shn').textContent=n?T(n):'';$('#shc').textContent=T(S.share?'share.change':'share.choose');$('#sho').hidden=!S.share}
function paintComputers(){const b=$('#computers');if(S.page!=='computers')return;b.replaceChildren();el('h1','',T('nav.computers'),b);const n=shareNote();if(n)el('p','prob',T(n),b);if(!S.pcs)return void el('p','dim',T('up.wait'),b);const all=S.pcs.computers;
 const g=el('div','pcs',null,b);for(const c of all){const x=c.status,bad=c.silent||x.state==='on'&&x.problems.length>0,off=c.silent||x.state!=='on',a=el('article','pc',null,g);a.dataset.state=bad?'broken':off?'unknown':'ok';const h=el('h2','',x.name,a);if(c.mine)el('span','dim',T('pc.this'),h);
  if(off){el('p','health',T(c.silent?'p.silent':x.state==='off'?'pc.off':'pc.sleep'),a);el('p','dim',T('pc.seen',{t:ago(x.at)}),a)}
  else if(x.problems.length)for(const p of x.problems){const q=el('div','prob',null,a);el('b','',T(p.key,p.args),q);el('p','',T(p.key+'.advice',p.args),q)}else el('p','health',T('ok.title'),a);
  if(!off){const temp=v=>v==null?'':' · '+T('sub.temp',{t:v});line(a,T('ring.cpu'),x.cpu==null?null:pct(x.cpu)+temp(x.cpuTemp));line(a,T('ring.mem'),x.memory==null?null:pct(x.memory));for(const d of x.drives)line(a,d.name,T('detail.free',{free:d.free,total:d.total}),d.percent>=97?'bad':'');if(x.diskTemp!=null)line(a,T('ring.disk'),T('sub.temp',{t:x.diskTemp}));if(!c.mine)el('p','dim',T('pc.seen',{t:ago(x.at)}),a)}
  else if(!c.mine&&!PHONE){const r=el('button','stop',T('pc.remove'),a);r.title=T('pc.removeTip');r.onclick=()=>post({type:'pcRemove',id:x.id})}}
 if(!all.some(c=>!c.mine)&&!n)el('p','dim',T('pc.none'),b)}
function panel(id){S.panel=id;$('#top').dataset.v='';paint()}
// Списъкът до портала: кой товари процесора, кой взима паметта или кой ползва мрежата.
function paintTop(){const s=S.snap,b=$('#top');if(!s||!shown||S.page!=='home')return;const id=S.panel,n=shown==='plain'?6:shown==='neon'?(L?.wide?8:6):L?.wide&&VIEWS[shown].kind!=='sym'?4:L?.wide?5:3,off=id==='net'&&S.net!=='on',key=[shown,n,id,off?S.net:'',L?.wide].join();
 let rows=off?[]:grouped(s.processes);const by={cpu:p=>p.cpu,mem:p=>p.memory,net:p=>p.netDown+p.netUp}[id];rows.sort((a,c)=>by(c)-by(a));if(id==='net')rows=rows.filter(p=>by(p)>0);rows=rows.slice(0,n);
 if(b.dataset.v!==key){b.dataset.v=key;b.dataset.panel=id;b.replaceChildren();const h=el('div','th',null,b);el('h3','',T(id==='cpu'?'top.title':'top.'+id),h);
  const a=el('button','',T('top.all'),h);a.onclick=()=>{S.sort={cpu:'cpu',mem:'memory',net:S.net==='on'?'netDown':'cpu'}[id];S.desc=true;page('processes')};const d=el('button','',T('top.detail'),h);d.onclick=()=>detail(id);
  if(off){const k={asking:'net.wait',denied:'net.denied',failed:'net.failed'}[S.net]??'net.ask';el('p','ask',T(k),b);if(S.net!=='asking'){const g=el('button','primary',T(S.net==='off'?'net.start':'net.retry'),b);g.onclick=()=>{S.net='asking';paintTop();post({type:'netStart'})}}}
  else{for(let i=0;i<n;i++){const r=el('div','r',null,b);el('span','n','',r);el('i','',null,el('span','b','',r));el('span','c','',r);el('span','m','',r)}if(id==='net')el('p','ask quiet',T('net.quiet'),b)}}
 if(off)return;const q=b.querySelector('.quiet');if(q)q.hidden=rows.length>0;const top=rows.length?by(rows[0]):1;
 b.querySelectorAll('.r').forEach((r,i)=>{const p=rows[i];r.hidden=!p;if(!p)return;const e=r.children;set(e[0],p.name);e[0].title=p.name;const part=id==='cpu'?p.cpu/100:id==='mem'?p.memory/s.raw.memTotal:by(p)/top;e[1].firstChild.style.width=Math.sqrt(Math.min(1,part))*100+'%';
  const cpu=p.cpu>0&&p.cpu<9.95?fix(p.cpu,1)+'%':pct(p.cpu);set(e[2],id==='cpu'?cpu:id==='mem'?bytes(p.memory):'↓ '+bits(p.netDown*8));set(e[3],id==='cpu'?bytes(p.memory):id==='mem'?cpu:'↑ '+bits(p.netUp*8));if(id==='net'){e[2].title=T('net.down');e[3].title=T('net.up')}})}

// ---- процеси ----
let pBody,pCount,pHead={};
function grouped(rows){const m=new Map();for(const p of rows){const g=m.get(p.name);if(!g)m.set(p.name,{...p,pids:[p.pid]});else{g.pids.push(p.pid);g.slow=g.slow&&p.slow;g.cpu+=p.cpu;g.memory+=p.memory;g.io+=p.io;g.netDown+=p.netDown;g.netUp+=p.netUp;g.count+=p.count;g.protected=g.protected||p.protected}}return [...m.values()]}
function buildProcesses(){const s=$('#processes'),h=el('div','bar',null,s);el('h1','',T('proc.title'),h);const when=el('div','seg',null,h);for(const [k,t] of [['',T('hist.now')],['last',T('hist.before')]]){const b=el('button','',t,when);b.dataset.when=k;b.onclick=()=>past(k)}buildPast(s);pCount=el('span','dim live','',h);const f=el('input','live',null,h);f.type='search';f.placeholder=T('proc.search');f.setAttribute('aria-label',T('proc.search'));f.oninput=()=>{S.q=f.value.trim().toLowerCase();paintProc()};
 const l=el('label','live',null,h),c=el('input','',null,l);c.type='checkbox';c.checked=true;l.append(T('proc.group'));c.onchange=()=>{S.group=c.checked;paintProc()};
 const w=el('div','scroll live',null,s),t=el('table','',null,w),tr=el('tr','',null,el('thead','',null,t));
 for(const id of ['name','cpu','memory','io','count','netDown','netUp']){const nt=id.startsWith('net'),th=el('th',nt?'nt':'',null,tr),b=el('button','',T(id==='memory'?'col.mem':nt?(id==='netDown'?'net.down':'net.up'):'col.'+id),th);b.onclick=()=>{if(S.sort===id)S.desc=!S.desc;else{S.sort=id;S.desc=id!=='name'}paintProc()};pHead[id]=th}el('th','',null,tr);pBody=el('tbody','',null,t)}
function paintProc(){if(S.page!=='processes'||!S.snap)return;if(S.past)return void(box.length&&choose(pick));$('#processes').classList.toggle('nonet',S.net!=='on');let r=S.group?grouped(S.snap.processes):S.snap.processes.slice();const total=S.snap.processes.length;if(S.q)r=r.filter(p=>p.name.toLowerCase().includes(S.q)||p.exe.toLowerCase().includes(S.q));
 const d=S.desc?-1:1,c=S.sort;r.sort((a,b)=>(c==='name'?order(a.name,b.name):a[c]-b[c])*d||order(a.name,b.name)||a.pid-b.pid);
 for(const id in pHead)pHead[id].setAttribute('aria-sort',id===c?(S.desc?'descending':'ascending'):'none');set(pCount,T('proc.sum',{n:total}));
 while(pBody.rows.length>Math.max(r.length,1))pBody.lastChild.remove();while(pBody.rows.length<r.length){const tr=el('tr','',null,pBody);for(let i=0;i<7;i++)el('td',i>4?'nt':'',null,tr);const b=el('button','stop','',el('td','',null,tr));b.onclick=()=>stopDialog(tr.p)}
 if(!r.length){pBody.replaceChildren();const e=el('td','dim',T('proc.none'),el('tr','',null,pBody));e.colSpan=8;return}if(pBody.rows[0].cells.length<8){pBody.replaceChildren();return paintProc()}
 r.forEach((p,i)=>{const tr=pBody.rows[i],x=tr.cells;tr.p=p;set(x[0],p.name);x[0].title=p.exe+(S.group?'':` (${p.pid})`);set(x[1],fix(p.cpu,1)+'%');x[1].classList.toggle('hi',p.cpu>=25);set(x[2],bytes(p.memory));set(x[3],p.io<1?'–':speed(p.io));set(x[4],String(p.count));set(x[5],p.netDown>0?bits(p.netDown*8):'–');set(x[6],p.netUp>0?bits(p.netUp*8):'–');const b=x[7].firstChild;set(b,p.protected?T('proc.guard'):T('proc.stop'));b.disabled=p.protected;b.title=p.protected?T('proc.guardTip'):''})}
// ---- черна кутия: последните два часа ----
let past_={},box=[],pick=-1;const clock=(t,sec)=>{const d=new Date(t*1000),o={hour:'2-digit',minute:'2-digit'};if(sec)o.second='2-digit';if(d.toDateString()!==new Date().toDateString()){o.day='numeric';o.month='short'}return new Intl.DateTimeFormat(S.language,o).format(d)};
function buildPast(s){const p=el('div','',null,s);p.id='past';p.hidden=true;const src=el('div','seg',null,p);for(const k of ['last','crash']){const b=el('button','',k==='last'?T('hist.last'):'',src);b.dataset.src=k;b.onclick=()=>past(k)}
 const none=el('p','dim',T('hist.none'),p),full=el('div','full',null,p);el('p','dim',T('hist.tip'),full);const lg=el('div','legend',null,full);el('span','c',T('ring.cpu'),lg);el('span','m',T('ring.mem'),lg);
 const c=el('canvas','',null,full);c.tabIndex=0;c.setAttribute('role','slider');c.setAttribute('aria-label',T('hist.last'));const at=e=>{const b=c.getBoundingClientRect(),t=span()[0]+(e.clientX-b.left-34)/(b.width-34)*7200;let best=0;box.forEach((r,i)=>{if(Math.abs(r.t-t)<Math.abs(box[best].t-t))best=i});choose(best)};
 c.onpointerdown=e=>{c.setPointerCapture(e.pointerId);at(e)};c.onpointermove=e=>{if(e.buttons)at(e)};c.onkeydown=e=>{const d={ArrowLeft:-1,ArrowRight:1,PageDown:-30,PageUp:30,Home:-1e4,End:1e4}[e.key];if(d){e.preventDefault();choose(pick+d)}};
 const h=el('h3','',null,full),t=el('table','',null,el('div','scroll',null,full)),tr=el('tr','',null,el('thead','',null,t));for(const x of [T('col.name'),T('col.cpu'),T('col.mem')])el('th','',x,tr);past_={p,src,none,full,c,h,body:el('tbody','',null,t)};new ResizeObserver(()=>{if(S.past)chart()}).observe(c)}
const span=()=>{const e=box.at(-1)?.t??0;return[e-7200,e]};
function choose(i){pick=Math.max(0,Math.min(box.length-1,i));chart();const r=box[pick];if(!r)return;set(past_.h,[clock(r.t,true),`${T('ring.cpu')} ${pct(r.c)}${r.ct!=null?' · '+T('sub.temp',{t:r.ct}):''}`,`${T('ring.mem')} ${pct(r.m)}`,r.gt!=null?`${T('ring.gpu')} ${T('sub.temp',{t:r.gt})}`:''].filter(Boolean).join('  ·  '));past_.c.setAttribute('aria-valuenow',pick);past_.c.setAttribute('aria-valuemin',0);past_.c.setAttribute('aria-valuemax',box.length-1);past_.c.setAttribute('aria-valuetext',past_.h.textContent);
 const names=new Map(S.snap?.processes.map(p=>[p.exe.toLowerCase(),p.name]));past_.body.replaceChildren();for(const p of r.p){const x=el('tr','',null,past_.body),n=el('td','',names.get(p.n.toLowerCase())??p.n.replace(/\.exe$/i,''),x);n.title=p.n;el('td',p.c>=25?'hi':'',fix(p.c,1)+'%',x);el('td','',bytes(p.m*1048576),x)}}
function chart(){const c=past_.c,b=c.getBoundingClientRect();if(b.width<50||!box.length)return;const d=Math.min(devicePixelRatio||1,2),w=b.width,h=b.height-20,g=c.getContext('2d'),[from]=span(),X=t=>34+(t-from)/7200*(w-34),Y=v=>5+(100-v)/100*(h-5);c.width=Math.round(w*d);c.height=Math.round(b.height*d);g.scale(d,d);g.font='12px "Segoe UI",sans-serif';g.lineWidth=1;
 for(const v of [0,50,100]){g.strokeStyle='#1d2b55';g.beginPath();g.moveTo(34,Y(v)+.5);g.lineTo(w,Y(v)+.5);g.stroke();g.fillStyle='#a9b8d6';g.textAlign='right';g.textBaseline='middle';g.fillText(v+'%',30,Math.max(8,Y(v)))}
 g.textAlign='center';g.textBaseline='bottom';const off=new Date(from*1000).getTimezoneOffset()*60;for(let t=Math.ceil((from-off)/1800)*1800+off;t<from+7200;t+=1800)if(X(t)>60&&X(t)<w-30)g.fillText(clock(t),X(t),h+20);
 for(const [k,col] of [['m','#ffc25a'],['c','#5fe4ff']]){g.strokeStyle=col;g.lineWidth=1.6;g.beginPath();let last=-1e9;for(const r of box){g[r.t-last>45?'moveTo':'lineTo'](X(r.t),Y(r[k]));last=r.t}g.stroke()}
 const r=box[pick];if(r){g.strokeStyle='#eef5ff';g.lineWidth=1;g.beginPath();g.moveTo(X(r.t),0);g.lineTo(X(r.t),h);g.stroke();for(const [k,col] of [['m','#ffc25a'],['c','#5fe4ff']]){g.fillStyle=col;g.beginPath();g.arc(X(r.t),Y(r[k]),4,0,7);g.fill()}}}
function past(k){if(k!==S.past){box=[];pick=-1}S.past=k;$('#processes').classList.toggle('then',!!k);past_.p.hidden=!k;for(const b of document.querySelectorAll('[data-when]'))b.setAttribute('aria-pressed',!!b.dataset.when===!!k);for(const b of past_.src.children){b.setAttribute('aria-pressed',b.dataset.src===k);if(b.dataset.src==='crash')b.textContent=T('hist.crash',{t:clock(S.crashAt)})}past_.src.hidden=!S.crashAt;if(k)post({type:'box',crash:k==='crash'})}
function gotBox(m){if((m.crash?'crash':'last')!==S.past)return;const follow=pick<0||pick===box.length-1,t=box[pick]?.t;box=m.rows;past_.none.hidden=box.length>0;past_.full.hidden=!box.length;if(box.length)choose(follow?box.length-1:Math.max(0,box.findIndex(r=>r.t>=t)))}
setInterval(()=>{if(S.past==='last'&&S.visible&&S.page==='processes')post({type:'box',crash:false})},10000);
function crash(at,show){S.crashAt=at;S.crashShow=show&&at>0;paintCrash();if(at)$('#crash').firstChild.textContent=T('crash.title',{t:clock(at)}).replace(/\.\.$/,'.');if(S.past==='crash'&&!at)past('last')}
const paintCrash=()=>{$('#crash').hidden=!S.crashShow||S.page!=='home'};
function seen(){S.crashShow=false;paintCrash();post({type:'crashSeen',at:S.crashAt})}
const act=(action,p,admin=false)=>{$('#dlg').close();toast(T(admin?'stop.waitAdmin':'stop.wait',{name:p.name}));post({type:'stop',action,name:p.name,pids:p.pids,admin})};
function stopDialog(row){const p={name:row.name,pids:row.pids??[row.pid]},n=p.pids.length,d=open(T('stop.title',{name:p.name}),'cancel');if(n>1)el('p','dim',T('stop.count',{n}),d);
 for(const a of ['gentle','force',row.slow?'normal':'slow']){const b=el('button','act',null,d);el('b','',T('stop.'+a),b);el('span','',T(`stop.${a}Tip`),b);b.onclick=()=>a==='force'?forceDialog(p):act(a,p)}}
function forceDialog(p){const d=open(T('stop.sure',{name:p.name}),'cancel');el('p','warn',T('stop.forceTip'),d);const b=el('button','danger',T('stop.force'),d);b.onclick=()=>act('force',p)}
// Какво стана наистина. Успех се пише само когато процесите вече ги няма.
function stopped(m){const p={name:m.name,pids:m.pids},a={name:m.name};if(m.result==='needsAdmin'){const d=open(T('stop.title',a),'cancel');el('p','',T('stop.needsAdmin',a),d);const b=el('button','primary',T('stop.admin'),d);b.onclick=()=>act(m.action,p,true);$('#toast').hidden=true;return}
 toast(T(m.result==='done'?`stop.done.${m.action}`:`stop.r.${m.result}`,a))}

// ---- прозорчета ----
function open(title,end='close'){const d=$('#dlg');d.replaceChildren();el('h2','',title,d);const body=el('div','body',null,d);const c=el('button','primary',T(end),d);c.onclick=()=>d.close();if(!d.open)d.showModal();return body}
const line=(b,a,v,c)=>{const r=el('div','line',null,b);el('span','',a,r);el('b',c||'',v??T('cannotCheck'),r).classList.toggle('dim',v==null)};
function detail(id){const s=S.snap;if(!s)return;const x=s.raw,d=open(id?T('ring.'+id):T('detail.problems'));for(const p of s.problems)if(!id||p.ring===id){const b=el('div','prob',null,d);el('b','',T(p.key,p.args),b);el('p','',T(p.key+'.advice',p.args),b)}
 if(id==='cpu'){line(d,T('detail.load'),pct(x.cpu??0));line(d,T('detail.temp'),x.cpuTemp!=null?T('sub.temp',{t:Math.round(x.cpuTemp)}):null);if(x.fans.length&&x.cpuFanStopped==null)for(const f of x.fans)line(d,`${T('detail.fan')} ${f.name}`,T('detail.rpm',{n:f.rpm}));else line(d,T('detail.fan'),x.cpuFanStopped==null?null:T(x.cpuFanStopped?'detail.fanStopped':'detail.fanOk'))}
 if(id==='mem'){line(d,T('detail.used'),bytes(x.memUsed));line(d,T('detail.total'),bytes(x.memTotal))}
 if(id==='gpu'){line(d,T('detail.load'),x.gpu==null?null:pct(x.gpu));line(d,T('detail.temp'),x.gpuTemp!=null?T('sub.temp',{t:Math.round(x.gpuTemp)}):null)}
 if(id==='disk'){el('h3','',T('detail.drives'),d);for(const v of x.drives)line(d,`${v.name} ${v.label}${v.virtual?` (${T('detail.virtual')})`:''}`,T('detail.free',{free:v.free,total:v.total}));el('h3','',T('detail.health'),d);if(!x.disks)line(d,T('ring.disk'),null);else for(const v of x.disks)line(d,`${v.name} ${v.kind}`,[T('detail.healthy'),T('detail.warning'),T('detail.bad')][v.health]);if(x.disks){el('h3','',T('detail.temp'),d);for(const v of x.disks){const t=x.diskTemps.find(t=>t.number===v.number);line(d,`${v.name} ${v.kind}`,t?T(t.sensors.length>1?'detail.tempMore':'sub.temp',{t:t.celsius,list:t.sensors.join(', ')}):null)}}}
 if(id==='raid')line(d,T('detail.raid'),x.raids.length?T('sub.raidOk',{d:x.raids.map(r=>r.name).join(', ')}):x.raidFailedDisks!=null?T('detail.raidBad',{n:x.raidFailedDisks}):x.splitMirrors.length?T('detail.raidSplit',{d:x.splitMirrors.join(', ')}):null);
 if(id==='net'){line(d,T('detail.speed'),x.netConnected===false?T('sub.offline'):bits(x.netBitsPerSecond??0));line(d,T('detail.link'),x.netLinkBits>0?bits(x.netLinkBits):null)}}
let tt;function toast(t){const e=$('#toast');e.textContent=t;e.hidden=false;clearTimeout(tt);tt=setTimeout(()=>e.hidden=true,8000)}

// ---- настройки, тест, измерване ----
const save=()=>post({type:'settings',view:S.view,motion:S.motion,netUnit:S.unit,tray:S.tray,warn:S.warn,box:S.box});
function scenario(id){post({type:'scenario',id});const s=$('#scn');if(s)s.value=id}
function buildSettings(){const s=$('#settings');el('h1','',T('set.title'),s);if(!PHONE){el('h2','',T('set.language'),s);const lg=el('select','',null,s);lg.setAttribute('aria-label',T('set.language'));for(const [id,name] of Object.entries(S.languages)){const o=el('option','',name,lg);o.value=id;o.lang=id}lg.value=S.language;lg.onchange=()=>post({type:'language',id:lg.value})}el('h2','',T('set.view'),s);const g=el('div','views',null,s);for(const id in VIEWS){const b=el('button','v v-'+id,T('view.'+id),g);b.dataset.v=id;b.onclick=()=>{S.view=id;save();marks();page('home')}}
 el('h2','',T('set.motion'),s);const m=el('div','seg',null,s);for(const id of ['auto','eco','high','off']){const b=el('button','',T('motion.'+id),m);b.dataset.m=id;b.onclick=()=>{S.motion=id;save();marks()}}el('p','dim',T('set.motionTip'),s);
 el('h2','',T('set.unit'),s);const us=el('div','seg',null,s);for(const id of ['bit','byte']){const b=el('button','',T('unit.name.'+id),us);b.dataset.u=id;b.onclick=()=>{S.unit=id;setUnit(id);save();marks()}}el('p','dim',T('set.unitTip'),s);
 if(PHONE){el('p','dim',T('up.version',{v:S.version}),s);return marks()}
 if(S.installed){el('h2','',T('set.tray'),s);const ts=el('div','seg',null,s);for(const v of [true,false]){const b=el('button','',T(v?'set.on':'set.off'),ts);b.dataset.tray=v;b.onclick=()=>{S.tray=v;save();marks()}}el('p','dim',T('set.trayTip'),s);
  el('h2','',T('watch.title'),s);const ws=el('div','seg',null,s);for(const v of [true,false]){const b=el('button','',T(v?'set.on':'set.off'),ws);b.dataset.warn=v;b.onclick=()=>{S.warn=v;save();marks()}}el('p','dim',T('watch.tip'),s);const wb=el('button','primary',T('watch.try'),s);wb.onclick=()=>post({type:'notice'});
  el('h2','',T('box.title'),s);const bs=el('div','seg',null,s);for(const v of [true,false]){const b=el('button','',T(v?'set.on':'set.off'),bs);b.dataset.box=v;b.onclick=()=>{S.box=v;save();marks()}}el('p','dim',T('box.tip'),s);
  el('h2','',T('hw.title'),s);el('p','',null,s).id='hwt';const hb=el('button','primary',T('hw.start'),s);hb.id='hwb';hb.onclick=()=>{S.hw='wait';paintHw();post({type:'hwInstall'})};el('p','dim',T('hw.tip'),s);
  el('h2','',T('share.title'),s);el('p','',null,s).id='sht';el('p','prob',null,s).id='shn';const sr=el('div','row',null,s),sc=el('button','primary','',sr),so=el('button','stop',T('share.off'),sr);sc.id='shc';sc.onclick=()=>post({type:'shareChoose'});so.id='sho';so.onclick=()=>post({type:'shareOff'});el('p','dim',T('share.tip'),s);paintShare()}
 el('h2','',T('phone.title'),s);const ps=el('div','seg',null,s);for(const v of [true,false]){const b=el('button','',T(v?'set.on':'set.off'),ps);b.dataset.phone=v;b.onclick=()=>post({type:'phone',on:v})}const pt=el('p','',null,s);pt.id='pht';const pc=el('button','primary',T('phone.copy'),s);pc.id='phc';pc.onclick=()=>post({type:'phoneCopy'});el('p','dim',T('phone.tip'),s);paintPhone();
 el('h2','',T('test.title'),s);const x=el('select','',null,s);x.id='scn';x.setAttribute('aria-label',T('test.title'));for(const id of ['',...S.scenarios]){const o=el('option','',T(id?'test.'+id:'test.none'),x);o.value=id}x.onchange=()=>{scenario(x.value);if(x.value)page('home')};el('p','dim',T('test.tip'),s);
 el('h2','',T('m.title'),s);const b=el('button','primary',T('m.start'),s);b.onclick=()=>measure();el('p','dim',T('m.tip'),s);el('div','',null,s).id='mres';
 el('h2','',T('up.title'),s);el('p','',T('up.version',{v:S.version}),s);const ub=el('button','primary',T('up.check'),s),ut=el('p','dim',T(S.installed?'up.auto':'up.folder'),s);ut.id='upt';ut.setAttribute('role','status');ub.id='upb';ub.onclick=()=>{ub.disabled=true;ut.textContent=T('up.wait');post({type:'update'})};marks()}
// Адресът за телефона или защо още го няма.
function paintPhone(){const t=$('#pht'),p=S.phone;if(!t||!p)return;for(const b of document.querySelectorAll('[data-phone]'))b.setAttribute('aria-pressed',b.dataset.phone===String(p.state!=='off'));t.hidden=p.state==='off';t.textContent=p.state==='on'?p.url:T({wait:'up.wait',none:'phone.none'}[p.state]??'phone.failed');$('#phc').hidden=p.state!=='on'}
function marks(){for(const b of document.querySelectorAll('[data-v].v'))b.setAttribute('aria-pressed',b.dataset.v===S.view);for(const b of document.querySelectorAll('[data-m]'))b.setAttribute('aria-pressed',b.dataset.m===S.motion);for(const b of document.querySelectorAll('[data-u]'))b.setAttribute('aria-pressed',b.dataset.u===S.unit);for(const b of document.querySelectorAll('[data-tray]'))b.setAttribute('aria-pressed',b.dataset.tray===String(S.tray));for(const b of document.querySelectorAll('[data-warn]'))b.setAttribute('aria-pressed',b.dataset.warn===String(S.warn));for(const b of document.querySelectorAll('[data-box]'))b.setAttribute('aria-pressed',b.dataset.box===String(S.box));paintHw()}
// Услугата за температурите: работи ли и може ли да се включи.
function paintHw(){const t=$('#hwt'),x=S.snap?.raw;if(!t||!x)return;const st=S.hw==='wait'?'wait':x.service==null?(S.hw==='failed'?'failed':'off'):x.service<S.service?'old':x.serviceDriver?'on':'noDriver';set(t,T('hw.'+st));$('#hwb').hidden=st==='on';$('#hwb').disabled=st==='wait'}
function page(p){if(p==='past'){page('processes');return past('last')}past('');S.page=p;paintCrash();for(const s of document.querySelectorAll('main>section'))s.hidden=s.id!==p;for(const b of document.querySelectorAll('nav button[data-page]'))b.setAttribute('aria-current',b.dataset.page===p?'page':'false');post({type:'page',page:p});if(p==='home'){if(shown!==S.view)return show(S.view);resize();paint()}else{paintProc();diskKey='';paintDisks();paintComputers()}}
const wait=ms=>new Promise(r=>setTimeout(r,ms));let onUsage,onReported;
async function measure(only){if(S.measuring)return;S.measuring=true;const keep=S.view,rows=[],ids=Object.keys(VIEWS).filter(x=>!Array.isArray(only)||only.includes(x));page('home');for(let i=0;i<ids.length;i++){const id=ids[i];S.view=id;toast(T('m.run',{i:i+1,n:ids.length,v:T('view.'+id)}));const t0=performance.now();await show(id);await idle();const load=performance.now()-t0;await wait(3000);
   const f0=frames,b0=busy;const t1=performance.now();post({type:'mBegin'});await wait(4000);const u=await new Promise(r=>{onUsage=r;post({type:'mEnd'})});const sec=(performance.now()-t1)/1000,n=frames-f0,fps=n/sec,g=draw3?.cost||null;rows.push({view:id,fps,frameMs:g??(n?(busy-b0)/n:0),gpuShare:g?Math.min(100,g*fps/10):null,cpu:u.cpu,mem:u.mem,quality:draw3?.quality??null,loadMs:Math.round(load)})}
 S.view=keep;const rep=new Promise(r=>onReported=r);post({type:'report',gpu:gpuName(),size:`${innerWidth}x${innerHeight}@${devicePixelRatio}`,rows});const o=await rep;S.measuring=false;page('settings');shown=null;
 const box=$('#mres');box.replaceChildren();const t=el('table','',null,el('div','scroll',null,box)),h=el('tr','',null,t);for(const c of ['view','fps','ms','gpu','cpu','mem','detail'])el('th','',T('m.'+c),h);for(const r of rows){const x=el('tr','',null,t);for(const v of [T('view.'+r.view),fix(r.fps,0),fix(r.frameMs,1)+' '+T('unit.ms'),r.gpuShare==null?'–':pct(r.gpuShare),fix(r.cpu,1)+'%',bytes(r.mem),r.quality==null?'–':pct(r.quality*100)])el('td','',v,x)}
 const x=el('tr','',null,t);for(const v of [T('m.min'),T('m.minFrames',{n:o.minimized.frames}),'–','–',fix(o.minimized.cpu,1)+'%',bytes(o.minimized.mem),'–'])el('td','',v,x);el('p','dim',T('m.saved',{path:o.path}),box)}

let hideAt=0;
host?.addEventListener('message',async e=>{const m=e.data;if(m.type!=='init'&&!S.ready)return;
 if(m.type==='init'){S.languages=m.languages;S.language=m.settings.language;await loadLanguage(S.language);S.scenarios=m.scenarios;S.version=m.version;S.service=m.service;S.tray=m.settings.tray;S.warn=m.settings.warn;S.box=m.settings.box;S.installed=m.installed;S.motion=MOTION[m.settings.motion]?m.settings.motion:'auto';S.unit=m.settings.netUnit==='byte'?'byte':'bit';setUnit(S.unit);S.view=VIEWS[m.settings.view]?m.settings.view:'portal';build();new ResizeObserver(()=>{if(S.page==='home')resize()}).observe($('#home'));S.ready=true;crash(m.settings.crashAt,m.settings.crashShow);await page(m.page)}
 else if(m.type==='data'){S.snap=m.snap;S.net=m.net;setData(m.snap.rings);if(S.page==='home'){paint();wake()}else{paintProc();paintDisks();if(S.page==='settings')paintHw()}$('#testbar').hidden=!m.snap.testScenario;const s=$('#scn');if(s&&document.activeElement!==s)s.value=m.snap.testScenario??''}
 else if(m.type==='visible'){if(!m.on){S.visible=false;hideAt=frames;cancelAnimationFrame(raf);raf=0}else{post({type:'woke',frames:frames-hideAt});S.visible=true;resize();wake()}}
 else if(m.type==='update'){$('#upb').disabled=false;const r=m.result==='ready'&&!S.installed?'newFolder':m.result;$('#upt').textContent=T({upToDate:'up.latest',ready:'up.ready',newFolder:'up.newFolder',busy:'up.wait'}[r]??'up.failed',{v:m.version})}
 else if(m.type==='page')page(m.page);
 else if(m.type==='stopped')stopped(m);
 else if(m.type==='share')share(m);
 else if(m.type==='phone'){S.phone=m.state;paintPhone()}
 else if(m.type==='lost')$('#lost').hidden=!m.on;
 else if(m.type==='box')gotBox(m);else if(m.type==='crash')crash(m.at,m.show);
 else if(m.type==='hw'){S.hw=m.ok?'':'failed';paintHw()}
 else if(m.type==='usage')onUsage?.(m);else if(m.type==='reported')onReported?.(m);else if(m.type==='measure')measure(m.only);
 else if(m.type==='show'){S.view=m.view;await page(m.page);if(m.page==='home'&&shown!==m.view)await show(m.view);post({type:'shown'})}});
addEventListener('error',e=>post({type:'log',text:`${e.message} ${e.filename}:${e.lineno}`}));addEventListener('unhandledrejection',e=>post({type:'log',text:String(e.reason?.stack??e.reason)}));
post({type:'ready'});
