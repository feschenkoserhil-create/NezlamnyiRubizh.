import {spawn} from "node:child_process";
import WebSocket from "ws";
const port=Number(process.env.LOAD_TEST_PORT||18778),target=Number(process.env.LOAD_TEST_CLIENTS||100),base=`http://127.0.0.1:${port}`;
const child=spawn(process.execPath,["server/server.js"],{env:{...process.env,PORT:String(port)},stdio:"inherit"});
const clients=[];
const wait=ms=>new Promise(r=>setTimeout(r,ms));
async function ready(){for(let i=0;i<100;i++){try{const r=await fetch(base+"/health");if(r.ok)return}catch{}await wait(100)}throw new Error("server readiness timeout")}
function join(faction){return new Promise((resolve,reject)=>{const ws=new WebSocket(`ws://127.0.0.1:${port}`);clients.push(ws);const timer=setTimeout(()=>reject(new Error("welcome timeout")),8000);ws.once("error",reject);ws.on("message",raw=>{const d=JSON.parse(raw.toString());if(d.type==="welcome"){clearTimeout(timer);resolve(ws)}if(d.type==="reject"){clearTimeout(timer);reject(new Error(d.reason||"rejected"))}});ws.on("open",()=>ws.send(JSON.stringify({type:"join",protocol:1,faction})))})}
try{
 await ready();const started=Date.now();
 for(let i=0;i<target;i++)await join(i%2?"occupier":"zsu");
 const elapsed=Date.now()-started;
 const health=await fetch(base+"/health").then(r=>r.json());
 if(health.players!==target)throw new Error(`expected ${target} players, got ${health.players}`);
 const overflow=new WebSocket(`ws://127.0.0.1:${port}`);clients.push(overflow);
 const rejected=await new Promise(resolve=>{const timer=setTimeout(()=>resolve(false),4000);overflow.on("message",raw=>{const d=JSON.parse(raw.toString());if(d.type==="reject"){clearTimeout(timer);resolve(true)}});overflow.on("close",()=>{clearTimeout(timer);resolve(true)})});
 if(!rejected)throw new Error("server did not reject player 101");
 console.log(JSON.stringify({result:"PASS",connected:target,rejectedOverflow:true,connectMs:elapsed,health}));
}catch(error){console.error(error);process.exitCode=1}
finally{for(const ws of clients)try{ws.close()}catch{}child.kill("SIGTERM")}
