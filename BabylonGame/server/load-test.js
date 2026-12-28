import {spawn} from "node:child_process";
import WebSocket from "ws";
const port=Number(process.env.LOAD_TEST_PORT||18778),target=Number(process.env.LOAD_TEST_CLIENTS||70),durationMs=Number(process.env.LOAD_TEST_DURATION_MS||10000),base=`http://127.0.0.1:${port}`;
const child=spawn(process.execPath,["server/server.js"],{env:{...process.env,PORT:String(port)},stdio:"inherit"});
const clients=[];
const wait=ms=>new Promise(r=>setTimeout(r,ms));
async function ready(){for(let i=0;i<100;i++){try{const r=await fetch(base+"/health");if(r.ok)return}catch{}await wait(100)}throw new Error("server readiness timeout")}
function join(faction){return new Promise((resolve,reject)=>{const ws=new WebSocket(`ws://127.0.0.1:${port}`);const record={ws,faction,states:0,baseX:faction==="zsu"?-350:350,baseZ:0};clients.push(record);const timer=setTimeout(()=>reject(new Error("welcome timeout")),8000);ws.once("error",reject);ws.on("message",raw=>{const d=JSON.parse(raw.toString());if(d.type==="welcome"){clearTimeout(timer);record.id=d.id;resolve(record)}else if(d.type==="state"){record.states++}else if(d.type==="reject"){clearTimeout(timer);reject(new Error(d.reason||"rejected"))}});ws.on("open",()=>ws.send(JSON.stringify({type:"join",protocol:1,faction})))})}
try{
 await ready();const started=Date.now();
 await Promise.all(Array.from({length:target},(_,i)=>join(i%2?"occupier":"zsu")));
 const connectedMs=Date.now()-started;
 const initial=await fetch(base+"/health").then(r=>r.json());
 if(initial.players!==target)throw new Error(`expected ${target} connected players, got ${initial.players}`);
 let tick=0;const interval=setInterval(()=>{tick++;for(const c of clients){if(c.ws.readyState!==WebSocket.OPEN)continue;const phase=(tick+c.baseX)*.025;c.ws.send(JSON.stringify({type:"move",x:c.baseX+Math.sin(phase)*.2,z:c.baseZ+Math.cos(phase)*.2,yaw:c.faction==="zsu"?Math.PI/2:-Math.PI/2}));if(tick%10===0)c.ws.send(JSON.stringify({type:"fire",weapon:"ak74"}));}},100);
 await wait(durationMs);clearInterval(interval);
 const health=await fetch(base+"/health").then(r=>r.json());
 const minStates=Math.min(...clients.map(c=>c.states));
 const totalStates=clients.reduce((n,c)=>n+c.states,0);
 if(health.players!==target)throw new Error("player count changed during load");
 if(minStates<Math.floor(durationMs/1000)*4)throw new Error(`state broadcast starvation: minimum ${minStates} packets per client`);
 if(clients.some(c=>c.ws.readyState!==WebSocket.OPEN))throw new Error("a client disconnected during load");
 const overflow=new WebSocket(`ws://127.0.0.1:${port}`);clients.push({ws:overflow,states:0});
 const rejected=await new Promise(resolve=>{const timer=setTimeout(()=>resolve(false),4000);overflow.on("message",raw=>{const d=JSON.parse(raw.toString());if(d.type==="reject"){clearTimeout(timer);resolve(true)}});overflow.on("close",()=>{clearTimeout(timer);resolve(true)})});
 if(!rejected)throw new Error("server did not reject player ${target+1}");
 console.log(JSON.stringify({result:"PASS",connected:target,rejectedOverflow:true,connectedMs,durationMs,totalStatePackets:totalStates,minStatePacketsPerClient:minStates,health}));
}catch(error){console.error(error);process.exitCode=1}
finally{for(const c of clients)try{c.ws.close()}catch{}child.kill("SIGTERM")}
