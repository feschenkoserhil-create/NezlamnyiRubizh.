import {spawn} from "node:child_process";
import {chromium} from "playwright";
const port=4187,url=`http://127.0.0.1:${port}`,children=[];
const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function ready(){for(let i=0;i<100;i++){try{const response=await fetch(url);if(response.ok)return;}catch{}await wait(100);}throw new Error("Vite server did not become ready");}
let browser;
try{
 const vite=spawn(process.execPath,["node_modules/vite/bin/vite.js","--host","127.0.0.1","--port",String(port),"--strictPort"],{stdio:"inherit",env:{...process.env,VITE_OFFLINE_MODE:"true"}});
 children.push(vite);await ready();
 browser=await chromium.launch({headless:true,args:["--use-gl=angle","--use-angle=swiftshader","--enable-webgl","--ignore-gpu-blocklist"]});
 const page=await browser.newPage({viewport:{width:1280,height:720}});
 const errors=[],sockets=[];page.on("pageerror",error=>errors.push(error.message));page.on("websocket",socket=>sockets.push(socket.url()));
 await page.goto(url,{waitUntil:"networkidle"});
 await page.locator('[data-faction="zsu"]').click();
 await page.locator("#connect").click();
 await page.waitForFunction(()=>window.__NR_DEBUG__?.offline===true&&window.__NR_DEBUG__?.sceneReady===true&&window.__NR_DEBUG__?.meshCount>500,null,{timeout:30000});
 await page.waitForFunction(()=>window.__NR_DEBUG__?.loadedSoldierModel===true&&window.__NR_DEBUG__?.loadedVehicleModels===7&&window.__NR_DEBUG__?.loadedBuildingModels>=70&&window.__NR_DEBUG__?.loadedNatureModels===4,null,{timeout:120000});
 if(errors.length)throw new Error("Browser runtime errors: "+errors.join(" | "));
 if(sockets.length)throw new Error("Offline build unexpectedly opened WebSocket: "+sockets.join(", "));
 const result=await page.evaluate(()=>({offline:window.__NR_DEBUG__.offline,sceneReady:window.__NR_DEBUG__.sceneReady,meshCount:window.__NR_DEBUG__.meshCount,loadedVehicleModels:window.__NR_DEBUG__.loadedVehicleModels,loadedBuildingModels:window.__NR_DEBUG__.loadedBuildingModels,loadedNatureModels:window.__NR_DEBUG__.loadedNatureModels,status:document.querySelector("#net").textContent}));
 console.log(JSON.stringify({result:"PASS",...result}));
}catch(error){console.error(error);process.exitCode=1;}
finally{if(browser)await browser.close();for(const child of children)child.kill("SIGTERM");}
