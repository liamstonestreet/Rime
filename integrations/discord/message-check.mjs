// Synthetic Material message groups: no Discord profile or theme files touched.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';
const require=createRequire(import.meta.url);
let playwright;try{playwright=require('playwright');}catch{if(!process.env.RIME_PLAYWRIGHT_MODULE)throw new Error('Install playwright or set RIME_PLAYWRIGHT_MODULE for browser checks.');playwright=require(process.env.RIME_PLAYWRIGHT_MODULE);}
const folder=fs.mkdtempSync(path.join(os.tmpdir(),'rime-message-joins-'));
const script=fileURLToPath(new URL('./sync-material.ps1',import.meta.url));
const theme=path.join(folder,'theme.css');
const browser=await playwright.chromium.launch({headless:true,channel:'msedge'});
try{
 const page=await browser.newPage();
 for(const radius of [0,70,200]){
  fs.writeFileSync(theme,`:root{--accent-hue:0;--accent-saturation:0%;--accent-lightness:50%;}
  .message_fixture{border-radius:var(--message-radius);background:rgba(20,30,40,.5);height:32px;}
  .message_fixture:not(.groupStart_fixture)::before,.message_fixture:not(.groupStart_fixture)::after{content:'';position:absolute;top:-10px;border:10px solid #123;}
  #app-mount .messageListItem_fixture{box-shadow:inset 0 5px black;}
  .messageListItem_fixture:has(> .message_fixture:not(.groupStart_fixture)){margin-top:-8px;} .message_fixture:not(.groupStart_fixture){margin-top:-4px;box-shadow:inset 0 8px black;} .media_fixture{border-radius:var(--media-radius);}`);
  execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',script,'-Once','-SkipAccent','-Roundedness',String(radius),'-ThemeFile',theme,'-AppearanceFile',path.join(folder,'missing.json'),'-PaletteFile',path.join(folder,'missing-palette.json'),'-LogFile',path.join(folder,'log')],{windowsHide:true,stdio:'pipe'});
  await page.setContent(`<style>${fs.readFileSync(theme,'utf8')}</style><div id="app-mount"><ol>
   <li class="messageListItem_fixture"><div id="first" class="message_fixture groupStart_fixture">First</div></li>
   <li class="messageListItem_fixture"><div id="middle" class="message_fixture">Middle</div></li>
   <li class="messageListItem_fixture"><div id="last" class="message_fixture">Last</div></li>
   <li class="divider_fixture">Date separator</li>
   <li class="messageListItem_fixture"><div id="single" class="message_fixture groupStart_fixture">Single<img class="media_fixture" id="media"></div></li>
  </ol></div>`);
  const corners=await page.evaluate(()=>Object.fromEntries(['first','middle','last','single'].map(id=>{const s=getComputedStyle(document.getElementById(id));return[id,[s.borderTopLeftRadius,s.borderTopRightRadius,s.borderBottomRightRadius,s.borderBottomLeftRadius].map(parseFloat)];})));
  const r=18*radius/100;
  assert.deepEqual(corners,{first:[r,r,0,0],middle:[0,0,0,0],last:[0,0,r,r],single:[r,r,r,r]});
  const seam=await page.evaluate(()=>{const a=document.querySelector('#first').getBoundingClientRect(),b=document.querySelector('#middle').getBoundingClientRect(),s=getComputedStyle(document.querySelector('#middle'));return{gap:b.top-a.bottom,border:s.borderTopWidth,padding:s.paddingTop,shadow:s.boxShadow};});
  assert.deepEqual(seam,{gap:0,border:'1px',padding:'4px',shadow:'none'},'Continuation seam must be 1px with text clearance and no overlapping glass');
  assert.equal(await page.locator('#middle').evaluate(e=>getComputedStyle(e,'::before').content),'none');
  assert.equal(await page.locator('#last').evaluate(e=>getComputedStyle(e,'::after').content),'none');
  assert.equal(await page.locator('.messageListItem_fixture').first().evaluate(e=>getComputedStyle(e).boxShadow),'none');
  assert.equal(await page.locator('#media').evaluate(e=>parseFloat(getComputedStyle(e).borderTopLeftRadius)),10*radius/100);
 }
 console.log('PASS: outer group corners at 0/70/200%, square internal joins, single messages/date boundaries, no overlapping continuation fillers or per-row rims, attachment rounding preserved.');
}finally{await browser.close();for(const file of fs.readdirSync(folder))fs.unlinkSync(path.join(folder,file));fs.rmdirSync(folder);}
