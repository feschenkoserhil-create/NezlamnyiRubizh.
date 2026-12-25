import {spawn} from "node:child_process";
import {chromium} from "playwright";
import WebSocket from "ws";
const gamePort=18779,webPort=4179,gameUrl=`http://127.0.0.1:${gamePort}`,webUrl=`http://127.0.0.1:${webPort}`;
const children=[];
const wait=ms=>new Promise(r=>setTimeout(r,ms));
async function ready(url){for(let i=0;i<100;i++){try{const r=await fetch(url);if(r.ok)return}catch{}await wait(100)}throw new Error(`service did not become ready: ${url}`)}
let browser;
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
 await page.waitForFunction(()=>window.__NR_DEBUG__?.sceneReady===true&&window.__NR_DEBUG__.meshCount>500,{timeout:20000});
 await page.waitForFunction(()=>window.__NR_DEBUG__?.activePlayers===1,{timeout:10000});
 await page.waitForFunction(()=>window.__NR_DEBUG__?.loadedSoldierModel===true&&window.__NR_DEBUG__?.loadedSoldierTemplates===4&&window.__NR_DEBUG__?.loadedVehicleModels===7&&window.__NR_DEBUG__?.loadedBuildingModels>=70&&window.__NR_DEBUG__?.loadedNatureModels===4&&window.__NR_DEBUG__?.loadedWorldProps>=5,{timeout:60000});
 if(errors.length)throw new Error("browser runtime errors: "+errors.join(" | "));
 const result=await page.evaluate(()=>({online:window.__NR_DEBUG__.online,sceneReady:window.__NR_DEBUG__.sceneReady,meshCount:window.__NR_DEBUG__.meshCount,activePlayers:window.__NR_DEBUG__.activePlayers,loadedSoldierModel:window.__NR_DEBUG__.loadedSoldierModel,loadedVehicleModels:window.__NR_DEBUG__.loadedVehicleModels,loadedBuildingModels:window.__NR_DEBUG__.loadedBuildingModels,loadedSoldierTemplates:window.__NR_DEBUG__.loadedSoldierTemplates,loadedNatureModels:window.__NR_DEBUG__.loadedNatureModels,loadedWorldProps:window.__NR_DEBUG__.loadedWorldProps,canvasWidth:document.querySelector("#world").width,canvasHeight:document.querySelector("#world").height}));
 if(!result.online||!result.sceneReady||result.meshCount<=500||result.activePlayers!==1||!result.loadedSoldierModel||result.loadedVehicleModels!==7||result.loadedBuildingModels<70||result.loadedSoldierTemplates!==4||result.loadedNatureModels!==4||result.loadedWorldProps<5)throw new Error("3D scene verification failed: "+JSON.stringify(result));
 console.log(JSON.stringify({result:"PASS",...result}));
}catch(e){console.error(e);process.exitCode=1}
finally{if(browser)await browser.close();for(const p of children)p.kill("SIGTERM")}
