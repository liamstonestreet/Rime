// Real Chromium cascade/render checks with synthetic Discord structure only.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';
const require=createRequire(import.meta.url);
let playwright;
try{playwright=require('playwright');}catch(error){if(process.env.RIME_PLAYWRIGHT_MODULE)playwright=require(process.env.RIME_PLAYWRIGHT_MODULE);else throw error;}
const directory=fs.mkdtempSync(path.join(os.tmpdir(),'rime-discord-glass-'));
const script=fileURLToPath(new URL('./sync-material.ps1',import.meta.url));
const theme=path.join(directory,'theme.css'),glass=path.join(directory,'glass.json');
const base=`:root,.theme-dark,.theme-light{--accent-hue:200;--accent-saturation:60%;--accent-lightness:55%;--app-bg:#15191e;--main-alt:#20242a;--chat-color:#242831;--message-color:#343c48;--main-textarea-color:#383d48;color:#eee;font:15px sans-serif;}
 html,body,#app-mount{margin:0;width:100%;height:100%;}#app-mount{display:flex;}nav{width:220px;padding:24px;background:var(--main-alt);}article{flex:1;padding:28px;background:var(--chat-color);}header{font-size:24px;margin-bottom:28px;}p{background:var(--message-color);padding:20px;border-radius:18px;}input{width:90%;margin-top:24px;background:var(--main-textarea-color);padding:16px;color:inherit;border:0;border-radius:18px;}a{display:block;padding:14px;color:inherit;} .theme-light{color:#171b24;} img{width:40px;height:40px;}`;
const browser=await playwright.chromium.launch({headless:true,channel:'msedge'});
try{
 const page=await browser.newPage({viewport:{width:1100,height:650}});
 await page.route('**/*',route=>route.abort());
 const image=await page.evaluate(()=>{const c=document.createElement('canvas');c.width=600;c.height=400;const g=c.getContext('2d');const gradient=g.createLinearGradient(0,0,600,400);gradient.addColorStop(0,'#6fa192');gradient.addColorStop(.5,'#455a7c');gradient.addColorStop(1,'#a67c65');g.fillStyle=gradient;g.fillRect(0,0,600,400);return c.toDataURL('image/jpeg');});
 const noise=await page.evaluate(()=>{const c=document.createElement('canvas');c.width=c.height=64;const g=c.getContext('2d'),pixels=g.createImageData(64,64);for(let i=0;i<pixels.data.length;i+=4){const n=(i*731)%256;pixels.data[i]=pixels.data[i+1]=pixels.data[i+2]=n;pixels.data[i+3]=3;}g.putImageData(pixels,0,0);return c.toDataURL();});
 fs.writeFileSync(theme,base);
 function sync(style,tint=55){fs.writeFileSync(glass,JSON.stringify({style,tint,tone:'#20362e',image,noise}));execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',script,'-Once','-SkipAccent','-Roundedness','100','-GlassFile',glass,'-ThemeFile',theme,'-AppearanceFile',path.join(directory,'absent.json'),'-LogFile',path.join(directory,'sync.log')]);return fs.readFileSync(theme,'utf8');}
 for(const style of ['frost','liquid'])for(const mode of ['theme-dark','theme-light'])for(const tint of [10,55,90]){
  const css=sync(style,tint);
  await page.setContent(`<style>${css}</style><div id="app-mount" class="${mode}"><nav class="privateChannels_fixture"><header>Discord</header><a>Friends</a><a>Saved messages</a></nav><article class="chat_fixture"><header>Rime material preview</header><p class="messageListItem_fixture">Wallpaper-backed glass. Message text stays fully opaque.</p><p class="messageListItem_fixture">Readability is separate from wallpaper blur.</p><input class="channelTextArea_fixture" value="Write a message"></article></div>`);
  const result=await page.evaluate(()=>({background:getComputedStyle(document.querySelector('#app-mount')).backgroundImage,chat:getComputedStyle(document.querySelector('article')).backgroundColor,text:getComputedStyle(document.querySelector('p')).opacity,filter:getComputedStyle(document.querySelector('p')).backdropFilter,rim:getComputedStyle(document.querySelector('p')).boxShadow,inputRim:getComputedStyle(document.querySelector('input')).boxShadow,radius:getComputedStyle(document.querySelector('p')).borderRadius}));
  assert(result.background.includes('data:image/jpeg;base64,'));assert.equal(result.chat,'rgba(0, 0, 0, 0)');assert.equal(result.text,'1');assert.equal(result.filter,'none');assert.equal(result.radius,'18px');assert.equal(result.rim,'none');assert.equal(result.inputRim==='none',style==='frost');
  if(style==='liquid'&&mode==='theme-dark'&&tint===55)await page.screenshot({path:path.join(path.dirname(script),'glass-preview.png')});
 }
 const original=sync('material');assert(!original.includes('Rime glass:'));assert(original.includes('Rime roundedness:'));
 console.log('PASS: frost/liquid, dark/light, 10/55/90% tint, wallpaper rendering, opaque text, glass rims, no per-message blur and Material restoration. No Discord accessed.');
}finally{await browser.close();for(const file of fs.readdirSync(directory))fs.unlinkSync(path.join(directory,file));fs.rmdirSync(directory);}
