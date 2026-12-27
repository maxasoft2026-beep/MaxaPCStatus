// Прави www/img/planeti.jpg – повърхностите на планетите за „Космос“. Пуска се само при промяна в тях: python tools/planeti.py
// Сметнати в шейдъра, те го правеха бавен за подготовка (десетки секунди) и тежък за слаби компютри.
import {writeFileSync} from 'node:fs';
const fr=x=>x-Math.floor(x),mix=(a,b,k)=>a+(b-a)*k,cl=x=>x<0?0:x>1?1:x,ss=(a,b,x)=>{x=cl((x-a)/(b-a));return x*x*(3-2*x)},m3=(a,b,k)=>[mix(a[0],b[0],k),mix(a[1],b[1],k),mix(a[2],b[2],k)];
const h=(x,y,z)=>{x=fr(x*.3183+.1)*17;y=fr(y*.3183+.1)*17;z=fr(z*.3183+.1)*17;return fr(x*y*z*(x+y+z))};
function n(x,y,z){const i=Math.floor(x),j=Math.floor(y),l=Math.floor(z);x-=i;y-=j;z-=l;x*=x*(3-2*x);y*=y*(3-2*y);z*=z*(3-2*z);
 return mix(mix(mix(h(i,j,l),h(i+1,j,l),x),mix(h(i,j+1,l),h(i+1,j+1,l),x),y),mix(mix(h(i,j,l+1),h(i+1,j,l+1),x),mix(h(i,j+1,l+1),h(i+1,j+1,l+1),x),y),z)}
function fb(x,y,z){let a=.5,s=0;for(let i=0;i<5;i++){s+=a*n(x,y,z);x=x*2.03+7.1;y=y*2.03+7.1;z=z*2.03+7.1;a*=.5}return s}
// Реда на клетките: 0 Сатурн, 1 Юпитер, 2 Венера, 3 Земя, 4 Марс, 5 Нептун, 6 сивата извънземна, 7 облаците на Земята.
const SKIN=[
 (x,y,z)=>{const e=fb(x*1.5,y*5,z*1.5);let c=m3([.55,.39,.20],[.92,.77,.50],.5+.5*Math.sin(y*11+e*1.4));c=m3(c,[.80,.64,.40],.35+.35*Math.sin(y*29+e));const k=mix(1,.65,ss(.65,1,Math.abs(y)));return c.map(v=>v*k)},
 (x,y,z,a)=>{const e=fb(x*2.6,y*7,z*2.6);let c=m3([.46,.20,.09],[.92,.78,.60],ss(-.6,.6,Math.sin(y*13+(e-.5)*4)));c=m3(c,[.70,.43,.26],ss(.5,.75,fb(x*4,y*15,z*4))*.6);const d=Math.hypot(a*1.7,(y+.42)*3.8);c=m3(c,[.95,.85,.72],(1-ss(0,.2,Math.abs(d-.68)))*.75);return m3(c,[.72,.14,.05],1-ss(.42,.62,d))},
 (x,y,z)=>{const q=fb(x*1.6,y*3,z*1.6)*2.2,e=fb(x*1.4+q,y*4.5+q*.6-Math.abs(y)*1.5,z*1.4+q),c=m3([.62,.44,.20],[.98,.90,.66],ss(.28,.68,e));return m3(c,[1,.97,.86],ss(.6,.8,fb(x*2.4+q,y*8,z*2.4))*.5)},
 (x,y,z)=>{const e=fb(x*1.55+3.1,y*1.55+3.1,z*1.55+3.1)+.22*fb(x*5+9,y*5+9,z*5+9),sea=m3([.01,.07,.30],[.03,.28,.55],ss(.42,.58,e)),dry=m3([.05,.27,.06],[.42,.32,.12],ss(.35,.65,fb(x*3+20,y*3+20,z*3+20)));return m3(m3(sea,dry,ss(.565,.6,e)),[.85,.92,1],ss(.84,.92,Math.abs(y)+.12*(fb(x*6,y*6,z*6)-.5)))},
 (x,y,z)=>{const e=fb(x*2.1+4,y*2.1+4,z*2.1+4),f=fb(x*6+1,y*6+1,z*6+1),k=.72+.55*f;return m3(m3([.24,.08,.04],[.80,.34,.14],ss(.36,.58,e)).map(v=>v*k),[.95,.92,.90],ss(.86,.93,Math.abs(y)+.12*(f-.5)))},
 (x,y,z,a)=>{let c=m3([.03,.10,.46],[.14,.40,.92],ss(.25,.75,fb(x*1.6+2,y*6+2,z*1.6+2)));c=m3(c,[.02,.06,.28],(1-ss(.35,.6,Math.hypot(a*1.8,(y-.35)*4)))*.8);return m3(c,[.85,.92,1],ss(.62,.8,fb(x*2+8,y*13+8,z*2+8))*.7)},
 (x,y,z)=>{const a=fb(x*1.7,y*1.7,z*1.7),b=fb(x*2.6+a*3.2,y*2.6+a*3.2,z*2.6+a*3.2),k=.8+.35*Math.sin(a*34);return m3(m3([.13,.14,.16],[.56,.58,.61],ss(.25,.72,b)).map(v=>v*k),[.05,.055,.07],ss(.93,.995,1-Math.abs(b*2-1))*.8)},
 (x,y,z)=>{const q=fb(x*3,y*3,z*3)*1.3,v=ss(.55,.78,fb(x*2.2+q,y*4.2+q,z*2.2+q))*.75;return [v,v,v]}];
const W=1024,H=512,o=new Uint8Array(W*2*H*4*3);
 for(let c=0;c<8;c++)for(let j=0;j<H;j++){const v=(j+.5)/H*Math.PI,y=Math.cos(v),s=Math.sin(v);let p=((c>>1)*H+j)*W*6+(c&1)*W*3;
  for(let i=0;i<W;i++,p+=3){const a=((i+.5)/W-.5)*2*Math.PI,r=SKIN[c](Math.sin(a)*s,y,Math.cos(a)*s,a);for(let q=0;q<3;q++)o[p+q]=cl(r[q])*255+.5}}
writeFileSync(process.argv[2],o);
