import fs from "node:fs/promises";
import path from "node:path";
import sharp from "sharp";

const source=path.resolve("public/assets/app-icon-approved.png");
const android=path.resolve("android/app/src/main/res");
await fs.mkdir(path.dirname(source),{recursive:true});
try {
  await fs.access(source);
} catch {
  // Reuse the approved launcher artwork created for the previous build before
  // falling back to generated artwork. This keeps the Android shortcut consistent.
  const previousApproved=path.resolve("../UnityGame/Assets/Editor/AndroidLauncherIcon.jpg");
  try {
    await fs.access(previousApproved);
    await sharp(previousApproved).resize(1024,1024,{fit:"cover",position:"centre"}).png().toFile(source);
    console.log("Restored the previously approved Nezlamnyi Rubizh launcher artwork.");
  } catch {
    // Original project artwork concept: Ukrainian defender from behind, flag and city.
    // Generate a clean square launcher illustration only when no approved artwork exists.
    const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1024 1024">
  <defs>
    <linearGradient id="bg" x2="0" y2="1"><stop stop-color="#182b35"/><stop offset="1" stop-color="#090f15"/></linearGradient>
    <linearGradient id="flag" x2="0" y2="1"><stop stop-color="#2878d0"/><stop offset=".5" stop-color="#2878d0"/><stop offset=".5" stop-color="#f4d34e"/><stop offset="1" stop-color="#f4d34e"/></linearGradient>
    <linearGradient id="armor" x2="1" y2="1"><stop stop-color="#69745b"/><stop offset="1" stop-color="#28372e"/></linearGradient>
  </defs>
  <rect width="1024" height="1024" fill="url(#bg)"/>
  <path d="M0 610L110 520 190 575 275 455 350 570 430 490 520 585 615 455 710 570 810 470 920 570 1024 500V820H0Z" fill="#202c31"/>
  <g fill="#111b21" opacity=".95"><path d="M50 510h105v310H50zM180 565h110v255H180zM750 525h105v295H750zM880 580h100v240H880z"/></g>
  <path d="M650 95l255 90v210c0 170-105 280-255 345-150-65-255-175-255-345V185z" fill="url(#flag)" opacity=".9" stroke="#d8e2dd" stroke-width="12"/>
  <path d="M512 420c0-75 61-136 136-136s136 61 136 136v60H512z" fill="#1b2528"/>
  <path d="M475 520q173-100 346 0l72 300H403z" fill="url(#armor)" stroke="#111b1a" stroke-width="16"/>
  <path d="M510 525l138 85 138-85-40 210H550z" fill="#46563f"/>
  <path d="M545 520l103 90 103-90" fill="none" stroke="#87916c" stroke-width="20"/>
  <path d="M470 650l-92 170h110l70-150M826 650l92 170H808l-70-150" fill="#354438" stroke="#111b1a" stroke-width="18"/>
  <path d="M535 820h224l36 80H500z" fill="#18221f"/>
  <path d="M0 900h1024v124H0z" fill="#10191e" opacity=".95"/>
  <text x="512" y="958" text-anchor="middle" font-family="Arial,sans-serif" font-size="64" font-weight="900" letter-spacing="3" fill="#f3f1df">НЕЗЛАМНИЙ РУБІЖ</text>
  <path d="M80 80h160M80 80v160M944 80H784M944 80v160" fill="none" stroke="#e6c94d" stroke-width="12" opacity=".85"/>
  </svg>`;
    await sharp(Buffer.from(svg)).png().toFile(source);
    console.log("Generated original square launcher artwork from the approved project concept.");
  }
}

const meta=await sharp(source).metadata();
if(meta.width!==meta.height||meta.width<512)throw new Error(`Launcher artwork must be square and at least 512x512; received ${meta.width}x${meta.height}`);
const densities={mdpi:48,hdpi:72,xhdpi:96,xxhdpi:144,xxxhdpi:192};
for(const [density,size] of Object.entries(densities)){
 const dir=path.join(android,`mipmap-${density}`);await fs.mkdir(dir,{recursive:true});
 const icon=await sharp(source).resize(size,size,{fit:"cover"}).png().toBuffer();
 await fs.writeFile(path.join(dir,"ic_launcher.png"),icon);
 await fs.writeFile(path.join(dir,"ic_launcher_round.png"),icon);
}
const adaptiveDir=path.join(android,"mipmap-anydpi-v26");await fs.mkdir(adaptiveDir,{recursive:true});
const safeArtwork=await sharp(source).resize(288,288,{fit:"contain",background:{r:0,g:0,b:0,alpha:0}}).png().toBuffer();
const foreground=await sharp({create:{width:432,height:432,channels:4,background:{r:0,g:0,b:0,alpha:0}}}).composite([{input:safeArtwork,left:72,top:72}]).png().toBuffer();
for(const file of ["ic_launcher_foreground.png","ic_launcher_round_foreground.png"])await fs.writeFile(path.join(android,"mipmap-xxxhdpi",file),foreground);
const xml=`<?xml version="1.0" encoding="utf-8"?>\n<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android"><background android:drawable="@color/nr_launcher_background"/><foreground android:drawable="@mipmap/ic_launcher_foreground"/></adaptive-icon>\n`;
await fs.writeFile(path.join(adaptiveDir,"ic_launcher.xml"),xml);
await fs.writeFile(path.join(adaptiveDir,"ic_launcher_round.xml"),xml);
const values=path.join(android,"values");await fs.mkdir(values,{recursive:true});
await fs.writeFile(path.join(values,"ic_launcher_background.xml"),`<?xml version="1.0" encoding="utf-8"?>\n<resources><color name="nr_launcher_background">#17221b</color></resources>\n`);
console.log(JSON.stringify({result:"PASS",source,width:meta.width,height:meta.height,densities:Object.keys(densities)}));
