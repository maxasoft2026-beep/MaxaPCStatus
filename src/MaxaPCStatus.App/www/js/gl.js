// Видовете с видеокарта. Фонът се рисува с по-малко точки, порталите – с повече; качеството се нагажда към мереното време за кадър.
import {rings} from './model.js';import {spin,pull,ride,earth} from './views2d.js';
const text=f=>fetch(`shaders/${f}.glsl`).then(r=>r.text());
const NAMES=['t','sc','MX','VS','H','J1','J2','uQ[0]','uC[0]','uL[0]','B','PL','uS[0]','HS','TU','TV','P','K','Z','uW[0]','EA','uE[0]','HL','TX'];
let gl,ext;
export function context(canvas){if(gl)return gl;gl=canvas.getContext('webgl',{alpha:false,antialias:false,depth:false,stencil:false,preserveDrawingBuffer:false});
 if(!gl)return null;ext=gl.getExtension('KHR_parallel_shader_compile');const b=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,b);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,3,-1,-1,3]),gl.STATIC_DRAW);gl.enableVertexAttribArray(0);gl.vertexAttribPointer(0,2,gl.FLOAT,false,0,0);return gl}
export function gpuName(){if(!gl)return '';const e=gl.getExtension('WEBGL_debug_renderer_info');return String(gl.getParameter(e?e.UNMASKED_RENDERER_WEBGL:gl.RENDERER))}
const cache=new Map();
// Обещанието се пази, за да не се подготвя един шейдър два пъти наведнъж.
function program(name){if(!cache.has(name)){const c=compile(name);cache.set(name,c);c.catch(()=>cache.delete(name))}return cache.get(name)}
export const idle=()=>Promise.allSettled([...cache.values()]);
async function compile(name){const p=gl.createProgram(),src=await text(name);
 for(const [k,s] of [[gl.VERTEX_SHADER,'attribute vec2 a;void main(){gl_Position=vec4(a,0,1);}'],[gl.FRAGMENT_SHADER,src]]){const q=gl.createShader(k);gl.shaderSource(q,s);gl.compileShader(q);gl.attachShader(p,q)}
 gl.bindAttribLocation(p,0,'a');gl.linkProgram(p);while(ext&&!gl.getProgramParameter(p,ext.COMPLETION_STATUS_KHR)){if(gl.isContextLost())break;await new Promise(r=>setTimeout(r,50))}
 if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw new Error(name+': '+gl.getAttachedShaders(p).map(s=>gl.getShaderInfoLog(s)).join(' ')+gl.getProgramInfoLog(p));
 return {p,u:Object.fromEntries(NAMES.map(n=>[n.replace('[0]',''),gl.getUniformLocation(p,n)]))}}
// use е каква част от времето на видеокартата може да заеме видът. gaps – паузата между кадрите, от плавно към пестеливо.
// max е част от истинските точки на екрана: 1 значи точка в точка. Остротата е по-важна от честотата: ако видеокартата не смогва с цял кадър,
// той се рисува на ивици през tick ms и всеки готов кадър плавно прелива в следващия. Чак ако и това е по-бавно от cap ms за кадър, точките намаляват.
export const MOTION={auto:{use:.38,max:1,gaps:[33,50,66],flat:50,tick:50,cap:900},eco:{use:.15,max:.6,gaps:[66],flat:100,tick:66,cap:900},high:{use:.8,max:1,gaps:[33],flat:33,tick:33,cap:900,strip:.6},off:{use:1,max:1,gaps:[40],flat:50}};
// Телефоните имат по 3 и повече точки на единица; над 2,5 разликата не се вижда, а батерията се хаби.
export const sharp=()=>Math.min(devicePixelRatio||1,2.5);
const last=new Map();
function target(w,h){const T={w,h,x:gl.createTexture(),f:gl.createFramebuffer()};gl.bindTexture(gl.TEXTURE_2D,T.x);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,w,h,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
 for(const [a,b] of [[gl.TEXTURE_MIN_FILTER,gl.LINEAR],[gl.TEXTURE_MAG_FILTER,gl.LINEAR],[gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE],[gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE]])gl.texParameteri(gl.TEXTURE_2D,a,b);
 gl.bindFramebuffer(gl.FRAMEBUFFER,T.f);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,T.x,0);return T}
const drop=T=>{if(T){gl.deleteTexture(T.x);gl.deleteFramebuffer(T.f)}};
let skinTex=null;
async function loadSkins(){if(skinTex&&gl.isTexture(skinTex))return;const s=new Image();s.src='img/planeti.jpg';await s.decode();skinTex=gl.createTexture();gl.activeTexture(gl.TEXTURE2);gl.bindTexture(gl.TEXTURE_2D,skinTex);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGB,gl.RGB,gl.UNSIGNED_BYTE,s);
 for(const [a,b] of [[gl.TEXTURE_MIN_FILTER,gl.LINEAR],[gl.TEXTURE_MAG_FILTER,gl.LINEAR],[gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE],[gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE]])gl.texParameteri(gl.TEXTURE_2D,a,b);gl.activeTexture(gl.TEXTURE0)}
export async function glView(canvas,bg,over){if(!context(canvas))throw new Error('no webgl');if(bg==='cosmos')await Promise.all([loadSkins(),program(bg)]);const A=await program(bg),B=await program(over??'up'),X=await program('blend');
 const px=new Uint8Array(4),was=last.get(bg);let q=was?.q??.3,tiled=was?.tiled??false,part=was?.part??.2,n=0,lv=0,slow=0,mode0=null,one=null,set=[],row=0,ready=0,pass=0,sum=0,ticks=0,from=0,span=1;
 const sync=()=>{gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);return performance.now()};
 const clear=()=>{set.forEach(drop);set=[];row=ready=pass=sum=ticks=0},keep=()=>last.set(bg,{q,tiled,part});
 const v={cost:0,gap:33,get quality(){return q},get tiled(){return tiled},
 frame(t,L,cw,ch,mode){const M=MOTION[mode],dpr=sharp(),max=M.max*dpr;if(mode!==mode0){mode0=mode;lv=0;if(mode==='off'){q=max;tiled=false}}q=Math.min(q,max);if(!M.tick)tiled=false;
  const bw=Math.max(8,Math.round(cw*q)),bh=Math.max(8,Math.round(ch*q)),rq=Math.min(dpr,q*2.2),w=Math.round(cw*rq),h=Math.round(ch*rq);
  if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h}
  // В пълен размер няма какво да се увеличава: кадърът отива направо на екрана, без филтър.
  const plain=!over&&bw===w&&bh===h,out=plain?null:one&&one.w===bw&&one.h===bh?one:(drop(one),one=target(bw,bh));n++;gl.disable(gl.SCISSOR_TEST);
  if(tiled)strips(t,L,bw,bh,out,M,max);else{if(set.length)clear();whole(t,L,bw,bh,out,M,max,mode)}
  if(!plain)finish(t,L,w,h,bw,bh)},
 dispose(){drop(one);clear();one=null}};
 let begun=0,probing=false,area=null,rest=0,whole1=0;
 function finish(t,L,w,h,bw,bh){gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.viewport(0,0,w,h);use(B,t,L,w);if(B.u.Z)gl.uniform2f(B.u.Z,bw,bh);gl.activeTexture(gl.TEXTURE0);gl.bindTexture(gl.TEXTURE_2D,one.x);gl.uniform1i(B.u.B,0);gl.drawArrays(gl.TRIANGLES,0,3)}
 // Цял кадър наведнъж. Мери се от време на време; ако пълната острота се побира в някоя от паузите – там остава, иначе минава на ивици.
 function whole(t,L,bw,bh,out,M,max,mode){v.gap=M.gaps[Math.min(lv,M.gaps.length-1)];const probe=n===2||n===5||n===8||n===12||n===16||n===22||n%40===0;let t0=0;if(probe){gl.bindFramebuffer(gl.FRAMEBUFFER,null);t0=sync()}
  gl.bindFramebuffer(gl.FRAMEBUFFER,out?.f??null);gl.viewport(0,0,bw,bh);use(A,t,L,bw);gl.drawArrays(gl.TRIANGLES,0,3);
  if(!probe)return;const c=sync()-t0;if(n===2)return;v.cost=v.cost?v.cost*.4+c*.6:c;if(mode==='off')return;
  const full=Math.max(v.cost,.5)*(max/q)**2,fit=M.gaps.findIndex(g=>full<=g*M.use*(q===max?1.12:1));
  if(fit>=0){slow=0;if(q!==max){q=max;v.cost=full}if(fit>lv||full<M.gaps[fit]*M.use*.75)lv=fit}
  // Две поредни бавни мерки: една може да е от друга програма.
  else if(++slow>1){slow=0;tiled=true;const F=full/(M.strip??M.use);q=max*Math.min(1,Math.max(.2,Math.sqrt(M.cap/F)));part=Math.min(1,Math.max(.03,M.tick/Math.min(F,M.cap)))}keep()}
 // Кадърът се рисува на ивици: всичко в него е от един и същи миг (uniform-ите се пазят в програмата), а на екрана прелива от предишния към последния готов.
 // При бавни кадри преливането е по-кратко от самия кадър, за да не се виждат дълго двете картини една върху друга.
 function strips(t,L,bw,bh,out,M,max){v.gap=M.tick;const now=performance.now();if(area!==L){area=L;clear()}
  // Първият кадър е дребен и готов веднага, за да няма засичане; следващите са остри.
  if(!set.length){const k=Math.min(1,.28/q),a=Math.round(bw*k),b=Math.round(bh*k);set=[target(a,b),target(a,b),target(bw,bh)];gl.bindFramebuffer(gl.FRAMEBUFFER,set[1].f);gl.viewport(0,0,a,b);use(A,t,L,a);gl.drawArrays(gl.TRIANGLES,0,3)}
  if(set[2].w!==bw||set[2].h!==bh){drop(set[2]);set[2]=target(bw,bh);row=0}
  if(row===0){begun=now;probing=pass<4||pass%8===0;use(A,t,L,bw);sum=rest=ticks=0}
  let t0=0,t1=0;if(probing){gl.bindFramebuffer(gl.FRAMEBUFFER,null);t0=sync()}
  const h=Math.min(bh-row,Math.max(1,Math.ceil(bh*part)));gl.useProgram(A.p);gl.bindFramebuffer(gl.FRAMEBUFFER,set[2].f);gl.viewport(0,0,bw,bh);gl.enable(gl.SCISSOR_TEST);gl.scissor(0,row,bw,h);gl.drawArrays(gl.TRIANGLES,0,3);gl.disable(gl.SCISSOR_TEST);if(probing){t1=sync();sum+=t1-t0}row+=h;ticks++;
  const done=row>=bh;if(done){set=[set[1],set[2],set[0]];row=0;ready++;pass++;from=now;span=now-begun+M.tick;if(span>300)span=Math.max(300,span*.5)}
  gl.bindFramebuffer(gl.FRAMEBUFFER,out?.f??null);gl.viewport(0,0,bw,bh);gl.useProgram(X.p);gl.uniform1f(X.u.sc,bw/L.W);gl.uniform2f(X.u.VS,L.W,L.H);gl.uniform1f(X.u.K,ready?Math.min(1,(now-from)/span):1);
  gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,set[0].x);gl.activeTexture(gl.TEXTURE0);gl.bindTexture(gl.TEXTURE_2D,set[1].x);gl.uniform1i(X.u.B,0);gl.uniform1i(X.u.P,1);gl.drawArrays(gl.TRIANGLES,0,3);
  if(!probing)return;rest+=sync()-t1;if(!done)return;
  // sum е цената на целия кадър, rest – на постоянната работа (преливане). За ивиците остава каквото е свободно, но поне 40%.
  // Дробното q сменя само размера на следващия кадър; докато той стане готов, на екрана е предишният.
  const r=rest/ticks,B0=M.tick*(M.strip??M.use),free=Math.max(B0*.4,B0-r);whole1=whole1?whole1*.5+sum/(q*q)*.5:sum/(q*q);v.cost=sum/ticks+r;
  const longest=free*M.cap/M.tick,want=max*Math.min(1,Math.max(.2,Math.sqrt(longest/(whole1*max*max))));if(want<q*.9||want>q*1.1||want===max)q=want;
  part=Math.min(1,Math.max(.01,free/(whole1*q*q)));if(q===max&&whole1*q*q+r<=M.gaps.at(-1)*M.use*.85){tiled=false;v.cost=whole1*q*q;lv=M.gaps.length-1;slow=0}keep()}
 function use(P,t,L,w){gl.useProgram(P.p);const u=P.u,f=(n,...a)=>{if(u[n])gl['uniform'+a.length+'f'](u[n],...a)};f('t',t);f('sc',w/L.W);f('MX',L.moon);f('HL',spin.glow);if(u.TX){gl.activeTexture(gl.TEXTURE2);gl.bindTexture(gl.TEXTURE_2D,skinTex);gl.uniform1i(u.TX,2);gl.activeTexture(gl.TEXTURE0)}f('EA',earth.on?earth.r:0,rings[3].red);if(u.uE)gl.uniform1fv(u.uE,rings.map(r=>r.red));f('VS',L.W,L.H);f('H',...L.u([L.hero[0]+spin.at[0],L.hero[1]+spin.at[1]]));f('PL',...spin.pl.slice(0,4));f('J1',...L.j1);f('J2',...L.j2);
  gl.uniform2fv(u.uQ,L.rings.flatMap((r,i)=>L.u([r[0]+pull.at[i][0],r[1]+pull.at[i][1]])));if(u.uW)gl.uniform2fv(u.uW,pull.at.flatMap(([x,y])=>[x,-y]));f('TU',ride.z,ride.a,ride.tint,ride.twist);f('TV',...ride.rgb,ride.zoom);f('HS',spin.ph[6]*1.4,Math.max(...pull.s));if(u.uS)gl.uniform1fv(u.uS,pull.s);gl.uniform3fv(u.uC,rings.flatMap(r=>r.rgb));gl.uniform3fv(u.uL,rings.flatMap(r=>[r.v/100,r.brk,r.unk]))}
 return v}
