import {readFile} from "node:fs/promises";
import {join} from "node:path";
import {createHash} from "node:crypto";
const root=join(process.cwd(),"public","assets");
const manifest=JSON.parse(await readFile(join(root,"ASSET_MANIFEST.json"),"utf8"));
if(!Array.isArray(manifest.assets)||manifest.count!==manifest.assets.length)throw new Error("Asset manifest is incomplete");
for(const asset of manifest.assets){
 const bytes=await readFile(join(root,asset.file));
 if(bytes.length!==asset.bytes||bytes.subarray(0,4).toString("ascii")!=="glTF"||bytes.readUInt32LE(4)!==2||bytes.readUInt32LE(8)!==bytes.length)throw new Error("Invalid GLB: "+asset.file);
 const hash=createHash("sha256").update(bytes).digest("hex");
 if(hash!==asset.sha256)throw new Error("SHA-256 mismatch: "+asset.file);
 console.log("PASS",asset.file,bytes.length);
}
console.log("PASS: verified "+manifest.assets.length+" GLB assets against SHA-256 manifest.");
