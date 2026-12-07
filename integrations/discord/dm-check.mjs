// Browser cascade checks for generated CSS, with synthetic DM markup only.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {createRequire} from 'node:module';
import {execFileSync} from 'node:child_process';
const require=createRequire(import.meta.url);
let playwright;
try{playwright=require('playwright');}catch(error){if(process.env.RIME_PLAYWRIGHT_MODULE)playwright=require(process.env.RIME_PLAYWRIGHT_MODULE);else throw new Error('Install Playwright (npm install --no-save playwright) or set RIME_PLAYWRIGHT_MODULE to its module path.',{cause:error});}
const folder=fs.mkdtempSync(path.join(os.tmpdir(),'rime-dm-css-'));
const picture='data:image/svg+xml,'+encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32"><rect width="32" height="32" fill="#45b7a5"/></svg>');
const theme=path.join(folder,'fixture.css'),script=fileURLToPath(new URL('./sync-material.ps1',import.meta.url));
let browser;
try{
 browser=await playwright.chromium.launch({headless:true,channel:'msedge'});
 const page=await browser.newPage();
 await page.route('**/*',route=>route.abort());
 for(const radius of [0,55,100,200]){
  fs.writeFileSync(theme,`:root { --accent-hue: 1; --accent-saturation: 2%; --accent-lightness: 3%; }
   .density-cozy .privateChannels_changed { --channel-radius:24px; }
   .density-default .privateChannels_changed { --channel-radius:21px; }
   .density-compact .privateChannels_changed { --channel-radius:20px; }
   .channel_changed,.interactive_changed,.interactiveSelected_old,.link_changed { display:block; width:280px; height:44px; border-radius:30px; }
   .interactive_changed:hover,.interactiveSelected_old { border-radius:40px !important; background:rgb(50,60,70); }
   .avatar_changed,.serverIcon_changed { width:32px; height:32px; border-radius:50%; }
   .interactive_outside { border-radius:19px; }
   .settingsTab,.settingsTab:hover,.settingsTab[aria-selected=true],.selectedBackground_fixture { display:block; width:200px; height:40px; border-radius:30px !important; }
   .settingsTab:hover { background:rgb(60,70,80); }`);
  execFileSync('powershell.exe',['-NoProfile','-ExecutionPolicy','Bypass','-File',script,'-Once','-SkipAccent','-Roundedness',String(radius),'-PaletteFile',path.join(folder,'missing.json'),'-AppearanceFile',path.join(folder,'missing-settings.json'),'-ThemeFile',theme,'-LogFile',path.join(folder,'sync.log')],{stdio:'pipe',windowsHide:true});
  const css=fs.readFileSync(theme,'utf8');
  for(const [density,base] of [['cozy',24],['default',21],['compact',20]])for(const mode of ['theme-dark','theme-light']){
   await page.setContent(`<style>${css}</style><main class="${mode} density-${density}">
    <nav class="privateChannels_changed"><div class="channel_changed" id="row"><a class="interactive_changed link_changed" href="/channels/@me/123" id="hover">DM</a></div><a class="interactiveSelected_old" id="selected" href="/channels/@me/456">Selected DM</a><img class="avatar_changed" id="avatar" src="${picture}"></nav>
    <nav data-list-id="private-channels"><a href="/channels/@me/789" id="fallback">DM with changed classes</a></nav>
    <section class="standardSidebarView_changed"><div class="sidebarRegion_changed"><div class="side__changed" role="tablist"><button class="item__changed settingsTab" id="settingsHover" role="tab">Account</button><button class="item__changed settingsTab" id="settingsSelected" role="tab" aria-selected="true">Appearance<span class="selectedBackground_fixture" id="settingsHighlight"></span></button></div></div></section>
    <section class="sidebar_changed"><div class="navScroller_changed"><nav class="nav_changed"><button class="item_changed settingsTab" id="settingsV2">Settings v2</button></nav></div></section>
    <section class="modalContent_changed"><aside class="sidebar_alternate"><nav class="nav_alternate"><button class="item_alternate settingsTab" id="settingsModal">Settings modal</button></nav></aside></section>
    <div role="tablist"><button class="settingsTab" role="tab" id="outsideTab">Unrelated tab</button></div>
    <nav data-list-id="guildsnav"><div class="listItem_changed"><div class="wrapper_changed" id="guildWrapper" style="width:40px;height:40px;overflow:hidden"><img class="icon_changed" id="guildPicture" src="${picture}" style="width:40px;height:40px"></div><span id="guildBadge" style="border-radius:50%">2</span></div></nav>
    <svg width="40" height="40" viewBox="0 0 32 32"><defs><mask id="svg-mask-avatar-status-fixture"><rect id="maskBase" fill="white" width="32" height="32" rx="16" ry="16"/><circle id="maskHole" fill="black" cx="27" cy="27" r="6"/></mask><mask id="svg-mask-avatar-circle-fixture"><circle id="circleBase" fill="white" cx="16" cy="16" r="16"/><circle fill="black" cx="27" cy="27" r="6"/></mask></defs><foreignObject id="avatarMask" x="0" y="0" width="32" height="32" mask="url(#svg-mask-avatar-status-fixture)"><img class="avatar_changed" src="${picture}"/></foreignObject><circle id="statusDot" fill="orange" cx="27" cy="27" r="4"/></svg>
    <div class="interactive_outside" id="outside"></div><div class="serverIcon_changed" id="server"></div></main>`);
   await page.locator('#hover').hover();
   const result=await page.evaluate(()=>Object.fromEntries(['row','hover','selected','fallback','avatar','server','outside'].map(id=>[id,getComputedStyle(document.getElementById(id)).borderTopLeftRadius])));
   for(const id of ['row','hover','selected','fallback'])assert.ok(Math.abs(parseFloat(result[id])-base*radius/100)<.01,`${id}: ${mode}/${density}/${radius}% → ${result[id]}`);
   assert.ok(Math.abs(parseFloat(result.avatar)-radius*.5)<.01,'Avatar rounding must scale relative to its own size');assert.equal(result.server,'50%');
   for(const id of ['guildWrapper','guildPicture'])assert.ok(Math.abs(parseFloat(await page.locator('#'+id).evaluate(node=>getComputedStyle(node).borderTopLeftRadius))-radius*.5)<.01,'Server pictures and wrappers must share rounding');
   assert.equal(await page.locator('#guildBadge').evaluate(node=>getComputedStyle(node).borderTopLeftRadius),'50%');
   assert.equal(await page.locator('#maskBase').evaluate(node=>getComputedStyle(node).rx),'0px');
   assert.equal(await page.locator('#circleBase').evaluate(node=>getComputedStyle(node).r),'100%');
   assert.equal(await page.locator('#maskHole').getAttribute('r'),'6');assert.equal(await page.locator('#statusDot').getAttribute('r'),'4');
   assert.equal(await page.locator('#avatarMask').getAttribute('mask'),'url(#svg-mask-avatar-status-fixture)');assert.equal(result.outside,'19px');
   assert.equal(await page.locator('#hover').evaluate(node=>getComputedStyle(node).backgroundColor),'rgb(50, 60, 70)');
   await page.locator('#settingsHover').hover();
   for(const id of ['settingsHover','settingsSelected','settingsHighlight','settingsV2','settingsModal'])assert.ok(Math.abs(parseFloat(await page.locator('#'+id).evaluate(node=>getComputedStyle(node).borderTopLeftRadius))-20*radius/100)<.01,`${id}: settings rounding at ${radius}%`);
   assert.equal(await page.locator('#settingsHover').evaluate(node=>getComputedStyle(node).backgroundColor),'rgb(60, 70, 80)');
   assert.equal(await page.locator('#outsideTab').evaluate(node=>getComputedStyle(node).borderTopLeftRadius),'30px');
  }
 }
 console.log('PASS: generated DM/settings CSS across 0/55/100/200%, three densities, dark/light, hover/selected and hash-independent links; legacy/v2 settings hover/selection, scaled avatar/server pictures, retained status-mask cutouts/badges and unchanged unrelated tabs. No Discord accessed.');
}finally{
 if(browser)await browser.close();
 for(const file of ['fixture.css','sync.log'])if(fs.existsSync(path.join(folder,file)))fs.unlinkSync(path.join(folder,file));
 fs.rmdirSync(folder);
}
