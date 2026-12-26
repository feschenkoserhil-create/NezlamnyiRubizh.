import {readFile} from "node:fs/promises";
import {join} from "node:path";
import {createHash} from "node:crypto";
const root=join(process.cwd(),"public","assets");
const manifest=JSON.parse(await readFile(join(root,"ASSET_MANIFEST.json"),"utf8"));
if(!Array.isArray(manifest.assets)||manifest.count!==manifest.assets.length||manifest.assets.length!==51)throw new Error("Asset manifest must contain all 51 expected GLB assets");
const paths=new Set();
for(const asset of manifest.assets){
 if(typeof asset.file!=="string"||paths.has(asset.file))throw new Error("Missing or duplicate asset path: "+asset.file);
 if(!["CC0-1.0","CC-BY-4.0"].includes(asset.license))throw new Error("Unexpected asset license: "+asset.file);
 if(!/^[a-f0-9]{64}$/.test(asset.sha256))throw new Error("Invalid SHA-256 entry: "+asset.file);
 paths.add(asset.file);
}
for(const asset of manifest.assets){
 const bytes=await readFile(join(root,asset.file));
 if(bytes.length!==asset.bytes||bytes.subarray(0,4).toString("ascii")!=="glTF"||bytes.readUInt32LE(4)!==2||bytes.readUInt32LE(8)!==bytes.length)throw new Error("Invalid GLB: "+asset.file);
 const hash=createHash("sha256").update(bytes).digest("hex");
 if(hash!==asset.sha256)throw new Error("SHA-256 mismatch: "+asset.file);
 console.log("PASS",asset.file,bytes.length);
}
const textureManifest=JSON.parse(await readFile(join(root,"TEXTURE_MANIFEST.json"),"utf8"));
if(!Array.isArray(textureManifest.textures)||textureManifest.count!==textureManifest.textures.length||textureManifest.textures.length!==4)throw new Error("Texture manifest must contain all four expected 4K PBR maps");
for(const texture of textureManifest.textures){
 if(texture.license!=="CC0-1.0"||!texture.file.startsWith("textures/")||! /^[a-f0-9]{64}$/.test(texture.sha256))throw new Error("Invalid texture manifest entry: "+texture.file);
 const bytes=await readFile(join(root,texture.file));
 if(bytes.length!==texture.bytes||bytes.length<20000||bytes[0]!==0xff||bytes[1]!==0xd8||bytes[2]!==0xff)throw new Error("Invalid JPEG texture: "+texture.file);
 const hash=createHash("sha256").update(bytes).digest("hex");
 if(hash!==texture.sha256)throw new Error("Texture SHA-256 mismatch: "+texture.file);
 console.log("PASS",texture.file,bytes.length);
}
console.log("PASS: verified "+manifest.assets.length+" GLB assets and "+textureManifest.textures.length+" CC0 4K PBR textures against SHA-256 manifests.");
