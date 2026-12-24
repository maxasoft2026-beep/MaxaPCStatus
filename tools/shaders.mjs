// Прави шейдърите на програмата от одобрените .html снимки: node tools/shaders.mjs "<папка със снимките>"
import fs from 'node:fs';import path from 'node:path';
const dir=process.argv[2],out=path.join(import.meta.dirname,'../src/MaxaPCStatus.App/www/shaders');
const src=p=>fs.readFileSync(path.join(dir,fs.readdirSync(dir).find(f=>f.startsWith(p)&&f.endsWith('.html'))),'utf8').match(/<script id="f" type="x">([\s\S]*?)<\/script>/)[1].trim();
const sub=(s,list)=>{for(const [a,b] of list){if(!s.includes(a))throw new Error('missing: '+a.slice(0,90));s=s.replace(a,()=>b)}return s};
const pick=v=>[0,1,2,3,4].map(i=>`id<${i}.5?${v(i)}:`).join('')+v(5);
const U=`precision highp float;uniform float t,sc,MX;uniform vec2 VS,H,J1,J2,uQ[6];uniform vec3 uC[6],uL[6];
vec3 colr(float id){return ${pick(i=>`uC[${i}]`)};}
float load(float id){return ${pick(i=>`uL[${i}].x`)};}
float brk(float id){return ${pick(i=>`uL[${i}].y`)};}
float unk(float id){return ${pick(i=>`uL[${i}].z`)};}`;
const cut=(s,a,b)=>{const i=s.indexOf(a),j=s.indexOf(b,i);if(i<0||j<0)throw new Error('cut '+a);return [s.slice(0,i),s.slice(i,j),s.slice(j)]};
const oldC=/vec3 colr\(float id\)\{.*?\}\s*float load\(float id\)\{.*?\}/s;
const fade=/if\(u\.y<-4\d0\.\)c\*=mix\(.*?u\.y\)\);/;
const must=(s,re,b)=>{if(!re.test(s))throw new Error('re '+re);return s.replace(re,()=>b)};

let p=must(must(src('5_'),oldC,''),fade,'');
p=sub(p,[['precision highp float;uniform float t,sc;',U],
['const vec3 HC=vec3(0.,3.77,0.);','#define HC vec3(H/122.,0.)'],
['float c=clamp(floor(p.x/2.7+.5),-1.,1.),r=p.y>-.93?0.:1.;','vec2 g0=uQ[1]/122.;float gy=uQ[4].y/122.;float c=clamp(floor((p.x-g0.x)/2.7+.5),-1.,1.),r=p.y>(g0.y+gy)*.5?0.:1.;'],
['lq=p-vec3(c*2.7,r<.5?.287:-2.156,0.);','lq=p-vec3(g0.x+c*2.7,r<.5?g0.y:gy,0.);'],
['float cut=-1.;if(lid>3.5&&lid<4.5){','float cut=-1.,bk=brk(lid);if(bk>.01){'],
['q.z+=(k-.5)*.5;q.xy*=1.-(k-.3)*.13;cut=(.10-min(f,1.-f))*.75;','q.z+=(k-.5)*.5*bk;q.xy*=1.-(k-.3)*.13*bk;cut=(.10*bk-min(f,1.-f))*.75;'],
['.012*sin(lang*2.*PI*48.)','.012*clamp(sc*2.5-.3,0.,1.)*sin(lang*2.*PI*48.)'],['else c=vec3(1.,.4,.75)*1.8;return','else c=vec3(1.,.4,.75)*1.8;if(m.y<2.5&&length(p-HC)>2.2)c=mix(c,vec3(dot(c,vec3(.33)))*.7,unk(id));return'],
['lid>3.5&&lid<4.5?.75+.35*sin','brk(lid)>.5?.75+.35*sin'],
['vec3(-.265,.335,1.)','vec3(MX,.335,1.)'],
['gl_FragCoord.xy/sc-vec2(500.,750.)','gl_FragCoord.xy/sc-VS*.5'],['q=u/vec2(500.,750.)','q=u/(VS*.5)']]);
fs.writeFileSync(out+'/portal.glsl',p);

let c=sub(src('4_'),[['precision highp float;uniform float t;',U],
['float id,vec3 A,vec3 B,vec2 L,vec3 col){','float id,vec3 A,vec3 B,vec2 L,float bk,vec3 col){'],
['float v;if(id==5.){v=1.-abs(fb(q*3.+id)*2.-1.);col=mix(vec3(.05,.01,.03),vec3(1.,.16,.12),smoothstep(.86,.99,v))+vec3(1.,.7,.4)*smoothstep(.965,1.,v);}\nelse{v=','float v=0.;vec3 lava=vec3(0);if(bk>.01){v=1.-abs(fb(q*3.+id)*2.-1.);lava=mix(vec3(.05,.01,.03),vec3(1.,.16,.12),smoothstep(.86,.99,v))+vec3(1.,.7,.4)*smoothstep(.965,1.,v);}\n{v='],
['col=mix(A*.35,B,smoothstep(.25,.75,v));}','col=mix(mix(A*.35,B,smoothstep(.25,.75,v)),lava,bk);}'],
['gl_FragCoord.xy-vec2(500.,700.)','gl_FragCoord.xy/sc-VS*.5-H']]);
{const [a,,z]=cut(c,'vec2 q=gl_FragCoord.xy;','c=1.-exp(');c=a+'for(int i=0;i<6;i++){vec2 q=u+H-uQ[i];if(dot(q,q)<40000.)c=planet(q,float(i),uC[i]*.62,mix(uC[i],vec3(1.),.42),normalize(H-uQ[i])*.95,uL[i].y,c);}\n'+z}
c=must(c,/c\*=q\.y<235\..*?;/,'');fs.writeFileSync(out+'/cosmos.glsl',c);

const enc='gl_FragColor=vec4(sqrt(min(c,vec3(4.))*.25)+(h(vec3(gl_FragCoord.xy,1.))-.5)*.008,1.);}';
const loopHead='float k=float(i),cx=mod(k,3.)-1.,ry=k<2.5?35.:-263.;vec2 v=u-vec2(cx*329.4,ry);';
function split(s,name,bgSubs,loopSubs){s=must(must(s,oldC,''),fade,'');s=sub(s,[['precision highp float;uniform float t,sc;',U]]);
 const [bg,loop,tone]=cut(s,'for(int i=0;i<6;i++){float k=float(i),cx','c=c*(2.51');
 fs.writeFileSync(out+`/${name}.glsl`,sub(bg,bgSubs)+enc);
 const lib=s.slice(s.indexOf('#define PI'),s.indexOf('mat2 R(float a)'));
 return U+'uniform sampler2D B;\n'+lib+'void main(){vec2 u=gl_FragCoord.xy/sc-VS*.5;vec3 c=texture2D(B,gl_FragCoord.xy/(VS*sc)).rgb;c=c*c*4.;\n'+sub(loop,[[loopHead,'float k=float(i);vec2 v=u-uQ[i];'],['L=load(k)','L=uL[i].x'],['vec3 C=colr(k);','vec3 C=uC[i];float bk=uL[i].y;'],['bool bad=k>3.5&&k<4.5;','bool bad=bk>.02;'],...loopSubs])+tone}
const frag=[['gl_FragCoord.xy/sc-vec2(500.,750.)','gl_FragCoord.xy/sc-VS*.5']];
fs.writeFileSync(out+'/tunnel_rings.glsl',split(src('6_'),'tunnel',[...frag,['(u-vec2(0.,460.))/520.','(u-H)/520.'],['smoothstep(120.,-120.,u.y)*smoothstep(900.,300.,abs(u.x))','smoothstep(250.,650.,length(u-H))']],
 [['-.4)*30.;gap=smoothstep(.05,.13,min(f,1.-f));','-.4)*30.*bk;gap=mix(1.,smoothstep(.05,.13,min(f,1.-f)),bk);'],['if(bad)pud=vec3(.09,.0,.02)+C*.10*pow(fb(vec3(v*.05,t)),2.);','if(bad)pud=mix(pud,vec3(.09,.0,.02)+C*.10*pow(fb(vec3(v*.05,t)),2.),bk);'],['c=mix(c,met+C*.12,m)','c=mix(c,(met+C*.12)*(an<L?1.:.4),m)']]));
const sea=[...frag,['float Y=(u.y+750.)/1500.','float Y=u.y/VS.y+.5'],['vec2(-395.,520.)','J1'],['vec2(385.,560.)','J2'],['u-vec2(0.,455.)','u-H'],
 ['u.y<130.?mix(.38,1.,smoothstep(-60.,130.,u.y)):1.','u.y<H.y-325.?mix(.38,1.,smoothstep(H.y-515.,H.y-325.,u.y)):1.']];
let rings;for(const [f,n] of [['7_','ocean'],['71_','manta'],['72_','nautilus'],['73_','whale']])rings=split(src(f),n,sea,[['-.25)*58.;','-.25)*58.*bk;']]);
fs.writeFileSync(out+'/ocean_rings.glsl',rings);
console.log(fs.readdirSync(out).join(' '));
