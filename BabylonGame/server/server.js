import {createServer} from "node:http";
import {WebSocketServer} from "ws";
import {randomUUID} from "node:crypto";
import {completeSectorCapture,consumeSupply} from "./economy.js";
import {createReadStream,existsSync,statSync} from "node:fs";
import {extname,resolve,sep} from "node:path";
const port=Number(process.env.PORT||7777),maxPlayers=100,BOT_WAIT_SECONDS=Math.max(1,Number(process.env.BOT_WAIT_SECONDS||60)),JOIN_TIMEOUT_MS=Math.max(100,Number(process.env.JOIN_TIMEOUT_MS||10000)),clients=new Map(),bots=[];let botCounter=0,waitingClock=0;
function allPlayers(){return [...clients.values()].filter(p=>p.joined).concat(bots);}
function findNearbyClearPosition(x,z,excludeId=null,excludeVehicleId=null){
 const active=allPlayers().filter(p=>p.alive&&p.id!==excludeId);
 for(const radius of [3.5,5,7,10,14]){
  for(let slot=0;slot<8;slot++){
   const angle=slot*Math.PI/4,point={x:x+Math.cos(angle)*radius,z:z+Math.sin(angle)*radius};
   if(Math.abs(point.x)>1790||Math.abs(point.z)>1790||vehicleCollisionBlocked(point.x,point.z,point.x,point.z,.9,excludeVehicleId))continue;
   if(active.some(p=>Math.hypot(p.x-point.x,p.z-point.z)<2.8))continue;
   return point;
  }
 }
 return {x:x+16,z:z+16};
}
function findSpawnPosition(faction,excludeId=null){
 const centerX=faction==="zsu"?-700:700,active=allPlayers().filter(p=>p.alive&&p.faction===faction&&p.id!==excludeId);
 const candidates=[{x:centerX,z:0}];
 for(let ring=1;ring<=20;ring++){
  const radius=ring*5;
  for(let slot=0;slot<16;slot++){
   const angle=slot*Math.PI/8+(ring%2)*Math.PI/16;
   candidates.push({x:centerX+Math.cos(angle)*radius,z:Math.sin(angle)*radius});
  }
 }
 for(const point of candidates){
  if(vehicleCollisionBlocked(point.x,point.z,point.x,point.z,.9))continue;
  if(active.some(p=>Math.hypot(p.x-point.x,p.z-point.z)<3.6))continue;
  return point;
 }
 return {x:centerX,z:42};
}
const vehicles=[{id:"utility",type:"utility",faction:"zsu",x:-36,z:24,spawnX:-36,spawnZ:24,yaw:0,health:700,maxHealth:700,occupant:null},{id:"ifv",type:"ifv",faction:"occupier",x:44,z:36,spawnX:44,spawnZ:36,yaw:0,health:1800,maxHealth:1800,occupant:null},{id:"tank",type:"tank",faction:"zsu",x:-104,z:48,spawnX:-104,spawnZ:48,yaw:0,health:2600,maxHealth:2600,occupant:null},{id:"pickup",type:"pickup",faction:"occupier",x:110,z:44,spawnX:110,spawnZ:44,yaw:0,health:500,maxHealth:500,occupant:null},{id:"quad",type:"quad",faction:"zsu",x:-190,z:96,spawnX:-190,spawnZ:96,yaw:0,health:350,maxHealth:350,occupant:null},{id:"buggy",type:"buggy",faction:"occupier",x:210,z:116,spawnX:210,spawnZ:116,yaw:0,health:450,maxHealth:450,occupant:null},{id:"motorcycle",type:"motorcycle",faction:"zsu",x:-250,z:150,spawnX:-250,spawnZ:150,yaw:0,health:250,maxHealth:250,occupant:null}];
const sectors=[{id:"A",name:"Гуляйполе",x:820,z:600,owner:null,capturingFaction:null,progress:0},{id:"B",name:"Запоріжжя",x:540,z:260,owner:null,capturingFaction:null,progress:0},{id:"C",name:"Дніпро",x:460,z:-140,owner:null,capturingFaction:null,progress:0},{id:"D",name:"Харків",x:860,z:-460,owner:null,capturingFaction:null,progress:0},{id:"E",name:"Бердянськ",x:1140,z:920,owner:null,capturingFaction:null,progress:0},{id:"F",name:"Донецьк",x:1380,z:240,owner:null,capturingFaction:null,progress:0}];
const worldObstacles=[];
const cityCenters=[[-1300,-240],[-80,-40],[860,-460],[460,-140],[540,260],[820,600],[1140,920],[1380,240],[1640,-200]];
for(let city=0;city<cityCenters.length;city++){
 const [cx,cz]=cityCenters[city];
 for(let row=0;row<3;row++)for(let column=0;column<4;column++){
  const x=cx+(column-1.5)*48+(row%2)*5,z=cz+(row-1)*48;
  worldObstacles.push({x,z,halfX:14,halfZ:13});
 }
}
for(let i=0;i<144;i++){const x=((i*137)%2960)-1480,z=((i*229)%2960)-1480;if(Math.abs(x)<130&&Math.abs(z)<130)continue;worldObstacles.push({x,z,halfX:10,halfZ:9});}
worldObstacles.push({x:-700,z:-700,halfX:28,halfZ:28},{x:1520,z:-1240,halfX:76,halfZ:56},{x:1080,z:1040,halfX:36,halfZ:32},{x:-660,z:40,halfX:24,halfZ:16});
for(const base of [{x:-700,z:0},{x:700,z:0}]){
 for(let i=0;i<12;i++){
  const side=i<3?0:i<6?1:i<9?2:3,offset=i%3;
  const x=base.x+(side===1?54:side===3?-54:((offset-1)*36));
  const z=base.z+(side===0?-44:side===2?44:((offset-1)*30));
  worldObstacles.push({x,z,halfX:side%2?2.5:3.5,halfZ:side%2?3.5:2.5});
 }
}

function segmentIntersectsBox(x1,z1,x2,z2,box,radius=0){const minX=box.x-box.halfX-radius,maxX=box.x+box.halfX+radius,minZ=box.z-box.halfZ-radius,maxZ=box.z+box.halfZ+radius,dx=x2-x1,dz=z2-z1;let enter=0,leave=1;for(const [origin,delta,min,max] of [[x1,dx,minX,maxX],[z1,dz,minZ,maxZ]]){if(Math.abs(delta)<1e-8){if(origin<min||origin>max)return false;continue;}let a=(min-origin)/delta,b=(max-origin)/delta;if(a>b)[a,b]=[b,a];enter=Math.max(enter,a);leave=Math.min(leave,b);if(enter>leave)return false;}return leave>=0&&enter<=1;}
function worldPathBlocked(x1,z1,x2,z2,radius=.8){return worldObstacles.some(box=>segmentIntersectsBox(x1,z1,x2,z2,box,radius));}
function findCoverPosition(bot,threatX,threatZ){
 let best=null,bestScore=Infinity;
 for(const box of worldObstacles){
  const dx=box.x-threatX,dz=box.z-threatZ,length=Math.hypot(dx,dz)||1;
  const nx=dx/length,nz=dz/length;
  const edge=Math.max(box.halfX/Math.max(.001,Math.abs(nx)),box.halfZ/Math.max(.001,Math.abs(nz)))+2.4;
  for(const side of [-1,1]){
   const x=box.x+nx*edge+(-nz)*side*(Math.min(box.halfX,box.halfZ)+1.8);
   const z=box.z+nz*edge+nx*side*(Math.min(box.halfX,box.halfZ)+1.8);
   const fromBot=Math.hypot(x-bot.x,z-bot.z),fromThreat=Math.hypot(x-threatX,z-threatZ);
   if(fromBot>24||fromThreat>55||fromBot<2)continue;
   if(worldPathBlocked(bot.x,bot.z,x,z,.85))continue;
   if(!worldPathBlocked(threatX,threatZ,x,z,.45))continue;
   const score=fromBot+Math.abs(fromThreat-14)*.08;
   if(score<bestScore){bestScore=score;best={x,z};}
  }
 }
 return best;
}
const vehicleSpeeds={tank:11,ifv:16,utility:18,pickup:19,quad:17,buggy:22,motorcycle:24};
function vehicleMaxSpeed(vehicle){const parts=vehicle?.parts??{engine:100,mobility:100,steering:100};const engineFactor=parts.engine<=0?.28:parts.engine<35?.55:parts.engine<70?.78:1;const mobilityFactor=parts.mobility<=0?.35:parts.mobility<35?.6:parts.mobility<70?.82:1;return (vehicleSpeeds[vehicle?.type]??16)*engineFactor*mobilityFactor;}
function vehicleTurnRate(vehicle){const base={tank:.72,ifv:1.05,utility:1.25,pickup:1.3,quad:1.8,buggy:1.9,motorcycle:2.1}[vehicle?.type]??1;const steering=vehicle?.parts?.steering??100;return base*(steering<=0?.3:steering<35?.5:steering<70?.75:1);}
function clampVehicleYaw(vehicle,currentYaw,requestedYaw,elapsed){let delta=Math.atan2(Math.sin(requestedYaw-currentYaw),Math.cos(requestedYaw-currentYaw));const limit=vehicleTurnRate(vehicle)*Math.max(0,elapsed);delta=Math.max(-limit,Math.min(limit,delta));return currentYaw+delta;}
function hitVehiclePart(vehicle,shooterX,shooterZ,damage){const bearing=Math.atan2(shooterX-vehicle.x,shooterZ-vehicle.z)-vehicle.yaw;const angle=Math.atan2(Math.sin(bearing),Math.cos(bearing));const part=Math.abs(angle)<.72?"steering":Math.abs(angle)>2.42?"engine":"mobility";vehicle.parts??={engine:100,mobility:100,steering:100};vehicle.parts[part]=Math.max(0,vehicle.parts[part]-Math.max(1,Math.round(damage*.55)));return part;}
function vehicleCollisionBlocked(x1,z1,x2,z2,radius=.9,excludeVehicleId=null){
 if(worldPathBlocked(x1,z1,x2,z2,radius))return true;
 for(const vehicle of vehicles){
  if(vehicle.id===excludeVehicleId||vehicle.health<=0)continue;
  const half=vehicle.type==="tank"||vehicle.type==="ifv"?{x:4.8,z:3.2}:vehicle.type==="motorcycle"||vehicle.type==="quad"?{x:1.5,z:2.2}:{x:2.8,z:2.5};
  if(segmentIntersectsBox(x1,z1,x2,z2,{x:vehicle.x,z:vehicle.z,halfX:half.x,halfZ:half.z},radius))return true;
 }
 return false;
}
function shotPathBlocked(x1,z1,x2,z2,radius=.45,targetVehicleId=null){
 if(worldPathBlocked(x1,z1,x2,z2,radius))return true;
 for(const vehicle of vehicles){
  if(vehicle.id===targetVehicleId||vehicle.health<=0)continue;
  const half=vehicle.type==="tank"||vehicle.type==="ifv"?{x:4.8,z:3.2}:vehicle.type==="motorcycle"||vehicle.type==="quad"?{x:1.5,z:2.2}:{x:2.8,z:2.5};
  if(segmentIntersectsBox(x1,z1,x2,z2,{x:vehicle.x,z:vehicle.z,halfX:half.x,halfZ:half.z},radius))return true;
 }
 return false;
}
const MATCH_DURATION=1200,STARTING_TICKETS=300;
const match={phase:"waiting",remaining:MATCH_DURATION,tickets:{zsu:STARTING_TICKETS,occupier:STARTING_TICKETS},winner:null,bleedClock:0,restartClock:0};
const world={minute:8*60,weather:"clear",weatherClock:0};
function resetMatch(){waitingClock=0;match.phase="waiting";match.remaining=MATCH_DURATION;match.tickets={zsu:STARTING_TICKETS,occupier:STARTING_TICKETS};match.winner=null;match.bleedClock=0;match.restartClock=0;for(const s of sectors){s.owner=null;s.capturingFaction=null;s.progress=0;}for(const v of vehicles){v.health=v.maxHealth;v.occupant=null;v.x=v.spawnX;v.z=v.spawnZ;v.yaw=0;}}
function startMatch(){if(match.phase!=="waiting")return;waitingClock=0;match.phase="active";match.remaining=MATCH_DURATION;match.tickets={zsu:STARTING_TICKETS,occupier:STARTING_TICKETS};match.winner=null;match.bleedClock=0;}
const weapons={ak74:{damage:34,cooldown:280,range:38,cone:.105,magazine:30},dmr:{damage:65,cooldown:720,range:90,cone:.035,magazine:10},shotgun:{damage:75,cooldown:850,range:12,cone:.24,magazine:8}};
const classes={rifleman:{weapon:"ak74",ammo:30},medic:{weapon:"ak74",ammo:30},marksman:{weapon:"dmr",ammo:10},engineer:{weapon:"shotgun",ammo:8}};
const roleNames=Object.keys(classes);
function damageAtDistance(spec,distance){const ratio=Math.min(1,Math.max(0,distance/spec.range));const falloff=1-Math.max(0,ratio-.4)*.58;return Math.max(1,Math.round(spec.damage*falloff));}
function spawnBots(faction,count=4){
 for(let i=0;i<count&&allPlayers().length<maxPlayers;i++){
  const n=++botCounter,spawn=findSpawnPosition(faction),role=["rifleman","medic","engineer","marksman"][(i)%4],weapon=classes[role].weapon,magazine=weapons[weapon].magazine;spawn.x+=faction==="occupier"?82:-82;spawn.z+=(i-1.5)*8;
  bots.push({id:"bot-"+n,x:spawn.x,z:spawn.z,yaw:faction==="zsu"?Math.PI/2:-Math.PI/2,faction,squad:1,role,health:100,kills:0,ammo:magazine,reserveAmmo:magazine*3,ammoByWeapon:{[weapon]:magazine},reserveByWeapon:{[weapon]:magazine*3},weapon,vehicleId:null,alive:true,joined:true,isBot:true,joinedAt:Date.now(),lastShot:0,lastReloadAt:0,lastSupport:0,respawnAt:0,pathSide:n%2?1:-1,stuckTicks:0});
 }
}
function moveBotToward(bot,targetX,targetZ,distance,deltaSeconds=1){
 const desired=Math.atan2(targetX-bot.x,targetZ-bot.z);
 const step=Math.min(3.4*Math.max(.1,Math.min(.5,deltaSeconds)),Math.max(.6,distance-12));
 const side=bot.pathSide||((Number(bot.id.split("-").pop())%2)?1:-1);
 const offsets=[0,side*Math.PI/4,-side*Math.PI/4,side*Math.PI/2,-side*Math.PI/2,side*3*Math.PI/4,-side*3*Math.PI/4,Math.PI];
 const squadmates=allPlayers().filter(p=>p.isBot&&p.alive&&p.faction===bot.faction&&p.squad===bot.squad&&p.id!==bot.id);
 const squadCenter=squadmates.length?{x:squadmates.reduce((sum,p)=>sum+p.x,0)/squadmates.length,z:squadmates.reduce((sum,p)=>sum+p.z,0)/squadmates.length}:null;
 let best=null,bestScore=-Infinity;
 for(let rank=0;rank<offsets.length;rank++){
  const angle=desired+offsets[rank],x=bot.x+Math.sin(angle)*step,z=bot.z+Math.cos(angle)*step;
  if(worldPathBlocked(bot.x,bot.z,x,z,.9))continue;
  const remaining=Math.hypot(targetX-x,targetZ-z),progress=distance-remaining;
  const crowding=squadmates.reduce((penalty,mate)=>penalty+Math.max(0,6.5-Math.hypot(x-mate.x,z-mate.z))*2.4,0);
  const centerDrift=squadCenter?Math.max(0,Math.hypot(x-squadCenter.x,z-squadCenter.z)-26)*.22:0;
  const score=progress-Math.abs(offsets[rank])*.72-rank*.012-crowding-centerDrift;
  if(score>bestScore){bestScore=score;best={x,z,angle,rank};}
 }
 if(!best){for(let rank=0;rank<16;rank++){const angle=desired+rank*Math.PI/8,x=bot.x+Math.sin(angle)*.5,z=bot.z+Math.cos(angle)*.5;if(!worldPathBlocked(bot.x,bot.z,x,z,.35)){best={x,z,angle,rank};break;}}if(!best){bot.pathSide=-side;bot.stuckTicks=(bot.stuckTicks||0)+1;bot.yaw=desired+bot.pathSide*Math.PI/2;return;}}
 bot.x=best.x;bot.z=best.z;bot.yaw=best.angle;
 if(best.rank===0){bot.stuckTicks=0;}else{bot.stuckTicks=(bot.stuckTicks||0)+1;if(bot.stuckTicks>=4){bot.pathSide=-side;bot.stuckTicks=0;}}
}
function tickBots(now){
 const assignedMedicTargets=new Set(),assignedEngineerTargets=new Set();
 for(const bot of bots){
  if(!bot.alive){
   if(now>=bot.respawnAt){bot.health=100;bot.alive=true;const spawn=findSpawnPosition(bot.faction,bot.id);bot.x=spawn.x;bot.z=spawn.z;const magazine=weapons[bot.weapon]?.magazine??30;bot.ammo=magazine;bot.reserveAmmo=magazine*3;bot.ammoByWeapon[bot.weapon]=bot.ammo;bot.reserveByWeapon[bot.weapon]=bot.reserveAmmo;bot.lastSupport=0;bot.lastReloadAt=0;bot.pathSide=undefined;bot.stuckTicks=0;}
   continue;
  }
  const deltaSeconds=Math.min(.5,Math.max(.1,(now-(bot.lastThinkAt||now-1000))/1000));bot.lastThinkAt=now;bot.aiTicks=(bot.aiTicks||0)+1;
  let supportTarget=null;
  if(bot.role==="medic"){
   const wounded=allPlayers().filter(p=>p.alive&&p.faction===bot.faction&&p.id!==bot.id&&!assignedMedicTargets.has(p.id)&&p.health<=75&&now-(p.lastBotHeal||0)>=12000).sort((a,b)=>(a.health-b.health)||(Math.hypot(a.x-bot.x,a.z-bot.z)-Math.hypot(b.x-bot.x,b.z-bot.z)))[0];
   if(wounded)assignedMedicTargets.add(wounded.id);
   if(wounded){
    const distance=Math.hypot(wounded.x-bot.x,wounded.z-bot.z);
    if(distance<=9&&!shotPathBlocked(bot.x,bot.z,wounded.x,wounded.z,.4)&&now-(bot.lastSupport||0)>=12000){wounded.health=Math.min(100,wounded.health+35);bot.lastSupport=now;wounded.lastBotHeal=now;const woundedSocket=[...clients.entries()].find(([,p])=>p===wounded)?.[0];if(woundedSocket)send(woundedSocket,{type:"combat",health:wounded.health,ammo:wounded.ammo,reserveAmmo:wounded.reserveAmmo,kills:wounded.kills,healed:true});}
    else if(distance>9||shotPathBlocked(bot.x,bot.z,wounded.x,wounded.z,.4))supportTarget={x:wounded.x,z:wounded.z};
   }
  }
  if(bot.role==="engineer"){
   const damaged=vehicles.filter(v=>v.faction===bot.faction&&!assignedEngineerTargets.has(v.id)&&(v.health<v.maxHealth||(v.parts&&Object.values(v.parts).some(value=>value<100)))&&now-(v.lastBotRepair||0)>=18000).sort((a,b)=>((a.health/a.maxHealth)-(b.health/b.maxHealth))||(Math.hypot(a.x-bot.x,a.z-bot.z)-Math.hypot(b.x-bot.x,b.z-bot.z)))[0];
   if(damaged)assignedEngineerTargets.add(damaged.id);
   if(damaged){
    const distance=Math.hypot(damaged.x-bot.x,damaged.z-bot.z);
    if(distance<=10&&!shotPathBlocked(bot.x,bot.z,damaged.x,damaged.z,.5,damaged.id)&&now-(bot.lastSupport||0)>=18000){damaged.health=Math.min(damaged.maxHealth,damaged.health+90);damaged.parts??={engine:100,mobility:100,steering:100};for(const part of Object.keys(damaged.parts))damaged.parts[part]=Math.min(100,damaged.parts[part]+25);damaged.lastBotRepair=now;bot.lastSupport=now;}
    else if(distance>10||shotPathBlocked(bot.x,bot.z,damaged.x,damaged.z,.5,damaged.id))supportTarget={x:damaged.x,z:damaged.z};
   }
  }
  const squadmates=allPlayers().filter(p=>p.isBot&&p.alive&&p.faction===bot.faction&&p.squad===bot.squad);
  const squadCenter=squadmates.length?{x:squadmates.reduce((sum,p)=>sum+p.x,0)/squadmates.length,z:squadmates.reduce((sum,p)=>sum+p.z,0)/squadmates.length}:{x:bot.x,z:bot.z};
  const enemies=allPlayers().filter(p=>p.alive&&p.faction!==bot.faction&&p.id!==bot.id);
  const threatScore=target=>{
   const distance=Math.hypot(target.x-bot.x,target.z-bot.z);
   const squadDistance=Math.hypot(target.x-squadCenter.x,target.z-squadCenter.z);
   const visible=!shotPathBlocked(bot.x,bot.z,target.x,target.z,.45);
   const woundedBonus=(1-Math.max(0,Math.min(100,target.health))/100)*8;
   return distance+squadDistance*.3-(visible?16:0)-woundedBonus;
  };
  const enemy=enemies.sort((a,b)=>threatScore(a)-threatScore(b))[0];
  let targetX,targetZ;
  if(enemy){
   const memberIndex=Math.max(0,squadmates.findIndex(p=>p.id===bot.id));
   const flankAngle=(memberIndex/Math.max(1,squadmates.length))*Math.PI*2+(bot.squad||1)*.37;
   targetX=enemy.x+Math.sin(flankAngle)*13;
   targetZ=enemy.z+Math.cos(flankAngle)*13;
  }
  else{const sector=sectors.filter(s=>s.owner!==bot.faction).sort((a,b)=>Math.hypot(a.x-bot.x,a.z-bot.z)-Math.hypot(b.x-bot.x,b.z-bot.z))[0];targetX=sector?.x??0;targetZ=sector?.z??0;}
  if(supportTarget){targetX=supportTarget.x;targetZ=supportTarget.z;}
  if(enemy&&bot.lastDamageAt&&now-bot.lastDamageAt<8000&&Number.isFinite(bot.lastAttackerX)&&Number.isFinite(bot.lastAttackerZ)){
   if(!bot.coverUntil||now>=bot.coverUntil||!bot.coverTarget){bot.coverTarget=findCoverPosition(bot,bot.lastAttackerX,bot.lastAttackerZ);bot.coverUntil=now+2200;}
   if(bot.coverTarget){targetX=bot.coverTarget.x;targetZ=bot.coverTarget.z;}
  }else{bot.coverTarget=null;bot.coverUntil=0;}
  const dx=targetX-bot.x,dz=targetZ-bot.z,distance=Math.hypot(dx,dz);bot.aiTargetX=targetX;bot.aiTargetZ=targetZ;bot.aiDistance=distance;
  if(distance>18)moveBotToward(bot,targetX,targetZ,distance,deltaSeconds);
  else if(distance>.1)bot.yaw=Math.atan2(dx,dz);
  if(enemy&&distance<38){
   const aimYaw=Math.atan2(enemy.x-bot.x,enemy.z-bot.z);
   const aimError=Math.atan2(Math.sin(aimYaw-bot.yaw),Math.cos(aimYaw-bot.yaw));
   const turnLimit=.22;
   bot.yaw+=Math.max(-turnLimit,Math.min(turnLimit,aimError));
   const aligned=Math.abs(aimError)<=turnLimit+.015;
   if(bot.ammo<=0&&bot.reserveAmmo>0&&now-(bot.lastReloadAt||0)>=1800){
    const magazine=weapons[bot.weapon]?.magazine??30,transfer=Math.min(magazine,bot.reserveAmmo);
    bot.ammo=transfer;bot.reserveAmmo-=transfer;bot.ammoByWeapon[bot.weapon]=bot.ammo;bot.reserveByWeapon[bot.weapon]=bot.reserveAmmo;bot.lastReloadAt=now;
   }
   if(aligned&&!shotPathBlocked(bot.x,bot.z,enemy.x,enemy.z,.45)&&bot.ammo>0&&now-bot.lastShot>1100){
    bot.lastShot=now;bot.ammo--;bot.ammoByWeapon[bot.weapon]=bot.ammo;enemy.health=Math.max(0,enemy.health-13);enemy.lastDamageAt=now;enemy.lastAttackerX=bot.x;enemy.lastAttackerZ=bot.z;
   const socket=[...clients.entries()].find(([,p])=>p===enemy)?.[0];
   if(socket)send(socket,{type:"combat",health:enemy.health,ammo:enemy.ammo,reserveAmmo:enemy.reserveAmmo,kills:enemy.kills,hit:true});
   if(enemy.health===0){
    enemy.alive=false;bot.kills++;
    if(enemy.vehicleId){
     const v=vehicles.find(v=>v.id===enemy.vehicleId);
     if(v){v.occupant=null;const exit=findNearbyClearPosition(v.x,v.z,enemy.id,v.id);enemy.x=exit.x;enemy.z=exit.z;}
     enemy.vehicleId=null;
     if(socket)send(socket,{type:"vehicle",vehicleId:null,entered:false,x:enemy.x,z:enemy.z});
    }
    if(enemy.isBot)enemy.respawnAt=now+5000;
    else setTimeout(()=>{
     if(clients.size&&enemy.joined){
      enemy.health=100;enemy.alive=true;const spawn=findSpawnPosition(enemy.faction,enemy.id);enemy.x=spawn.x;enemy.z=spawn.z;
      for(const [sock,p] of clients)if(p===enemy)send(sock,{type:"combat",health:enemy.health,ammo:enemy.ammo,reserveAmmo:enemy.reserveAmmo,kills:enemy.kills,hit:false});
     }
    },5000);
   }
   }
  }
 }
}
function assignSquads(){
 const roster=[...clients.values()].filter(p=>p.joined);
 for(const faction of ["zsu","occupier"]){
  const team=roster.filter(p=>p.faction===faction).sort((a,b)=>a.joinedAt-b.joinedAt);
  const counts=Array(8).fill(0);
  for(const p of team){let squad=p.squad;if(!Number.isInteger(squad)||squad<1||squad>8||counts[squad-1]>=8){squad=counts.findIndex(n=>n<8)+1;p.squad=squad;}counts[squad-1]++;}
 }
}

const staticRoot=resolve(process.env.STATIC_ROOT||"dist");
const contentTypes={".html":"text/html; charset=utf-8",".js":"text/javascript; charset=utf-8",".mjs":"text/javascript; charset=utf-8",".css":"text/css; charset=utf-8",".json":"application/json; charset=utf-8",".glb":"model/gltf-binary",".gltf":"model/gltf+json",".bin":"application/octet-stream",".png":"image/png",".jpg":"image/jpeg",".jpeg":"image/jpeg",".webp":"image/webp",".svg":"image/svg+xml",".mp3":"audio/mpeg",".ogg":"audio/ogg",".wav":"audio/wav",".ktx2":"image/ktx2",".wasm":"application/wasm"};
function healthPayload(){return {game:"Nezlamnyi Rubizh",mode:"online-only",players:allPlayers().length,realPlayers:[...clients.values()].filter(p=>p.joined).length,npcPlayers:bots.length,maxPlayers,protocol:1};}
const http=createServer((req,res)=>{
 if(req.method!=="GET"&&req.method!=="HEAD"){res.writeHead(405,{"allow":"GET, HEAD"});res.end();return;}
 if(req.url==="/health"||req.url==="/health/"){res.writeHead(200,{"content-type":"application/json; charset=utf-8","cache-control":"no-store"});res.end(JSON.stringify(healthPayload()));return;}
 if(!existsSync(staticRoot)){if(new URL(req.url,"http://localhost").pathname!=="/"){res.writeHead(404);res.end();return;}res.writeHead(503,{"content-type":"text/plain; charset=utf-8"});res.end("Browser client is not built. Run the production build first.");return;}
 let pathname;
 try{pathname=decodeURIComponent(new URL(req.url,"http://localhost").pathname);}catch{res.writeHead(400);res.end();return;}
 const requested=pathname==="/"? "index.html":pathname.replace(/^\/+/, "");
 let file=resolve(staticRoot,requested);
 if(file!==staticRoot&&!file.startsWith(staticRoot+sep)){res.writeHead(403);res.end();return;}
 if(existsSync(file)&&statSync(file).isDirectory())file=resolve(file,"index.html");
 if(!existsSync(file)||!statSync(file).isFile())file=resolve(staticRoot,"index.html");
 if(!file.startsWith(staticRoot+sep)&&file!==resolve(staticRoot,"index.html")){res.writeHead(403);res.end();return;}
 if(!existsSync(file)){res.writeHead(404);res.end();return;}
 const ext=extname(file).toLowerCase();
 res.writeHead(200,{"content-type":contentTypes[ext]||"application/octet-stream","cache-control":ext===".html"?"no-cache":"public, max-age=31536000, immutable","x-content-type-options":"nosniff"});
 if(req.method==="HEAD"){res.end();return;}
 createReadStream(file).pipe(res);
});
const wss=new WebSocketServer({server:http,maxPayload:32768,perMessageDeflate:false});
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

// Keep mobile clients and reverse proxies from silently retaining dead sockets.
// A missing pong removes the stale connection so it cannot occupy one of 100 slots.
const heartbeat=setInterval(()=>{
  for(const ws of wss.clients){
    if(ws.readyState!==1)continue;
    if(ws.isAlive===false){ws.terminate();continue;}
    ws.isAlive=false;
    try{ws.ping()}catch{ws.terminate();}
  }
},25000);
heartbeat.unref();

function broadcast(){const players=allPlayers().map(p=>({id:p.id,isBot:p.isBot===true,x:p.x,z:p.z,yaw:p.yaw,faction:p.faction,squad:p.squad,role:p.role,weapon:p.weapon,health:p.health,kills:p.kills,alive:p.alive,vehicleId:p.vehicleId}));const packet=JSON.stringify({type:"state",players,vehicles:vehicles.map(v=>({id:v.id,type:v.type,faction:v.faction,x:v.x,z:v.z,yaw:v.yaw,health:v.health,maxHealth:v.maxHealth,parts:v.parts??{engine:100,mobility:100,steering:100},occupant:v.occupant})),sectors,match:{phase:match.phase,remaining:match.remaining,tickets:{...match.tickets},winner:match.winner,restartClock:match.restartClock},world:{minute:world.minute,weather:world.weather}});for(const c of wss.clients)if(c.readyState===1) c.send(packet)}
function nearestTarget(shooter){const spec=weapons[shooter.weapon]||weapons.ak74;let best=null,bestDist=spec.range;for(const p of allPlayers()){if(!p.alive||p.id===shooter.id||p.faction===shooter.faction||p.vehicleId)continue;const dx=p.x-shooter.x,dz=p.z-shooter.z,d=Math.hypot(dx,dz);if(d>bestDist||shotPathBlocked(shooter.x,shooter.z,p.x,p.z,.45))continue;const angle=Math.atan2(dx,dz),diff=Math.atan2(Math.sin(angle-shooter.yaw),Math.cos(angle-shooter.yaw));const allowedCone=spec.cone*(Number(shooter.aimFocusUntil)>Date.now()?1.2:1);if(Math.abs(diff)>allowedCone)continue;if(d<bestDist){best=p;bestDist=d}}return best}
function nearestVehicleTarget(shooter){const spec=weapons[shooter.weapon]||weapons.ak74;let best=null,bestDist=spec.range;for(const v of vehicles){if(v.health<=0||v.faction===shooter.faction)continue;const dx=v.x-shooter.x,dz=v.z-shooter.z,d=Math.hypot(dx,dz);if(d>bestDist||shotPathBlocked(shooter.x,shooter.z,v.x,v.z,.6,v.id))continue;const angle=Math.atan2(dx,dz),diff=Math.atan2(Math.sin(angle-shooter.yaw),Math.cos(angle-shooter.yaw));if(Math.abs(diff)>spec.cone*1.8)continue;if(d<bestDist){best=v;bestDist=d}}return best}

wss.on("connection",ws=>{ws.isAlive=true;ws.on("pong",()=>{ws.isAlive=true});if(clients.size>=maxPlayers){send(ws,{type:"reject",reason:"Сервер заповнений"});ws.close(1013);return}
const p={id:randomUUID(),x:0,z:0,yaw:0,faction:"zsu",squad:1,role:"rifleman",health:100,kills:0,ammo:30,reserveAmmo:90,ammoByWeapon:{ak74:30,dmr:10,shotgun:8},reserveByWeapon:{ak74:90,dmr:30,shotgun:24},weapon:"ak74",vehicleId:null,alive:true,joined:false,joinedAt:Date.now(),lastMessage:0,lastMove:Date.now(),moveBudget:.35,lastShot:0,lastReloadAt:0,lastHorn:0,lastHeal:0,credits:500,cigarettes:0,energyDrinks:0,aimFocusUntil:0,energyBoostUntil:0};
clients.set(ws,p);
const joinTimeout=setTimeout(()=>{if(!p.joined){send(ws,{type:"reject",reason:"Час очікування входу минув. Підключись повторно."});ws.close(1008,"join timeout");}},JOIN_TIMEOUT_MS);joinTimeout.unref();
ws.on("message",raw=>{const now=Date.now();let d;try{d=JSON.parse(raw.toString())}catch{return}if(d?.type==="rtc_signal"||d?.type==="radio_join"){const elapsed=Math.max(0,now-(p.radioTokenAt||now))/1000;p.radioTokens=Math.min(48,(p.radioTokens??48)+elapsed*24);p.radioTokenAt=now;const cost=d.type==="radio_join"?4:1;if(p.radioTokens<cost)return;p.radioTokens-=cost;if(d.type==="radio_join"){if(now-(p.lastRadioJoin||0)<1000)return;p.lastRadioJoin=now;}}else{const messageInterval=d.type==="move"?20:(d.type==="fire"||d.type==="reload"?0:5);if(now-p.lastMessage<messageInterval)return;p.lastMessage=now;}
if(d.type==="join"&&!p.joined&&d.protocol===1){p.faction=d.faction==="occupier"?"occupier":"zsu";const realOpponents=[...clients.values()].filter(q=>q.joined&&q.faction!==p.faction);if(bots.length&&realOpponents.length){bots.length=0;resetMatch();}if([...clients.values()].filter(q=>q!==p&&q.joined&&q.faction===p.faction).length>=50){send(ws,{type:"reject",reason:"У цій фракції вже 50 бійців. Обери іншу сторону."});ws.close(1008);return;}p.joined=true;clearTimeout(joinTimeout);if(match.phase==="waiting"&&allPlayers().some(q=>q!==p&&q.faction!==p.faction))startMatch();const spawn=findSpawnPosition(p.faction,p.id);p.x=spawn.x;p.z=spawn.z;assignSquads();send(ws,{type:"welcome",accepted:true,id:p.id,maxPlayers,health:p.health,ammo:p.ammo,reserveAmmo:p.reserveAmmo,x:p.x,z:p.z,squad:p.squad,role:p.role,credits:p.credits,cigarettes:p.cigarettes,energyDrinks:p.energyDrinks});broadcast();return}
if(!p.joined)return;
if(d.type==="buy"){
 const catalog={cigarettes:{price:80,field:"cigarettes",label:"Пачку цигарок"},energyDrink:{price:60,field:"energyDrinks",label:"Енергетик"}};
 const item=catalog[d.item];
 if(!p.alive||!item){send(ws,{type:"notice",message:"Невідомий товар або персонаж недоступний."});return}
 if(p.credits<item.price){send(ws,{type:"notice",message:"Недостатньо коштів. Потрібно "+item.price+" кредитів."});return}
 if(p[item.field]>=10){send(ws,{type:"notice",message:"Досягнуто ліміту запасу цього товару (10)."});return}
 p.credits-=item.price;p[item.field]++;
 send(ws,{type:"inventory",credits:p.credits,cigarettes:p.cigarettes,energyDrinks:p.energyDrinks});
 send(ws,{type:"notice",message:"Куплено: "+item.label+"."});return;
}
if(d.type==="use_supply"){
 const result=consumeSupply(p,d.item,now);
 if(!result.ok){send(ws,{type:"notice",message:result.reason});return}
 send(ws,{type:"inventory",credits:p.credits,cigarettes:p.cigarettes,energyDrinks:p.energyDrinks});
 send(ws,{type:"buff",buff:result.buff,expiresAt:result.expiresAt,label:result.label});
 send(ws,{type:"notice",message:result.label+" активовано."});
 return;
}
if(d.type==="radio_join"){for(const [peerSocket,peer] of clients){if(peer.joined&&peer.id!==p.id&&peer.faction===p.faction&&peer.squad===p.squad){send(peerSocket,{type:"radio_peer",id:p.id});send(ws,{type:"radio_peer",id:peer.id});}}return}
if(d.type==="rtc_signal"&&typeof d.to==="string"&&d.signal&&JSON.stringify(d.signal).length<24000){const recipient=[...clients.entries()].find(([,peer])=>peer.joined&&peer.id===d.to&&peer.faction===p.faction&&peer.squad===p.squad);if(recipient)send(recipient[0],{type:"rtc_signal",from:p.id,signal:d.signal});return}
if(d.type==="class"&&p.alive&&typeof d.role==="string"&&Object.hasOwn(classes,d.role)){p.role=d.role;p.weapon=classes[p.role].weapon;p.ammo=p.ammoByWeapon[p.weapon];p.reserveAmmo=p.reserveByWeapon[p.weapon];send(ws,{type:"combat",health:p.health,ammo:p.ammo,reserveAmmo:p.reserveAmmo,kills:p.kills,weapon:p.weapon,role:p.role,hit:false});return}
if(d.type==="heal"&&p.alive&&p.role==="medic"&&now-p.lastHeal>=20000){const target=[...clients.values()].filter(q=>q.joined&&q.alive&&q.faction===p.faction&&q.id!==p.id&&q.health<100&&Math.hypot(q.x-p.x,q.z-p.z)<=8).sort((a,b)=>a.health-b.health)[0];if(target){target.health=Math.min(100,target.health+40);p.lastHeal=now;const targetSocket=[...clients.entries()].find(([,v])=>v===target)?.[0];send(targetSocket,{type:"combat",health:target.health,ammo:target.ammo,reserveAmmo:target.reserveAmmo,kills:target.kills,healed:true});send(ws,{type:"combat",health:p.health,ammo:p.ammo,reserveAmmo:p.reserveAmmo,kills:p.kills,healed:true});broadcast()}else send(ws,{type:"notice",message:"Поруч немає пораненого союзника."});return}
if(d.type==="repair"&&p.alive&&p.role==="engineer"&&now-p.lastHeal>=15000){const v=vehicles.filter(v=>v.health<v.maxHealth&&Math.hypot(v.x-p.x,v.z-p.z)<=8).sort((a,b)=>a.health-b.health)[0];if(v){v.health=Math.min(v.maxHealth,v.health+250);v.parts??={engine:100,mobility:100,steering:100};for(const part of Object.keys(v.parts))v.parts[part]=Math.min(100,v.parts[part]+35);p.lastHeal=now;send(ws,{type:"notice",message:"Техніку відремонтовано."});broadcast()}return}
if(d.type==="enter_vehicle"&&p.alive&&!p.vehicleId){const v=vehicles.find(v=>v.id===d.id);if(!v||v.health<=0||v.faction!==p.faction||v.occupant)return;if(Math.hypot(v.x-p.x,v.z-p.z)>7)return;v.occupant=p.id;p.vehicleId=v.id;p.moveBudget=1.4;p.lastMove=now;p.x=v.x;p.z=v.z;send(ws,{type:"vehicle",vehicleId:v.id,entered:true,x:v.x,z:v.z});broadcast();return}
if(d.type==="exit_vehicle"&&p.alive&&p.vehicleId){const v=vehicles.find(v=>v.id===p.vehicleId);if(v){v.occupant=null;const exit=findNearbyClearPosition(v.x,v.z,p.id,v.id);p.x=exit.x;p.z=exit.z;}p.vehicleId=null;p.moveBudget=.5;p.lastMove=now;send(ws,{type:"vehicle",vehicleId:null,entered:false,x:p.x,z:p.z});broadcast();return}
if(d.type==="move"&&p.alive){const x=Number(d.x),z=Number(d.z),yaw=Number(d.yaw);if(![x,z,yaw].every(Number.isFinite)||Math.abs(x)>1800||Math.abs(z)>1800)return;const elapsed=Math.min(.2,Math.max(0,(now-(p.lastMove||now))/1000)),v=p.vehicleId?vehicles.find(v=>v.id===p.vehicleId):null,speed=v?vehicleMaxSpeed(v):(Number(p.energyBoostUntil)>now?8.6:7.2),budgetCap=v?Math.max(1.8,speed*.2):.35;p.moveBudget=Math.min(budgetCap,(p.moveBudget??(v?1.4:.5))+speed*elapsed);const distance=Math.hypot(x-p.x,z-p.z);if(distance>p.moveBudget+.02||vehicleCollisionBlocked(p.x,p.z,x,z,v?2.2:.9,v?.id??null))return;p.moveBudget=Math.max(0,p.moveBudget-distance);p.x=x;p.z=z;p.yaw=v?clampVehicleYaw(v,p.yaw,yaw,elapsed):yaw;p.lastMove=now;if(v){v.x=x;v.z=z;v.yaw=p.yaw;}return}
if(d.type==="fire"&&p.alive){if(typeof d.weapon==="string"&&d.weapon!==p.weapon)return;const spec=weapons[p.weapon]||weapons.ak74;if(now-p.lastShot<spec.cooldown||p.ammo<=0)return;p.lastShot=now;p.ammo--;p.ammoByWeapon[p.weapon]=p.ammo;p.reserveAmmo=p.reserveByWeapon[p.weapon];const target=nearestTarget(p);if(target){const distance=Math.hypot(target.x-p.x,target.z-p.z),damage=damageAtDistance(spec,distance);target.health=Math.max(0,target.health-damage);target.lastDamageAt=now;target.lastAttackerX=p.x;target.lastAttackerZ=p.z;send([...clients.entries()].find(([,v])=>v===target)?.[0],{type:"combat",health:target.health,ammo:target.ammo,reserveAmmo:target.reserveAmmo,kills:target.kills,hit:true});if(target.health===0){target.alive=false;if(target.vehicleId){const occupied=vehicles.find(v=>v.id===target.vehicleId);if(occupied)occupied.occupant=null;target.vehicleId=null;target.moveBudget=.5;target.lastMove=now;}p.kills++;p.credits=Math.min(999999,p.credits+50);send(ws,{type:"combat",health:p.health,ammo:p.ammo,reserveAmmo:p.reserveAmmo,kills:p.kills,credits:p.credits,hit:true});if(target.isBot){target.respawnAt=now+5000;}else setTimeout(()=>{if(clients.size&&target.joined){target.health=100;target.alive=true;target.ammoByWeapon={ak74:30,dmr:10,shotgun:8};target.reserveByWeapon={ak74:90,dmr:30,shotgun:24};target.ammo=target.ammoByWeapon[target.weapon]??30;target.reserveAmmo=target.reserveByWeapon[target.weapon]??90;const spawn=findSpawnPosition(target.faction,target.id);target.x=spawn.x;target.z=spawn.z;for(const [sock,v] of clients)if(v===target)send(sock,{type:"combat",health:target.health,ammo:target.ammo,reserveAmmo:target.reserveAmmo,kills:target.kills,hit:false})}},5000)}}if(!target){const vehicleTarget=nearestVehicleTarget(p);if(vehicleTarget){const distance=Math.hypot(vehicleTarget.x-p.x,vehicleTarget.z-p.z),damage=damageAtDistance(spec,distance);vehicleTarget.health=Math.max(0,vehicleTarget.health-Math.round(damage*3));const damagedPart=hitVehiclePart(vehicleTarget,p.x,p.z,damage);if(vehicleTarget.health===0&&vehicleTarget.occupant){const occupant=[...clients.entries()].find(([,q])=>q.id===vehicleTarget.occupant);if(occupant){occupant[1].vehicleId=null;occupant[1].moveBudget=.5;occupant[1].lastMove=now;const exit=findNearbyClearPosition(vehicleTarget.x,vehicleTarget.z,occupant[1].id,vehicleTarget.id);occupant[1].x=exit.x;occupant[1].z=exit.z;send(occupant[0],{type:"vehicle",vehicleId:null,entered:false,x:occupant[1].x,z:occupant[1].z});}vehicleTarget.occupant=null;}const partNames={engine:"двигун",mobility:"ходова",steering:"кермування"};send(ws,{type:"notice",message:vehicleTarget.health===0?"Техніку знищено. Інженер може відремонтувати її.":"Влучання по техніці: "+vehicleTarget.health+" HP; пошкоджено "+partNames[damagedPart]+"."});}}send(ws,{type:"combat",health:p.health,ammo:p.ammo,reserveAmmo:p.reserveAmmo,kills:p.kills,hit:!!target});broadcast();return}
if(d.type==="horn"&&p.alive&&p.vehicleId&&now-p.lastHorn>1500){p.lastHorn=now;const packet=JSON.stringify({type:"horn",vehicleId:p.vehicleId,playerId:p.id});for(const client of wss.clients)if(client.readyState===1)client.send(packet);return}
if(d.type==="weapon"&&p.alive&&typeof d.weapon==="string"&&weapons[d.weapon]){p.weapon=d.weapon;p.ammo=p.ammoByWeapon[p.weapon]??weapons[p.weapon].magazine;p.reserveAmmo=p.reserveByWeapon[p.weapon]??0;send(ws,{type:"combat",health:p.health,ammo:p.ammo,reserveAmmo:p.reserveAmmo,kills:p.kills,weapon:p.weapon,hit:false});return}
if(d.type==="reload"&&p.alive){const capacity=(weapons[p.weapon]||weapons.ak74).magazine,needed=Math.max(0,capacity-p.ammo),available=p.reserveByWeapon[p.weapon]??0,transfer=Math.min(needed,available);if(transfer>0&&now-(p.lastReloadAt||0)>=850){p.lastReloadAt=now;p.ammo+=transfer;p.reserveByWeapon[p.weapon]=available-transfer;p.ammoByWeapon[p.weapon]=p.ammo;p.reserveAmmo=p.reserveByWeapon[p.weapon];}send(ws,{type:"combat",health:p.health,ammo:p.ammo,reserveAmmo:p.reserveAmmo,kills:p.kills,hit:false,reloading:transfer>0&&p.lastReloadAt===now});}
});
ws.on("close",()=>{clearTimeout(joinTimeout);if(p.vehicleId){const occupied=vehicles.find(v=>v.id===p.vehicleId);if(occupied)occupied.occupant=null;}p.joined=false;clients.delete(ws);assignSquads();const remaining=[...clients.values()].filter(client=>client.joined);if(!remaining.length){bots.length=0;resetMatch();}broadcast()});
});
setInterval(()=>{world.minute=(world.minute+1)%1440;const realPlayers=[...clients.values()].filter(p=>p.joined);if(match.phase==="waiting"&&realPlayers.length){waitingClock++;const zsuReal=realPlayers.some(p=>p.faction==="zsu"),occupierReal=realPlayers.some(p=>p.faction==="occupier");if(waitingClock>=BOT_WAIT_SECONDS&&bots.length===0&&zsuReal!==occupierReal){spawnBots(zsuReal?"occupier":"zsu",4);startMatch();}}world.weatherClock++;if(world.weatherClock>=180){world.weatherClock=0;world.weather=({clear:"cloudy",cloudy:"rain",rain:"fog",fog:"clear"})[world.weather]||"clear";}for(const s of sectors){const nearby=allPlayers().filter(p=>p.alive&&Math.hypot(p.x-s.x,p.z-s.z)<=48);const zsu=nearby.filter(p=>p.faction==="zsu").length,occupiers=nearby.filter(p=>p.faction==="occupier").length;const present=zsu>0&&occupiers===0?"zsu":occupiers>0&&zsu===0?"occupier":null;if(!present){if(s.progress>0){s.progress=Math.max(0,s.progress-5);if(s.progress===0)s.capturingFaction=null;}continue;}if(s.owner===present){s.capturingFaction=null;s.progress=0;continue}if(s.capturingFaction!==present){s.capturingFaction=present;s.progress=0}s.progress=Math.min(100,s.progress+(s.owner?5:10));if(s.progress>=100){const rewarded=completeSectorCapture(s,present,[...clients.values()]);for(const player of rewarded){const socket=[...clients.entries()].find(([,candidate])=>candidate===player)?.[0];if(socket){send(socket,{type:"inventory",credits:player.credits,cigarettes:player.cigarettes,energyDrinks:player.energyDrinks});send(socket,{type:"notice",message:"Сектор "+s.name+" захоплено! Нагорода: +100 кредитів."});}}}}
if(match.phase==="active"){match.remaining=Math.max(0,match.remaining-1);const zsuCount=sectors.filter(s=>s.owner==="zsu").length,occupierCount=sectors.filter(s=>s.owner==="occupier").length;match.bleedClock++;if(match.bleedClock>=5){match.bleedClock=0;if(zsuCount>occupierCount)match.tickets.occupier=Math.max(0,match.tickets.occupier-1);else if(occupierCount>zsuCount)match.tickets.zsu=Math.max(0,match.tickets.zsu-1);}if(match.remaining===0||match.tickets.zsu===0||match.tickets.occupier===0){match.phase="finished";match.winner=match.tickets.zsu===match.tickets.occupier? "draw":match.tickets.zsu>match.tickets.occupier?"zsu":"occupier";match.restartClock=20;}}else if(match.phase==="finished"&&[...clients.values()].some(p=>p.joined)){match.restartClock=Math.max(0,match.restartClock-1);if(match.restartClock===0){for(const s of sectors){s.owner=null;s.capturingFaction=null;s.progress=0;}for(const v of vehicles){v.health=v.maxHealth;v.occupant=null;v.x=v.spawnX;v.z=v.spawnZ;v.yaw=0;}match.phase="active";match.remaining=MATCH_DURATION;match.tickets={zsu:STARTING_TICKETS,occupier:STARTING_TICKETS};match.winner=null;match.bleedClock=0;}}
},1000);
setInterval(()=>tickBots(Date.now()),250);
setInterval(broadcast,100);http.listen(port,"0.0.0.0",()=>console.log("Online-only 3D server listening on "+port));
