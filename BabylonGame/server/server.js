import {createServer} from "node:http";
import {WebSocketServer} from "ws";
import {randomUUID} from "node:crypto";
const port=Number(process.env.PORT||7777),maxPlayers=100,clients=new Map();
const http=createServer((req,res)=>{res.writeHead(200,{"content-type":"application/json"});res.end(JSON.stringify({game:"Nezlamnyi Rubizh",mode:"online-only",players:clients.size,maxPlayers}))});
const wss=new WebSocketServer({server:http,maxPayload:1024});
function broadcast(){const players=[...clients.values()].map(p=>({id:p.id,x:p.x,z:p.z,yaw:p.yaw,faction:p.faction}));const packet=JSON.stringify({type:"state",players});for(const c of wss.clients)if(c.readyState===1)c.send(packet)}
wss.on("connection",ws=>{if(clients.size>=maxPlayers){ws.send(JSON.stringify({type:"reject",reason:"Сервер заповнений"}));ws.close(1013);return}const p={id:randomUUID(),x:0,z:0,yaw:0,faction:"zsu",last:0,joined:false};clients.set(ws,p);ws.on("message",raw=>{const now=Date.now();if(now-p.last<40)return;p.last=now;let d;try{d=JSON.parse(raw.toString())}catch{return}if(d.type==="join"&&!p.joined&&d.protocol===1){p.joined=true;p.faction=d.faction==="occupier"?"occupier":"zsu";ws.send(JSON.stringify({type:"welcome",accepted:true,id:p.id,maxPlayers}));broadcast();return}if(!p.joined||d.type!=="move")return;const x=Number(d.x),z=Number(d.z),yaw=Number(d.yaw);if(![x,z,yaw].every(Number.isFinite)||Math.abs(x)>900||Math.abs(z)>900)return;const elapsed=Math.max(.04,(now-(p.lastMove||now-100))/1000),maxStep=9*elapsed+.8;if(Math.hypot(x-p.x,z-p.z)>maxStep)return;p.x=x;p.z=z;p.yaw=yaw;p.lastMove=now});ws.on("close",()=>{clients.delete(ws);broadcast()})});
setInterval(broadcast,100);http.listen(port,"0.0.0.0",()=>console.log("Online-only 3D server listening on "+port));
