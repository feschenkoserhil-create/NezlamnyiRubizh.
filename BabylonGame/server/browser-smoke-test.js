import {spawn} from "node:child_process";
import {chromium} from "playwright";
import WebSocket from "ws";
const gamePort=18779,webPort=4179,gameUrl=`http://127.0.0.1:${gamePort}`,webUrl=`http://127.0.0.1:${webPort}`;
const children=[];
const wait=ms=>new Promise(r=>setTimeout(r,ms));
async function ready(url){for(let i=0;i<100;i++){try{const r=await fetch(url);if(r.ok)return}catch{}await wait(100)}throw new Error(`service did not become ready: ${url}`)}
let browser,remote;
try{
 const server=spawn(process.execPath,["server/server.js"],{env:{...process.env,PORT:String(gamePort)},stdio:"inherit"});children.push(server);
 const vite=spawn(process.execPath,["node_modules/vite/bin/vite.js","--host","127.0.0.1","--port",String(webPort),"--strictPort"],{stdio:"inherit"});children.push(vite);
 await ready(gameUrl+"/health");await ready(webUrl);
 browser=await chromium.launch({headless:true,args:["--use-gl=angle","--use-angle=swiftshader","--enable-webgl","--ignore-gpu-blocklist"]});
 const page=await browser.newPage({viewport:{width:1280,height:720}});
 const errors=[];page.on("pageerror",e=>errors.push(e.message));
 await page.goto(webUrl,{waitUntil:"networkidle"});
 await page.locator("#server").fill(`ws://127.0.0.1:${gamePort}`);
 await page.locator("#connect").click();
 await page.waitForFunction(()=>window.__NR_DEBUG__?.sceneReady===true&&window.__NR_DEBUG__.meshCount>500,null,{timeout:20000});
 await page.waitForFunction(()=>window.__NR_DEBUG__?.activePlayers===1,null,{timeout:10000});
 await page.waitForFunction(()=>window.__NR_DEBUG__?.loadedSoldierModel===true&&window.__NR_DEBUG__?.loadedSoldierTemplates===4&&window.__NR_DEBUG__?.loadedWeaponTemplates===3&&window.__NR_DEBUG__?.loadedVehicleModels===7&&window.__NR_DEBUG__?.loadedBuildingModels>=70&&window.__NR_DEBUG__?.loadedNatureModels===4&&window.__NR_DEBUG__?.loadedWorldProps>=5&&window.__NR_DEBUG__?.sourceLibraryModelsLoaded>=1&&window.__NR_DEBUG__?.sourceLibraryCounts?.models>0&&window.__NR_DEBUG__?.sourceLibraryCounts?.textures>0&&window.__NR_DEBUG__?.sourceLibraryCounts?.animations>0&&window.__NR_DEBUG__?.sourceLibraryCounts?.audio>0&&window.__NR_DEBUG__?.sourceLibraryTextureLoaded===true&&window.__NR_DEBUG__?.sourceLibraryAudioAvailable===true,null,{timeout:120000});
 remote=new WebSocket(`ws://127.0.0.1:${gamePort}`);
 await new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error("remote soldier join timeout")),5000);remote.on("error",reject);remote.on("open",()=>remote.send(JSON.stringify({type:"join",protocol:1,faction:"zsu"})));remote.on("message",raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="welcome"){clearTimeout(timer);resolve(packet)}else if(packet.type==="reject"){clearTimeout(timer);reject(new Error(packet.reason))}})});
 await page.waitForFunction(()=>window.__NR_DEBUG__?.activePlayers===2&&window.__NR_DEBUG__?.riggedRemotePlayers===1,null,{timeout:15000});
 if(errors.length)throw new Error("browser runtime errors: "+errors.join(" | "));
 const result=await page.evaluate(()=>({online:window.__NR_DEBUG__.online,sceneReady:window.__NR_DEBUG__.sceneReady,meshCount:window.__NR_DEBUG__.meshCount,activePlayers:window.__NR_DEBUG__.activePlayers,riggedRemotePlayers:window.__NR_DEBUG__.riggedRemotePlayers,loadedSoldierModel:window.__NR_DEBUG__.loadedSoldierModel,loadedVehicleModels:window.__NR_DEBUG__.loadedVehicleModels,loadedBuildingModels:window.__NR_DEBUG__.loadedBuildingModels,loadedSoldierTemplates:window.__NR_DEBUG__.loadedSoldierTemplates,loadedWeaponTemplates:window.__NR_DEBUG__.loadedWeaponTemplates,loadedNatureModels:window.__NR_DEBUG__.loadedNatureModels,loadedWorldProps:window.__NR_DEBUG__.loadedWorldProps,sourceLibraryModelsLoaded:window.__NR_DEBUG__.sourceLibraryModelsLoaded,sourceLibraryCounts:window.__NR_DEBUG__.sourceLibraryCounts,sourceLibraryTextureLoaded:window.__NR_DEBUG__.sourceLibraryTextureLoaded,sourceLibraryTexturePath:window.__NR_DEBUG__.sourceLibraryTexturePath,sourceLibraryAudioAvailable:window.__NR_DEBUG__.sourceLibraryAudioAvailable,sourceLibraryAudioPath:window.__NR_DEBUG__.sourceLibraryAudioPath,canvasWidth:document.querySelector("#world").width,canvasHeight:document.querySelector("#world").height}));
 if(!result.online||!result.sceneReady||result.meshCount<=500||result.activePlayers!==2||result.riggedRemotePlayers!==1||!result.loadedSoldierModel||result.loadedVehicleModels!==7||result.loadedBuildingModels<70||result.loadedSoldierTemplates!==4||result.loadedWeaponTemplates!==3||result.loadedNatureModels!==4||result.loadedWorldProps<5||result.sourceLibraryModelsLoaded<1||!result.sourceLibraryCounts||result.sourceLibraryCounts.models<1||result.sourceLibraryCounts.textures<1||result.sourceLibraryCounts.animations<1||result.sourceLibraryCounts.audio<1||result.sourceLibraryTextureLoaded!==true||result.sourceLibraryAudioAvailable!==true)throw new Error("3D scene verification failed: "+JSON.stringify(result));
 console.log(JSON.stringify({result:"PASS",...result}));
}catch(e){console.error(e);process.exitCode=1}
finally{try{remote?.close()}catch{}if(browser)await browser.close();for(const p of children)p.kill("SIGTERM")}
