import {readdir,stat,unlink} from "node:fs/promises";
import path from "node:path";
import sharp from "sharp";

const root=path.resolve("public/assets/source-library/Textures");
const imageExtensions=new Set([".jpg",".jpeg",".png",".tif",".tiff",".bmp",".gif",".avif"]);
const files=[];
async function walk(folder){
 for(const item of await readdir(folder,{withFileTypes:true})){
  const full=path.join(folder,item.name);
  if(item.isDirectory())await walk(full);
  else if(imageExtensions.has(path.extname(item.name).toLowerCase()))files.push(full);
 }
}
await walk(root);
let cursor=0,converted=0,kept=0,failed=0,before=0,after=0;
const errors=[];
async function worker(){
 while(cursor<files.length){
  const file=files[cursor++];
  try{
   const original=await stat(file);before+=original.size;
   const sourceExt=path.extname(file).slice(1).toLowerCase();
   const output=path.join(path.dirname(file),path.basename(file,path.extname(file))+"_"+sourceExt+".webp");
   if(path.resolve(output)===path.resolve(file)){after+=original.size;kept++;continue;}
   const name=path.basename(file);
   const dataMap=/(normal|normalgl|nor_gl|rough|metallic|metal|height|displacement|ambient.?occlusion|_ao\b)/i.test(name);
   const pipeline=sharp(file,{limitInputPixels:false,sequentialRead:true}).rotate().resize({width:4096,height:4096,fit:"inside",withoutEnlargement:true});
   await pipeline.webp({quality:dataMap?94:89,effort:5,smartSubsample:true,alphaQuality:100}).toFile(output);
   const result=await stat(output);
   if(result.size<1024)throw new Error("converted image unexpectedly small");
   await unlink(file);after+=result.size;converted++;
   console.log("WEBP",path.relative(root,file),"->",path.relative(root,output),original.size,"=>",result.size);
  }catch(error){failed++;try{after+=(await stat(file)).size}catch{}errors.push({file:path.relative(root,file),error:error?.message||String(error)});console.error("KEEP ORIGINAL",path.relative(root,file),error?.message||String(error));}
 }
}
await Promise.all(Array.from({length:3},worker));
console.log(JSON.stringify({sourceImages:files.length,converted,kept,failed,bytesBefore:before,bytesAfter:after,errors},null,2));
if(failed)throw new Error("Some source textures could not be optimized; originals were retained. Review the log before release.");
