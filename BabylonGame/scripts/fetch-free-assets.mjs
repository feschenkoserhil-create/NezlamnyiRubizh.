import {mkdir,readFile,rename,writeFile} from "node:fs/promises";
import {createHash} from "node:crypto";
import {dirname,join} from "node:path";

const root=join(process.cwd(),"public","assets");
const assets=[
  ["soldiers/InfantrySoldier.glb","https://vinish-models.pages.dev/soldiers/infantry-soldier.glb","CC-BY-4.0"],
  ["soldiers/CombatMedic.glb","https://vinish-models.pages.dev/soldiers/combat-medic.glb","CC-BY-4.0"],
  ["soldiers/RadioOperator.glb","https://vinish-models.pages.dev/soldiers/radio-operator.glb","CC-BY-4.0"],
  ["soldiers/JungleScout.glb","https://vinish-models.pages.dev/soldiers/jungle-scout.glb","CC-BY-4.0"],
  ["soldiers/WinterSoldier.glb","https://vinish-models.pages.dev/soldiers/winter-soldier.glb","CC-BY-4.0"],
  ["soldiers/DesertSoldier.glb","https://vinish-models.pages.dev/soldiers/desert-soldier.glb","CC-BY-4.0"],
  ["soldiers/FieldOfficer.glb","https://vinish-models.pages.dev/soldiers/field-officer.glb","CC-BY-4.0"],
  ["soldiers/Paratrooper.glb","https://vinish-models.pages.dev/soldiers/paratrooper.glb","CC-BY-4.0"],
  ["soldiers/CombatEngineer.glb","https://vinish-models.pages.dev/soldiers/combat-engineer.glb","CC-BY-4.0"],
  ["soldiers/TankCrewman.glb","https://vinish-models.pages.dev/soldiers/tank-crewman.glb","CC-BY-4.0"],
  ["soldiers/MilitaryPilot.glb","https://vinish-models.pages.dev/soldiers/military-pilot.glb","CC-BY-4.0"],
  ["soldiers/NavySailor.glb","https://vinish-models.pages.dev/soldiers/navy-sailor.glb","CC-BY-4.0"],
  ["weapons/AssaultRifle.glb","https://tevy.dev/models/assault-rifle/v1/lod0.glb","CC0-1.0"],
  ["weapons/DesignatedMarksmanRifle.glb","https://cdn.3dassets.dev/assets/19435/v1/model.glb","CC0-1.0"],
  ["weapons/PumpShotgun.glb","https://tevy.dev/models/pump-shotgun/v1/lod0.glb","CC0-1.0"],
  ["vehicles/MilitaryUtilityVehicle.glb","https://tevy.dev/models/military-utility-vehicle/v1/lod0.glb","CC0-1.0"],
  ["vehicles/TrackedIFV.glb","https://tevy.dev/models/tracked-infantry-fighting-vehicle/v1/lod1.glb","CC0-1.0"],
  ["vehicles/MainBattleTank.glb","https://tevy.dev/models/main-battle-tank/v1/lod1.glb","CC0-1.0"],
  ["vehicles/MilitaryPickup.glb","https://tevy.dev/models/pickup-truck/v1/lod0.glb","CC0-1.0"],
  ["vehicles/QuadBike.glb","https://tevy.dev/models/quad-bike/v1/lod0.glb","CC0-1.0"],
  ["vehicles/DuneBuggy.glb","https://tevy.dev/models/dune-buggy/v1/lod0.glb","CC0-1.0"],
  ["vehicles/SportMotorcycle.glb","https://tevy.dev/models/sport-motorcycle/v1/lod0.glb","CC0-1.0"],
  ["vehicles/TowedHowitzer_LOD1.glb","https://tevy.dev/models/towed-howitzer/v1/lod1.glb","CC0-1.0"],
  ["vehicles/ArmouredScrapTruck_LOD1.glb","https://tevy.dev/models/armoured-scrap-truck/v1/lod1.glb","CC0-1.0"],
  ["vehicles/MilitaryTransportPlane_LOD1.glb","https://tevy.dev/models/military-transport/v1/lod1.glb","CC0-1.0"],
  ["vehicles/LightHelicopter_LOD1.glb","https://tevy.dev/models/light-helicopter/v1/lod1.glb","CC0-1.0"],
  ["vehicles/ReconDrone_LOD1.glb","https://tevy.dev/models/quad-rotor-recon-drone/v1/lod1.glb","CC0-1.0"],
  ["buildings/MilitaryGuardTower_LOD1.glb","https://tevy.dev/models/military-guard-tower/v1/lod1.glb","CC0-1.0"],
  ["buildings/EarthFilledBarrier_LOD1.glb","https://tevy.dev/models/earth-filled-barrier-block/v1/lod1.glb","CC0-1.0"],
  ["buildings/AircraftHangar_LOD1.glb","https://tevy.dev/models/aircraft-hangar/v1/lod1.glb","CC0-1.0"],
  ["buildings/AbandonedFuelStation_LOD1.glb","https://tevy.dev/models/abandoned-fuel-station/v1/lod1.glb","CC0-1.0"],
  ["buildings/ApartmentBlock.glb","https://tevy.dev/models/apartment-block/v2/lod0.glb","CC0-1.0"],
  ["buildings/ApartmentBlock_LOD2.glb","https://tevy.dev/models/apartment-block/v2/lod2.glb","CC0-1.0"],
  ["buildings/PublicHousingSlab.glb","https://tevy.dev/models/public-housing-slab/v1/lod0.glb","CC0-1.0"],
  ["buildings/PublicHousingSlab_LOD2.glb","https://tevy.dev/models/public-housing-slab/v1/lod2.glb","CC0-1.0"],
  ["buildings/CornerShopBlock.glb","https://tevy.dev/models/corner-shop-block/v2/lod0.glb","CC0-1.0"],
  ["buildings/CornerShopBlock_LOD2.glb","https://tevy.dev/models/corner-shop-block/v2/lod2.glb","CC0-1.0"],
  ["buildings/SteelWarehouse.glb","https://tevy.dev/models/warehouse/v2/lod0.glb","CC0-1.0"],
  ["buildings/SteelWarehouse_LOD2.glb","https://tevy.dev/models/warehouse/v2/lod2.glb","CC0-1.0"],
  ["buildings/FactoryHall.glb","https://tevy.dev/models/factory-hall/v1/lod0.glb","CC0-1.0"],
  ["buildings/FactoryHall_LOD2.glb","https://tevy.dev/models/factory-hall/v1/lod2.glb","CC0-1.0"],
  ["buildings/VillageHouse.glb","https://tevy.dev/models/village-house/v2/lod0.glb","CC0-1.0"],
  ["buildings/VillageHouse_LOD2.glb","https://tevy.dev/models/village-house/v2/lod2.glb","CC0-1.0"],
  ["buildings/AbandonedWarehouse.glb","https://tevy.dev/models/abandoned-warehouse/v2/lod0.glb","CC0-1.0"],
  ["buildings/AbandonedWarehouse_LOD2.glb","https://tevy.dev/models/abandoned-warehouse/v2/lod2.glb","CC0-1.0"],
  ["nature/ScotsPine_LOD1.glb","https://tevy.dev/models/scots-pine/v1/lod1.glb","CC0-1.0"],
  ["nature/NorwaySpruce_LOD1.glb","https://tevy.dev/models/norway-spruce/v1/lod1.glb","CC0-1.0"],
  ["nature/LombardyPoplar_LOD1.glb","https://tevy.dev/models/lombardy-poplar/v1/lod1.glb","CC0-1.0"],
  ["nature/DeadSpruce_LOD1.glb","https://tevy.dev/models/dead-spruce/v1/lod1.glb","CC0-1.0"],
  ["props/WoodenCrate_LOD1.glb","https://tevy.dev/models/wooden-crate/v1/lod1.glb","CC0-1.0"],
  ["nature/MossyGraniteRocks_LOD1.glb","https://tevy.dev/models/mossy-rocks/v1/lod1.glb","CC0-1.0"]
];

async function fetchAsset([relative,url,license]){
  const destination=join(root,relative);
  await mkdir(dirname(destination),{recursive:true});
  const validate=bytes=>{
    if(bytes.length<20)throw new Error("model unexpectedly small: "+bytes.length);
    if(bytes.subarray(0,4).toString("ascii")!=="glTF")throw new Error("invalid GLB magic");
    if(bytes.readUInt32LE(4)!==2)throw new Error("unsupported GLB version");
    if(bytes.readUInt32LE(8)!==bytes.length)throw new Error("GLB declared length mismatch");
    return bytes;
  };
  try{
    const cached=validate(await readFile(destination));
    const minimum=relative.includes("_LOD2")?50000:100000;
    if(cached.length<minimum)throw new Error("cached model unexpectedly small: "+cached.length);
    return {file:relative,bytes:cached.length,license,sha256:createHash("sha256").update(cached).digest("hex"),cached:true};
  }catch{}
  let lastError;
  for(let attempt=1;attempt<=4;attempt++){
    try{
      const response=await fetch(url,{signal:AbortSignal.timeout(45000),headers:{"user-agent":"NezlamnyiRubizh-free-asset-pipeline/1.1"}});
      if(!response.ok)throw new Error("HTTP "+response.status);
      const bytes=validate(Buffer.from(await response.arrayBuffer()));
      const minimum=relative.includes("_LOD2")?50000:100000;
      if(bytes.length<minimum)throw new Error("model unexpectedly small: "+bytes.length);
      const temporary=destination+".download";
      await writeFile(temporary,bytes);
      await rename(temporary,destination);
      return {file:relative,bytes:bytes.length,license,sha256:createHash("sha256").update(bytes).digest("hex"),cached:false};
    }catch(error){lastError=error;if(attempt<4)await new Promise(resolve=>setTimeout(resolve,attempt*1500));}
  }
  throw new Error(relative+": "+(lastError?.message||lastError));
}
const results=[];
let cursor=0;
let failed=false;
async function worker(){while(cursor<assets.length){const item=assets[cursor++];try{const result=await fetchAsset(item);results.push(result);console.log(result.cached?"CACHED":"PASS",result.file,result.bytes,result.sha256);}catch(error){failed=true;console.error("FAIL",error.message);}}}
const concurrency=Math.max(1,Math.min(6,Number(process.env.ASSET_CONCURRENCY)||4));
await Promise.all(Array.from({length:concurrency},worker));
if(failed)throw new Error("One or more free 3D assets could not be downloaded; successful files remain cached for the next run.");
results.sort((a,b)=>a.file.localeCompare(b.file));
await writeFile(join(root,"ASSET_MANIFEST.json"),JSON.stringify({generatedAt:new Date().toISOString(),count:results.length,assets:results.map(({file,bytes,license,sha256})=>({file,bytes,license,sha256}))},null,2)+"\n");
const credits=[
 "# Third-party asset credits",
 "",
 "All soldier models below are generic fictional models, not depictions of real personnel or official insignia.",
 "Soldier models by vinish.dev, CC BY 4.0. Attribution: Models by vinish.dev (https://vinish.dev/free-3d-models/soldiers), CC BY 4.0.",
 "All tevy.dev models are CC0 1.0: https://tevy.dev/models/",
 "Designated Marksman Rifle by 3DAssets.dev, CC0 1.0: https://3dassets.dev/assets/fps-weapon-set-and-firing-range-dmr-1075e574",
 "",
 "Downloaded GLB files are checked for binary glTF signature and minimum size. Original licenses remain applicable."
].join("\n");
await writeFile(join(root,"ASSET_CREDITS.md"),credits+"\n");

const textures=[
 ["textures/rocky_terrain_02_diff_4k.jpg","https://dl.polyhaven.org/file/ph-assets/Textures/jpg/4k/rocky_terrain_02/rocky_terrain_02_diff_4k.jpg"],
 ["textures/rocky_terrain_02_nor_gl_4k.jpg","https://dl.polyhaven.org/file/ph-assets/Textures/jpg/4k/rocky_terrain_02/rocky_terrain_02_nor_gl_4k.jpg"],
 ["textures/gravel_floor_02_diff_4k.jpg","https://dl.polyhaven.org/file/ph-assets/Textures/jpg/4k/gravel_floor_02/gravel_floor_02_diff_4k.jpg"],
 ["textures/gravel_floor_02_nor_gl_4k.jpg","https://dl.polyhaven.org/file/ph-assets/Textures/jpg/4k/gravel_floor_02/gravel_floor_02_nor_gl_4k.jpg"]
];
async function fetchTexture([relative,url]){
 const destination=join(root,relative);
 await mkdir(dirname(destination),{recursive:true});
 const valid=bytes=>bytes.length>20000&&bytes[0]===0xff&&bytes[1]===0xd8&&bytes[2]===0xff;
 try{const cached=await readFile(destination);if(valid(cached))return {file:relative,bytes:cached.length,license:"CC0-1.0",sha256:createHash("sha256").update(cached).digest("hex"),cached:true};}catch{}
 let lastError;
 for(let attempt=1;attempt<=4;attempt++){
  try{
   const response=await fetch(url,{signal:AbortSignal.timeout(60000),headers:{"user-agent":"NezlamnyiRubizh-free-texture-pipeline/1.0"}});
   if(!response.ok)throw new Error("HTTP "+response.status);
   const bytes=Buffer.from(await response.arrayBuffer());
   if(!valid(bytes))throw new Error("download is not a valid JPEG or is unexpectedly small");
   const temporary=destination+".download";await writeFile(temporary,bytes);await rename(temporary,destination);
   return {file:relative,bytes:bytes.length,license:"CC0-1.0",sha256:createHash("sha256").update(bytes).digest("hex"),cached:false};
  }catch(error){lastError=error;if(attempt<4)await new Promise(resolve=>setTimeout(resolve,attempt*1500));}
 }
 throw new Error(relative+": "+(lastError?.message||lastError));
}
const textureResults=await Promise.all(textures.map(fetchTexture));
textureResults.sort((a,b)=>a.file.localeCompare(b.file));
await writeFile(join(root,"TEXTURE_MANIFEST.json"),JSON.stringify({generatedAt:new Date().toISOString(),count:textureResults.length,textures:textureResults},null,2)+"\\n");
const previousCredits=credits+"\\n"+"Poly Haven Rocky Terrain 02 and Gravel Floor 02 texture maps: CC0 1.0. Sources: https://polyhaven.com/a/rocky_terrain_02 and https://polyhaven.com/a/gravel_floor_02.";
await writeFile(join(root,"ASSET_CREDITS.md"),previousCredits+"\\n");
for(const texture of textureResults)console.log(texture.cached?"CACHED":"PASS",texture.file,texture.bytes,texture.sha256);

console.log("PASS: downloaded and verified "+results.length+" free GLB assets.");
