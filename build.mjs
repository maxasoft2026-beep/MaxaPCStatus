// Сглобяване: node build.mjs [--versiya 0.3.1] [--bez-testove] [--izhod папка] [--certum | --proben]   → тестове, програма, инсталатор и подпис.
// --certum: подписва и с Certum (tools/sign.ps1). Само когато кодът е публичен в GitHub, иначе Certum може да отнеме сертификата.
// --proben: пробна версия, подписана със собствения сертификат CN=MaxaSoft; не се публикува.
import {execFileSync as run} from 'node:child_process';import fs from 'node:fs';import path from 'node:path';import os from 'node:os';import {createHash} from 'node:crypto';
const root=import.meta.dirname,arg=n=>{const i=process.argv.indexOf(n);return i>0?process.argv[i+1]:null},has=n=>process.argv.includes(n);
const version=arg('--versiya')??fs.readFileSync(path.join(root,'Directory.Build.props'),'utf8').match(/<Version>(.*?)</)[1],out=path.resolve(arg('--izhod')??path.join(root,'dist')),dist=path.join(out,'MaxaPCStatus-'+version);
const sh=(c,a)=>run(c,a,{cwd:root,stdio:'inherit'});
if(!has('--bez-testove'))sh('dotnet',['test','tests/MaxaPCStatus.Core.Tests','-c','Release','-v','q']);
fs.rmSync(dist,{recursive:true,force:true});
sh('dotnet',['publish','src/MaxaPCStatus.App','-c','Release','-r','win-x64','--self-contained','false','-o',dist,'-v','q','-p:Version='+version]);
for(const f of fs.readdirSync(dist))if(/\.(pdb|xml)$/.test(f)||['x86','arm64'].includes(f))fs.rmSync(path.join(dist,f),{recursive:true});
// Пълните текстове на лицензите, които искат да вървят с програмата.
const license=(dir,pkg,ver,name)=>{fs.mkdirSync(path.join(dir,'licenses'),{recursive:true});fs.copyFileSync(path.join(os.homedir(),'.nuget/packages',pkg,ver,'LICENSE.txt'),path.join(dir,'licenses',name+'.txt'))};
license(dist,'microsoft.web.webview2','1.0.4443.33','Microsoft.Web.WebView2');
license(dist,'qrcoder','1.10.0','QRCoder');
// Подпис с Certum: нашите файлове, инсталаторите и програмите за премахване.
const proben=has('--proben'),certum=has('--certum')||proben,signer=path.join(root,'tools',proben?'sign-test.ps1':'sign.ps1'),sign=(...f)=>{if(certum)sh('powershell.exe',['-NoProfile','-ExecutionPolicy','Bypass','-File',signer,...f])},own=d=>fs.readdirSync(d).filter(f=>/^MaxaPCStatus.*\.(exe|dll)$/.test(f)).map(f=>path.join(d,f)),signIscc=certum?['/DSign',`/Scertum=powershell.exe -NoProfile -ExecutionPolicy Bypass -File $q${signer}$q $f`]:[];
sign(...own(dist));
// Езиците на инсталатора: един ред и три текста за всеки, от преводите на програмата.
const www=path.join(root,'src/MaxaPCStatus.App/www/i18n'),J=f=>JSON.parse(fs.readFileSync(path.join(www,f+'.json'),'utf8')),ISL={en:'compiler:Default.isl',de:'German',fr:'French',es:'Spanish',it:'Italian',pt:'Portuguese',pl:'Polish',nl:'Dutch',ru:'Russian',tr:'Turkish',bg:'Bulgarian',cs:'Czech',hu:'Hungarian',sv:'Swedish','pt-BR':'BrazilianPortuguese',ja:'Japanese',ko:'Korean','zh-CN':'ChineseSimplified'};
const langs=Object.keys(J('langs')),id=l=>l.replace('-','_'),isl=l=>l==='en'?ISL.en:ISL[l]?`compiler:Languages\\${ISL[l]}.isl`:path.join(root,'installer','lang',l+'.isl'),esc=t=>t.replaceAll('%','%%').replaceAll('\n','%n'),langFile=path.join(out,'ezici.iss');
fs.writeFileSync(langFile,'\ufeff[Languages]\n'+langs.map(l=>`Name: "${id(l)}"; MessagesFile: "${isl(l)}"\n`).join('')+'\n[CustomMessages]\n'+langs.flatMap(l=>{const t=J(l);return[['NeedDotNet','setup.needDotNet'],['NeedWebView','setup.needWebView'],['StartApp','setup.start']].map(([m,k])=>`${id(l)}.${m}=${esc(t[k])}\n`)}).join(''));
const L=process.env.LOCALAPPDATA,P=process.env['ProgramFiles(x86)'],iscc=[7,6].flatMap(v=>[`${L}\\Programs\\Inno Setup ${v}\\ISCC.exe`,`${P}\\Inno Setup ${v}\\ISCC.exe`]).find(f=>fs.existsSync(f));
if(!iscc)throw new Error('Няма Inno Setup');
// Услугата е отделен инсталатор вътре в програмата: само тя иска администратор.
const PAWN='1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032',sha=createHash('sha256').update(fs.readFileSync(path.join(root,'installer/PawnIO_setup.exe'))).digest('hex');
if(sha!==PAWN)throw new Error('PawnIO_setup.exe не е официалният');
const svc=path.join(out,'usluga-'+version);fs.rmSync(svc,{recursive:true,force:true});
sh('dotnet',['publish','src/MaxaPCStatus.Service','-c','Release','-r','win-x64','--self-contained','false','-o',svc,'-v','q','-p:Version='+version]);
license(svc,'hidsharp','2.6.4','HidSharp');
sign(...own(svc));
sh(iscc,['/Q',...signIscc,'/DAppVersion='+version,'/DDistDir='+svc,'/O'+path.join(dist,'usluga'),'installer\\MaxaPCStatus-Service.iss']);
sh(iscc,['/Q',...signIscc,'/DLangFile='+langFile,'/DAppVersion='+version,'/DDistDir='+dist,'/O'+out,'installer\\MaxaPCStatus.iss']);
const setup=path.join(out,`MaxaPCStatus-Setup-${version}.exe`);
// Папката с тайния ключ за обновленията е извън хранилището: пише се в tools/klyuch.local или в MAXA_UPDATE_KEY_DIR.
const local=path.join(root,'tools','klyuch.local'),keyDir=process.env.MAXA_UPDATE_KEY_DIR??(fs.existsSync(local)?fs.readFileSync(local,'utf8').trim():null);
if(keyDir)sh('dotnet',['run','--project','tools/Podpis','-c','Release','--','podpishi',setup,version,keyDir]);else console.log('No update key: the installer has no .sig file.');
console.log(setup,fs.statSync(setup).size);
