import {createServer} from "node:http";
import {WebSocketServer} from "ws";
import {randomUUID} from "node:crypto";
const port=Number(process.env.PORT||7777),maxPlayers=100,clients=new Map();
const vehicles=[{id:"utility",type:"utility",x:-18,z:12,yaw:0,health:700,maxHealth:700,occupant:null},{id:"ifv",type:"ifv",x:22,z:18,yaw:0,health:1800,maxHealth:1800,occupant:null},{id:"tank",type:"tank",x:55,z:22,yaw:0,health:2600,maxHealth:2600,occupant:null},{id:"pickup",type:"pickup",x:-52,z:24,yaw:0,health:500,maxHealth:500,occupant:null}];
const sectors=[{id:"A",x:-250,z:-220,owner:null,capturingFaction:null,progress:0},{id:"B",x:-80,z:210,owner:null,capturingFaction:null,progress:0},{id:"C",x:160,z:-150,owner:null,capturingFaction:null,progress:0},{id:"D",x:320,z:220,owner:null,capturingFaction:null,progress:0},{id:"E",x:540,z:-80,owner:null,capturingFaction:null,progress:0},{id:"F",x:700,z:340,owner:null,capturingFaction:null,progress:0}];
const MATCH_DURATION=1200,STARTING_TICKETS=300;
const match={phase:"waiting",remaining:MATCH_DURATION,tickets:{zsu:STARTING_TICKETS,occupier:STARTING_TICKETS},winner:null,bleedClock:0};\nconst world={minute:8*60,weather:"clear",weatherClock:0};
function resetMatch(){match.phase="waiting";match.remaining=MATCH_DURATION;match.tickets={zsu:STARTING_TICKETS,occupier:STARTING_TICKETS};match.winner=null;match.bleedClock=0;for(const s of sectors){s.owner=null;s.capturingFaction=null;s.progress=0;}}
function startMatch(){if(match.phase!=="waiting")return;match.phase="active";match.remaining=MATCH_DURATION;match.tickets={zsu:STARTING_TICKETS,occupier:STARTING_TICKETS};match.winner=null;match.bleedClock=0;}
const weapons={ak74:{damage:34,cooldown:280,range:38,cone:.105,magazine:30},dmr:{damage:65,cooldown:720,range:90,cone:.035,magazine:10},shotgun:{damage:75,cooldown:850,range:12,cone:.24,magazine:8}};
const classes={rifleman:{weapon:"ak74",ammo:30},medic:{weapon:"ak74",ammo:30},marksman:{weapon:"dmr",ammo:10},engineer:{weapon:"shotgun",ammo:8}};
const roleNames=Object.keys(classes);
function assignSquads(){
 const roster=[...clients.values()].filter(p=>p.joined);
 for(const faction of ["zsu","occupier"]){
  const team=roster.filter(p=>p.faction===faction).sort((a,b)=>a.joinedAt-b.joinedAt);
  const counts=Array(8).fill(0);
  for(const p of team){let squad=p.squad;if(!Number.isInteger(squad)||squad<1||squad>8||counts[squad-1]>=8){squad=counts.findIndex(n=>n<8)+1;p.squad=squad;}counts[squad-1]++;}
 }
}

const http=createServer((req,res)=>{if(req.method!=="GET"||(req.url!=="/"&&req.url!=="/health")){res.writeHead(404);res.end();return}res.writeHead(200,{"content-type":"application/json","cache-control":"no-store"});res.end(JSON.stringify({game:"Nezlamnyi Rubizh",mode:"online-only",players:[...clients.values()].filter(p=>p.joined).length,maxPlayers,protocol:1}))});
const wss=new WebSocketServer({server:http,maxPayload:1024});
let shuttingDown=false;
function gracefulShutdown(signal){
  if(shuttingDown)return;
  shuttingDown=true;
  console.log(signal+" received; closing online sessions");
  for(const ws of wss.clients){try{send(ws,{type:"server_shutdown",reason:"Сервер перезапускається. Підключись повторно."});ws.close(1012,"server restart")}catch{}}
  const force=setTimeout(()=>process.exit(0),25000);
  force.unref();
  http.close(()=>process.exit(0));
}
process.on("SIGTERM",()=>gracefulShutdown("SIGTERM"));
process.on("SIGINT",()=>gracefulShutdown("SIGINT"));
function send(ws,data){if(ws?.readyState===1)ws.send(JSON.stringify(data))}
function broadcast(){const players=[...clients.values()].filter(p=>p.joined).map(p=>({id:p.id,x:p.x,z:p.z,yaw:p.yaw,faction:p.faction,squad:p.squad,role:p.role,health:p.health,kills:p.kills,alive:p.alive,vehicleId:p.vehicleId}));const packet=JSON.stringify({type:"state",players,vehicles:vehicles.map(v=>({id:v.id,type:v.type,x:v.x,z:v.z,yaw:v.yaw,health:v.health,maxHealth:v.maxHealth,occupant:v.occupant})),sectors,match:{phase:match.phase,remaining:match.remaining,tickets:{...match.tickets},winner:match.winner},world:{minute:world.minute,weather:world.weather}});for(const c of wss.clients)if(c.readyState===1) c.send(packet)}
function nearestTarget(shooter){const spec=weapons[shooter.weapon]||weapons.ak74;let best=null,bestDist=spec.range;for(const p of clients.values()){if(!p.joined||!p.alive||p.id===shooter.id||p.faction===shooter.faction)continue;const dx=p.x-shooter.x,dz=p.z-shooter.z,d=Math.hypot(dx,dz);if(d>bestDist)continue;const angle=Math.atan2(dx,dz),diff=Math.atan2(Math.sin(angle-shooter.yaw),Math.cos(angle-shooter.yaw));if(Math.abs(diff)>spec.cone)continue;if(d<bestDist){best=p;bestDist=d}}return best}
function nearestVehicleTarget(shooter){const spec=weapons[shooter.weapon]||weapons.ak74;let best=null,bestDist=spec.range;for(const v of vehicles){if(v.health<=0)continue;const dx=v.x-shooter.x,dz=v.z-shooter.z,d=Math.hypot(dx,dz);if(d>bestDist)continue;const angle=Math.atan2(dx,dz),diff=Math.atan2(Math.sin(angle-shooter.yaw),Math.cos(angle-shooter.yaw));if(Math.abs(diff)>spec.cone*1.8)continue;if(d<bestDist){best=v;bestDist=d}}return best}

wss.on("connection",ws=>{if(clients.size>=maxPlayers){send(ws,{type:"reject",reason:"Сервер заповнений"});ws.close(1013);return}
const p={id:randomUUID(),x:0,z:0,yaw:0,faction:"zsu",squad:1,role:"rifleman",health:100,kills:0,ammo:30,weapon:"ak74",vehicleId:null,alive:true,joined:false,joinedAt:Date.now(),lastMessage:0,lastMove:0,lastShot:0,lastHorn:0,lastHeal:0};
clients.set(ws,p);
ws.on("message",raw=>{const now=Date.now();if(now-p.lastMessage<25)return;p.lastMessage=now;let d;try{d=JSON.parse(raw.toString())}catch{return}
if(d.type==="join"&&!p.joined&&d.protocol===1){p.joined=true;if(match.phase==="waiting")startMatch();p.faction=d.faction==="occupier"?"occupier":"zsu";if([...clients.values()].filter(q=>q.joined&&q.faction===p.faction).length>=50){send(ws,{type:"reject",reason:"У цій фракції вже 50 бійців. Обери іншу сторону."});ws.close(1008);return;}p.x=p.faction==="zsu"?-350:350;p.z=0;assignSquads();send(ws,{type:"welcome",accepted:true,id:p.id,maxPlayers,health:p.health,ammo:p.ammo,x:p.x,z:p.z,squad:p.squad,role:p.role});broadcast();return}
if(!p.joined)return;
if(d.type==="class"&&p.alive&&typeof d.role==="string"&&Object.hasOwn(classes,d.role)){p.role=d.role;p.weapon=classes[p.role].weapon;p.ammo=classes[p.role].ammo;send(ws,{type:"combat",health:p.health,ammo:p.ammo,kills:p.kills,weapon:p.weapon,role:p.role,hit:false});return}
if(d.type==="heal"&&p.alive&&p.role==="medic"&&now-p.lastHeal>=20000){const target=[...clients.values()].filter(q=>q.joined&&q.alive&&q.faction===p.faction&&q.id!==p.id&&q.health<100&&Math.hypot(q.x-p.x,q.z-p.z)<=8).sort((a,b)=>a.health-b.health)[0];if(target){target.health=Math.min(100,target.health+40);p.lastHeal=now;const targetSocket=[...clients.entries()].find(([,v])=>v===target)?.[0];send(targetSocket,{type:"combat",health:target.health,ammo:target.ammo,kills:target.kills,healed:true});send(ws,{type:"combat",health:p.health,ammo:p.ammo,kills:p.kills,healed:true});broadcast()}else send(ws,{type:"notice",message:"Поруч немає пораненого союзника."});return}
if(d.type==="repair"&&p.alive&&p.role==="engineer"&&now-p.lastHeal>=15000){const v=vehicles.filter(v=>v.health<v.maxHealth&&Math.hypot(v.x-p.x,v.z-p.z)<=8).sort((a,b)=>a.health-b.health)[0];if(v){v.health=Math.min(v.maxHealth,v.health+250);p.lastHeal=now;send(ws,{type:"notice",message:"Техніку відремонтовано."});broadcast()}return}
if(d.type==="enter_vehicle"&&p.alive&&!p.vehicleId){const v=vehicles.find(v=>v.id===d.id);if(!v||v.health<=0||v.occupant)return;if(Math.hypot(v.x-p.x,v.z-p.z)>7)return;v.occupant=p.id;p.vehicleId=v.id;p.x=v.x;p.z=v.z;send(ws,{type:"vehicle",vehicleId:v.id,entered:true,x:v.x,z:v.z});broadcast();return}
if(d.type==="exit_vehicle"&&p.alive&&p.vehicleId){const v=vehicles.find(v=>v.id===p.vehicleId);if(v){v.occupant=null;p.x=v.x+3;p.z=v.z+2;}p.vehicleId=null;send(ws,{type:"vehicle",vehicleId:null,entered:false,x:p.x,z:p.z});broadcast();return}
if(d.type==="move"&&p.alive){const x=Number(d.x),z=Number(d.z),yaw=Number(d.yaw);if(![x,z,yaw].every(Number.isFinite)||Math.abs(x)>900||Math.abs(z)>900)return;const elapsed=Math.min(.25,Math.max(.01,(now-(p.lastMove||now-100))/1000)),v=p.vehicleId?vehicles.find(v=>v.id===p.vehicleId):null,maxStep=(v?20:8)*elapsed+.25;if(Math.hypot(x-p.x,z-p.z)>maxStep)return;p.x=x;p.z=z;p.yaw=yaw;p.lastMove=now;if(v){v.x=x;v.z=z;v.yaw=yaw;}return}
if(d.type==="fire"&&p.alive){if(typeof d.weapon==="string"&&weapons[d.weapon])p.weapon=d.weapon;const spec=weapons[p.weapon]||weapons.ak74;if(now-p.lastShot<spec.cooldown||p.ammo<=0)return;p.lastShot=now;p.ammo--;const target=nearestTarget(p);if(target){target.health=Math.max(0,target.health-spec.damage);send([...clients.entries()].find(([,v])=>v===target)?.[0],{type:"combat",health:target.health,ammo:target.ammo,kills:target.kills,hit:true});if(target.health===0){target.alive=false;if(target.vehicleId){const occupied=vehicles.find(v=>v.id===target.vehicleId);if(occupied)occupied.occupant=null;target.vehicleId=null;}p.kills++;send(ws,{type:"combat",health:p.health,ammo:p.ammo,kills:p.kills,hit:true});setTimeout(()=>{if(clients.size&&target.joined){target.health=100;target.alive=true;target.x=target.faction==="zsu"?-350:350;target.z=0;for(const [sock,v] of clients)if(v===target)send(sock,{type:"combat",health:target.health,ammo:target.ammo,kills:target.kills,hit:false})}},5000)}}if(!target){const vehicleTarget=nearestVehicleTarget(p);if(vehicleTarget){vehicleTarget.health=Math.max(0,vehicleTarget.health-Math.round(spec.damage*3));if(vehicleTarget.health===0&&vehicleTarget.occupant){const occupant=[...clients.entries()].find(([,q])=>q.id===vehicleTarget.occupant);if(occupant){occupant[1].vehicleId=null;occupant[1].x=vehicleTarget.x+4;occupant[1].z=vehicleTarget.z+3;send(occupant[0],{type:"vehicle",vehicleId:null,entered:false,x:occupant[1].x,z:occupant[1].z});}vehicleTarget.occupant=null;}send(ws,{type:"notice",message:vehicleTarget.health===0?"Техніку знищено. Інженер може відремонтувати її.":"Влучання по техніці: "+vehicleTarget.health+" HP."});}}send(ws,{type:"combat",health:p.health,ammo:p.ammo,kills:p.kills,hit:!!target});broadcast();return}
if(d.type==="horn"&&p.alive&&p.vehicleId&&now-p.lastHorn>1500){p.lastHorn=now;const packet=JSON.stringify({type:"horn",vehicleId:p.vehicleId,playerId:p.id});for(const client of wss.clients)if(client.readyState===1)client.send(packet);return}
if(d.type==="weapon"&&p.alive&&typeof d.weapon==="string"&&weapons[d.weapon]){p.weapon=d.weapon;p.ammo=weapons[p.weapon].magazine;send(ws,{type:"combat",health:p.health,ammo:p.ammo,kills:p.kills,weapon:p.weapon,hit:false});return}
if(d.type==="reload"&&p.alive){p.ammo=(weapons[p.weapon]||weapons.ak74).magazine;send(ws,{type:"combat",health:p.health,ammo:p.ammo,kills:p.kills,hit:false});}
});
ws.on("close",()=>{if(p.vehicleId){const occupied=vehicles.find(v=>v.id===p.vehicleId);if(occupied)occupied.occupant=null;}p.joined=false;clients.delete(ws);assignSquads();if(![...clients.values()].some(client=>client.joined))resetMatch();broadcast()});
});
setInterval(()=>{world.minute=(world.minute+1)%1440;world.weatherClock++;if(world.weatherClock>=180){world.weatherClock=0;world.weather=({clear:"cloudy",cloudy:"rain",rain:"fog",fog:"clear"})[world.weather]||"clear";}for(const s of sectors){const nearby=[...clients.values()].filter(p=>p.joined&&p.alive&&Math.hypot(p.x-s.x,p.z-s.z)<=48);const zsu=nearby.filter(p=>p.faction==="zsu").length,occupiers=nearby.filter(p=>p.faction==="occupier").length;const present=zsu>0&&occupiers===0?"zsu":occupiers>0&&zsu===0?"occupier":null;if(!present)continue;if(s.owner===present){s.capturingFaction=null;s.progress=0;continue}if(s.capturingFaction!==present){s.capturingFaction=present;s.progress=0}s.progress=Math.min(100,s.progress+(s.owner?5:10));if(s.progress>=100){s.owner=present;s.capturingFaction=null;s.progress=0}}
if(match.phase==="active"){match.remaining=Math.max(0,match.remaining-1);const zsuCount=sectors.filter(s=>s.owner==="zsu").length,occupierCount=sectors.filter(s=>s.owner==="occupier").length;match.bleedClock++;if(match.bleedClock>=5){match.bleedClock=0;if(zsuCount>occupierCount)match.tickets.occupier=Math.max(0,match.tickets.occupier-1);else if(occupierCount>zsuCount)match.tickets.zsu=Math.max(0,match.tickets.zsu-1);}if(match.remaining===0||match.tickets.zsu===0||match.tickets.occupier===0){match.phase="finished";match.winner=match.tickets.zsu===match.tickets.occupier? "draw":match.tickets.zsu>match.tickets.occupier?"zsu":"occupier";}}
},1000);
setInterval(broadcast,100);http.listen(port,"0.0.0.0",()=>console.log("Online-only 3D server listening on "+port));
