import fs from "node:fs/promises";
import path from "node:path";
import sharp from "sharp";

const source=path.resolve("public/assets/app-icon-approved.png");
const android=path.resolve("android/app/src/main/res");
await fs.mkdir(path.dirname(source),{recursive:true});
const artwork=`<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1024 1024">
<defs>
 <linearGradient id="bg" x2="0" y2="1"><stop stop-color="#263a36"/><stop offset="1" stop-color="#0b1215"/></linearGradient>
 <linearGradient id="shield" x2="0" y2="1"><stop stop-color="#405b45"/><stop offset="1" stop-color="#172820"/></linearGradient>
 <linearGradient id="gold" x2="1" y2="1"><stop stop-color="#fff0a0"/><stop offset="1" stop-color="#b78a27"/></linearGradient>
 <linearGradient id="flag" x2="0" y2="1"><stop stop-color="#2775c7"/><stop offset=".5" stop-color="#2775c7"/><stop offset=".5" stop-color="#f2d34b"/><stop offset="1" stop-color="#f2d34b"/></linearGradient>
</defs>
<rect width="1024" height="1024" rx="190" fill="url(#bg)"/>
<path d="M512 76 850 202v276c0 221-135 365-338 469C309 843 174 699 174 478V202z" fill="url(#shield)" stroke="url(#gold)" stroke-width="26"/>
<path d="M300 224h424v104H300z" fill="url(#flag)" rx="8"/>
<path d="M512 364c-52 0-94 42-94 94v40h188v-40c0-52-42-94-94-94z" fill="#111a19" stroke="#d9d0a0" stroke-width="10"/>
<path d="M388 486q124-62 248 0l72 254H316z" fill="#596b4a" stroke="#111a19" stroke-width="18"/>
<path d="M420 514 512 586l92-72-30 164H450z" fill="#354b39"/>
<path d="M452 520 512 579l60-59" fill="none" stroke="#9aa17a" stroke-width="18"/>
<path d="M390 598 306 770h108l72-152M634 598l84 172H610l-72-152" fill="#364638" stroke="#111a19" stroke-width="18"/>
<path d="M470 742h84l24 72H446z" fill="#17231e"/>
<path d="M512 250v86m-43-43h86m-70-24 27 24 27-24" fill="none" stroke="#f1d34d" stroke-width="13" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M98 512h42m744 0h42" stroke="#e4c64a" stroke-width="16" stroke-linecap="round"/>
</svg>`;
await fs.mkdir(path.dirname(source),{recursive:true});
await sharp(Buffer.from(artwork)).png().toFile(source);
console.log("Generated the new Nezlamnyi Rubizh shield-and-defender launcher artwork.");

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
