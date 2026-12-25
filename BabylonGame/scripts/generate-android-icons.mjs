import fs from "node:fs/promises";
import path from "node:path";
import sharp from "sharp";
const source=path.resolve("public/assets/app-icon-approved.png");
const android=path.resolve("android/app/src/main/res");
try{await fs.access(source)}catch{throw new Error("Missing exact user-approved icon: public/assets/app-icon-approved.png. Do not substitute a promotional collage or generated image.");}
const meta=await sharp(source).metadata();
if(meta.width!==meta.height||meta.width<512)throw new Error(`Approved launcher icon must be square and at least 512x512; received ${meta.width}x${meta.height}`);
const densities={mdpi:48,hdpi:72,xhdpi:96,xxhdpi:144,xxxhdpi:192};
for(const [density,size] of Object.entries(densities)){
 const dir=path.join(android,`mipmap-${density}`);await fs.mkdir(dir,{recursive:true});
 const icon=await sharp(source).resize(size,size,{fit:"cover"}).png().toBuffer();
 await fs.writeFile(path.join(dir,"ic_launcher.png"),icon);
 await fs.writeFile(path.join(dir,"ic_launcher_round.png"),icon);
}
const adaptiveDir=path.join(android,"mipmap-anydpi-v26");await fs.mkdir(adaptiveDir,{recursive:true});
const safeArtwork=await sharp(source).resize(288,288,{fit:"contain",background:{r:0,g:0,b:0,alpha:0}}).png().toBuffer();\nconst foreground=await sharp({create:{width:432,height:432,channels:4,background:{r:0,g:0,b:0,alpha:0}}}).composite([{input:safeArtwork,left:72,top:72}]).png().toBuffer();
for(const file of ["ic_launcher_foreground.png","ic_launcher_round_foreground.png"])await fs.writeFile(path.join(android,"mipmap-xxxhdpi",file),foreground);
const xml=`<?xml version="1.0" encoding="utf-8"?>\n<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android"><background android:drawable="@color/nr_launcher_background"/><foreground android:drawable="@mipmap/ic_launcher_foreground"/></adaptive-icon>\n`;
await fs.writeFile(path.join(adaptiveDir,"ic_launcher.xml"),xml);
await fs.writeFile(path.join(adaptiveDir,"ic_launcher_round.xml"),xml);
const values=path.join(android,"values");await fs.mkdir(values,{recursive:true});
await fs.writeFile(path.join(values,"ic_launcher_background.xml"),`<?xml version="1.0" encoding="utf-8"?>\n<resources><color name="nr_launcher_background">#17221b</color></resources>\n`);
console.log(JSON.stringify({result:"PASS",source,width:meta.width,height:meta.height,densities:Object.keys(densities)}));
