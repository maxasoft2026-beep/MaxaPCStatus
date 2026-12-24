let map={},loc='en';
const file=async l=>(await fetch(`i18n/${l}.json`)).json();
// Липсва ли превод, показва се английският текст.
export async function loadLanguage(l){loc=l;map={...await file('en'),...l==='en'?{}:await file(l)};document.documentElement.lang=l}
export const order=(a,b)=>a.localeCompare(b,loc);
const num=(v,d)=>new Intl.NumberFormat(loc,{minimumFractionDigits:d,maximumFractionDigits:d}).format(v);
export const pct=v=>Math.round(v)+'%';
export const fix=num;
export function bytes(b){const u=['b','kb','mb','gb','tb'];let i=0;while(b>=1000&&i<4){b/=1024;i++}return num(b,i<3||b>=100?0:1)+' '+T('unit.'+u[i])}
export const speed=b=>bytes(b)+T('unit.s');
let unit='bit';export const setUnit=u=>{unit=u};
export function bits(b){if(unit==='byte'){b/=8;return b>=1e9?num(b/1e9,1)+' '+T('unit.gbyte'):b>=1e6?num(b/1e6,b<1e7?1:0)+' '+T('unit.mbyte'):num(b/1e3,0)+' '+T('unit.kbyte')}return b>=1e9?num(b/1e9,1)+' '+T('unit.gbit'):b>=1e6?num(b/1e6,b<1e7?1:0)+' '+T('unit.mbit'):num(b/1e3,0)+' '+T('unit.kbit')}
const format={used:bytes,total:bytes,free:bytes,bps:bits};
export function T(k,a){return (map[k]??k).replace(/\{(\w+)\}/g,(_,n)=>{const v=a?.[n];return v==null?'':format[n]&&typeof v==='number'?format[n](v):v})}
