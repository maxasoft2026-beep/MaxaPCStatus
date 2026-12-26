// Видовете с видеокарта. Фонът се рисува с по-малко точки, порталите – с повече; качеството се нагажда към мереното време за кадър.
import {rings} from './model.js';import {spin,pull,ride} from './views2d.js';
const text=f=>fetch(`shaders/${f}.glsl`).then(r=>r.text());
const NAMES=['t','sc','MX','VS','H','J1','J2','uQ[0]','uC[0]','uL[0]','B','PL','uS[0]','HS','TU','TV'];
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
// max е част от истинските точки на екрана: 1 значи точка в точка. Ако видеокартата не смогва, първо се разреждат кадрите и чак после пада остротата.
export const MOTION={auto:{use:.38,max:1,gaps:[33,50,66],flat:50},eco:{use:.15,max:.6,gaps:[66],flat:100},high:{use:.8,max:1,gaps:[33],flat:33},off:{use:1,max:1,gaps:[40],flat:50}};
// Телефоните имат по 3 и повече точки на единица; над 2,5 разликата не се вижда, а батерията се хаби.
export const sharp=()=>Math.min(devicePixelRatio||1,2.5);
const last=new Map();
export async function glView(canvas,bg,over){if(!context(canvas))throw new Error('no webgl');const A=await program(bg),B=await program(over??'up');
 let q=last.get(bg)??.3,n=0,lv=0,tex=null,fb=null,tw=0,th=0;const px=new Uint8Array(4);
 const v={cost:0,get quality(){return q},gap:33,
 frame(t,L,cw,ch,mode){const M=MOTION[mode];lv=Math.min(lv,M.gaps.length-1);v.gap=M.gaps[lv];const ms=v.gap*M.use;const dpr=sharp(),max=M.max*dpr;if(mode==='off'&&n===0)q=max;q=Math.min(q,max);const bw=Math.max(8,Math.round(cw*q)),bh=Math.max(8,Math.round(ch*q)),rq=Math.min(dpr,q*2.2),w=B?Math.round(cw*rq):bw,h=B?Math.round(ch*rq):bh;
  if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h}
  if(B&&(tw!==bw||th!==bh)){if(!tex){tex=gl.createTexture();fb=gl.createFramebuffer()}gl.bindTexture(gl.TEXTURE_2D,tex);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,bw,bh,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
   for(const [a,b] of [[gl.TEXTURE_MIN_FILTER,gl.LINEAR],[gl.TEXTURE_MAG_FILTER,gl.LINEAR],[gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE],[gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE]])gl.texParameteri(gl.TEXTURE_2D,a,b);
   gl.bindFramebuffer(gl.FRAMEBUFFER,fb);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,tex,0);tw=bw;th=bh}
  n++;const probe=n===2||n===5||n===8||n===12||n===16||n===22||n%40===0;let t0=0;
  if(probe){gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);t0=performance.now()}
  gl.bindFramebuffer(gl.FRAMEBUFFER,B?fb:null);gl.viewport(0,0,bw,bh);use(A,t,L,bw);gl.drawArrays(gl.TRIANGLES,0,3);
  if(B){gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.viewport(0,0,w,h);use(B,t,L,w);if(!over)gl.uniform2f(B.u.H,bw,bh);gl.bindTexture(gl.TEXTURE_2D,tex);gl.uniform1i(B.u.B,0);gl.drawArrays(gl.TRIANGLES,0,3)}
  if(probe){gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);const c=performance.now()-t0;if(n>2){v.cost=v.cost?v.cost*.4+c*.6:c;const k=Math.sqrt(ms/Math.max(v.cost,.5));if(k<.88||k>1.25){const nq=Math.min(max,Math.max(.16,q*Math.min(1.5,Math.max(.5,k))));if(nq!==q){v.cost*=(nq/q)**2;q=nq;last.set(bg,q)}}if(q<.7*max&&lv<M.gaps.length-1)lv++;else if(q>.97*max&&k>1.3&&lv>0)lv--}}},
 dispose(){if(tex){gl.deleteTexture(tex);gl.deleteFramebuffer(fb)}}};
 function use(P,t,L,w){gl.useProgram(P.p);const u=P.u,f=(n,...a)=>{if(u[n])gl['uniform'+a.length+'f'](u[n],...a)};f('t',t);f('sc',w/L.W);f('MX',L.moon);f('VS',L.W,L.H);f('H',...L.u([L.hero[0]+spin.at[0],L.hero[1]+spin.at[1]]));f('PL',...spin.pl.slice(0,4));f('J1',...L.j1);f('J2',...L.j2);
  gl.uniform2fv(u.uQ,L.rings.flatMap((r,i)=>L.u([r[0]+pull.at[i][0],r[1]+pull.at[i][1]])));f('TU',ride.z,ride.a,ride.tint,ride.twist);f('TV',...ride.rgb,ride.zoom);f('HS',spin.ph[6]*1.4,Math.max(...pull.s));if(u.uS)gl.uniform1fv(u.uS,pull.s);gl.uniform3fv(u.uC,rings.flatMap(r=>r.rgb));gl.uniform3fv(u.uL,rings.flatMap(r=>[r.v/100,r.brk,r.unk]))}
 return v}
