import test from "node:test";
import assert from "node:assert/strict";
import {spawn} from "node:child_process";
import {fileURLToPath} from "node:url";
import WebSocket from "ws";

const port=18777;
const base=`http://127.0.0.1:${port}`;
let child;
let childError="";
const sockets=[];
async function waitForServerAt(url){
  for(let i=0;i<60;i++){
    if(child?.exitCode!==null&&child?.exitCode!==undefined)throw new Error("server exited before readiness (code "+child.exitCode+"): "+childError);
    try{const r=await fetch(url+"/health");if(r.ok)return}catch{}
    await new Promise(resolve=>setTimeout(resolve,100));
  }
  throw new Error("server did not become ready; pid="+child?.pid+"; exitCode="+child?.exitCode+"; signal="+child?.signalCode+"; stderr="+childError);
}
async function waitForServer(){return waitForServerAt(base)}
function waitForState(ws){return new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error("state timeout")),3000);const onMessage=raw=>{const d=JSON.parse(raw.toString());if(d.type==="state"){clearTimeout(timer);ws.off("message",onMessage);resolve(d)}};ws.on("message",onMessage)})}
function connectAt(targetPort,faction){
  return new Promise((resolve,reject)=>{
    const ws=new WebSocket(`ws://127.0.0.1:${targetPort}`);
    sockets.push(ws);
    const timer=setTimeout(()=>reject(new Error("welcome timeout")),4000);
    ws.on("error",reject);
    ws.on("message",raw=>{
      const d=JSON.parse(raw.toString());
      if(d.type==="welcome"){clearTimeout(timer);resolve({ws,data:d})}
    });
    ws.on("open",()=>ws.send(JSON.stringify({type:"join",protocol:1,faction})));
  });
}
function connect(faction){return connectAt(port,faction)}

test("online-only server handshake, factions and health endpoint",async t=>{
  child=spawn(process.execPath,["server/server.js"],{cwd:fileURLToPath(new URL("..",import.meta.url)),env:{...process.env,PORT:String(port)},stdio:["ignore","pipe","pipe"]});
  child.stdout.on("data",chunk=>{childError+=chunk.toString();});
  child.stderr.on("data",chunk=>{childError+=chunk.toString();});
  t.after(()=>{for(const ws of sockets)try{ws.close()}catch{};child?.kill("SIGTERM")});
  await waitForServer();
  const blue=await connect("zsu");
  assert.equal(blue.data.accepted,true);
  assert.equal(blue.data.credits,500);
  assert.equal(blue.data.cigarettes,0,"cigarettes must never be granted at spawn");
  assert.equal(blue.data.energyDrinks,0,"energy drinks must never be granted at spawn");
  await new Promise(resolve=>setTimeout(resolve,20));
  const waitInventory=()=>new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error("inventory packet timeout")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="inventory"){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet)}};blue.ws.on("message",handler)});
  const cigarettePurchase=waitInventory();
  blue.ws.send(JSON.stringify({type:"buy",item:"cigarettes"}));
  const cigaretteStock=await cigarettePurchase;
  assert.deepEqual({credits:cigaretteStock.credits,cigarettes:cigaretteStock.cigarettes,energyDrinks:cigaretteStock.energyDrinks},{credits:420,cigarettes:1,energyDrinks:0});
  await new Promise(resolve=>setTimeout(resolve,20));
  const energyPurchase=waitInventory();
  blue.ws.send(JSON.stringify({type:"buy",item:"energyDrink"}));
  const energyStock=await energyPurchase;
  assert.deepEqual({credits:energyStock.credits,cigarettes:energyStock.cigarettes,energyDrinks:energyStock.energyDrinks},{credits:360,cigarettes:1,energyDrinks:1});
  await new Promise(resolve=>setTimeout(resolve,20));
  const invalidBuyNotice=new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error("invalid purchase notice timeout")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="notice"&&packet.message.includes("Невідомий товар")){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet)}};blue.ws.on("message",handler)});
  blue.ws.send(JSON.stringify({type:"buy",item:"free_item"}));
  await invalidBuyNotice;
  await new Promise(resolve=>setTimeout(resolve,20));
  const waitBuff=(expected)=>new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error(expected+" buff packet timeout")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="buff"&&packet.buff===expected){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet)}};blue.ws.on("message",handler)});
  const energyBuff=waitBuff("energyBoostUntil");
  blue.ws.send(JSON.stringify({type:"use_supply",item:"energyDrink"}));
  const energyEffect=await energyBuff;
  assert.ok(energyEffect.expiresAt>Date.now());
  await new Promise(resolve=>setTimeout(resolve,20));
  const focusBuff=waitBuff("aimFocusUntil");
  blue.ws.send(JSON.stringify({type:"use_supply",item:"cigarettes"}));
  const focusEffect=await focusBuff;
  assert.ok(focusEffect.expiresAt>Date.now());
  await new Promise(resolve=>setTimeout(resolve,20));
  const emptyStockNotice=new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error("empty stock notice timeout")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="notice"&&packet.message.includes("немає в запасі")){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet)}};blue.ws.on("message",handler)});
  blue.ws.send(JSON.stringify({type:"use_supply",item:"energyDrink"}));
  await emptyStockNotice;
  const waitingState=await waitForState(blue.ws);
  assert.equal(waitingState.match.phase,"waiting");
  const red=await connect("occupier");
  assert.equal(red.data.accepted,true);
  const blue2=await connect("zsu");
  assert.equal(blue2.data.accepted,true);
  assert.notEqual(blue.data.id,red.data.id);
  const state=await waitForState(blue.ws);
  assert.equal(state.players.length,3);
  const blueSpawn=state.players.find(p=>p.id===blue.data.id),blue2Spawn=state.players.find(p=>p.id===blue2.data.id);
  assert.ok(Math.hypot(blueSpawn.x-blue2Spawn.x,blueSpawn.z-blue2Spawn.z)>=3.6,"same-faction players must not stack at spawn");
  assert.equal(state.vehicles.length,7);
  assert.ok(state.vehicles.every(v=>v.health===v.maxHealth&&v.health>0));
  assert.equal(state.sectors.length,6);
  assert.deepEqual(state.sectors.map(sector=>sector.name),["Гуляйполе","Запоріжжя","Дніпро","Харків","Бердянськ","Донецьк"]);
  assert.equal(state.match.phase,"active");
  assert.equal(state.match.remaining,1200);
  assert.deepEqual(state.match.tickets,{zsu:300,occupier:300});
  assert.ok(Number.isInteger(state.world.minute)&&state.world.minute>=0&&state.world.minute<1440);
  assert.ok(["clear","cloudy","rain","fog"].includes(state.world.weather));

  // Let the per-connection message throttle expire after the state packet.
  await new Promise(resolve=>setTimeout(resolve,50));
  // The server must accept plausible movement and reject a client-side teleport.
  blue.ws.send(JSON.stringify({type:"move",x:-699.8,z:0,yaw:0}));
  await new Promise(resolve=>setTimeout(resolve,180));
  const moved=await waitForState(blue.ws);
  const movedPlayer=moved.players.find(p=>p.id===blue.data.id);
  assert.ok(Math.abs(movedPlayer.x-(-699.8))<0.01);
  blue.ws.send(JSON.stringify({type:"move",x:900,z:900,yaw:0}));
  await new Promise(resolve=>setTimeout(resolve,180));
  const afterTeleport=await waitForState(blue.ws);
  const protectedPlayer=afterTeleport.players.find(p=>p.id===blue.data.id);
  assert.ok(Math.abs(protectedPlayer.x-(-699.8))<0.01);
  assert.ok(Math.abs(protectedPlayer.z)<0.01);
  // Repeated packets cannot exceed the server-side movement budget.
  const speedStart=protectedPlayer.x;
  for(let n=1;n<=20;n++){
    blue.ws.send(JSON.stringify({type:"move",x:speedStart+n*.28,z:0,yaw:0}));
    await new Promise(resolve=>setTimeout(resolve,30));
  }
  const speedState=await waitForState(blue.ws);
  const speedPlayer=speedState.players.find(p=>p.id===blue.data.id);
  assert.ok(speedPlayer.x-speedStart<=5.4,"movement budget must prevent packet-rate speed exploits");
  const beforeMapEdge=speedPlayer.x;
  blue.ws.send(JSON.stringify({type:"move",x:1801,z:0,yaw:0}));
  await new Promise(resolve=>setTimeout(resolve,120));
  const edgeState=await waitForState(blue.ws);
  assert.equal(edgeState.players.find(p=>p.id===blue.data.id).x,beforeMapEdge,"server must enforce the 3.6 km map boundary");
  // Role changes are authoritative and set the matching weapon loadout.
  const rolePacket=new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error("role packet timeout")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="combat"&&packet.role==="marksman"){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet)}};blue.ws.on("message",handler);});
  blue.ws.send(JSON.stringify({type:"class",role:"marksman"}));
  const roleState=await rolePacket;
  assert.equal(roleState.weapon,"dmr");
  assert.equal(roleState.ammo,10);
  assert.equal(roleState.reserveAmmo,30);
  const waitCombat=(predicate,label="combat")=>new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error(label+" packet timeout")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="combat"&&predicate(packet)){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet)}};blue.ws.on("message",handler);});
  let mismatchedWeaponAccepted=false;
  const mismatchHandler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="combat"&&packet.ammo!==10)mismatchedWeaponAccepted=true;};
  blue.ws.on("message",mismatchHandler);
  blue.ws.send(JSON.stringify({type:"fire",weapon:"ak74"}));
  await new Promise(resolve=>setTimeout(resolve,50));
  blue.ws.off("message",mismatchHandler);
  assert.equal(mismatchedWeaponAccepted,false);
  await new Promise(resolve=>setTimeout(resolve,40));
  const firedPacket=waitCombat(packet=>packet.ammo===9,"first shot");
  blue.ws.send(JSON.stringify({type:"fire",weapon:"dmr"}));
  const fired=await firedPacket;
  assert.equal(fired.reserveAmmo,30);
  await new Promise(resolve=>setTimeout(resolve,40));
  const reloadedPacket=waitCombat(packet=>packet.ammo===10&&packet.reserveAmmo===29,"first reload");
  blue.ws.send(JSON.stringify({type:"reload"}));
  const reloaded=await reloadedPacket;
  assert.equal(reloaded.reserveAmmo,29);
  // A rapid second reload must not bypass the authoritative reload cycle.
  await new Promise(resolve=>setTimeout(resolve,750));
  const secondShot=waitCombat(packet=>packet.ammo===9,"second shot");
  blue.ws.send(JSON.stringify({type:"fire",weapon:"dmr"}));
  await secondShot;
  const blockedReload=waitCombat(packet=>packet.ammo===9&&packet.reserveAmmo===29,"blocked reload");
  blue.ws.send(JSON.stringify({type:"reload"}));
  const reloadState=await blockedReload;
  assert.equal(reloadState.ammo,9);
  assert.equal(reloadState.reserveAmmo,29);
  const waitPacket=(socket,type)=>new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error(type+" packet timeout")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type===type){clearTimeout(timer);socket.off("message",handler);resolve(packet)}};socket.on("message",handler);});
  await new Promise(resolve=>setTimeout(resolve,40));
  const blueRadioPeer=waitPacket(blue.ws,"radio_peer"),blue2RadioPeer=waitPacket(blue2.ws,"radio_peer");
  blue.ws.send(JSON.stringify({type:"radio_join"}));
  assert.equal((await blueRadioPeer).id,blue2.data.id);
  assert.equal((await blue2RadioPeer).id,blue.data.id);
  const relayedSignal=waitPacket(blue2.ws,"rtc_signal");
  blue.ws.send(JSON.stringify({type:"rtc_signal",to:blue2.data.id,signal:{test:"squad-radio-signal"}}));
  const signalPacket=await relayedSignal;
  assert.equal(signalPacket.from,blue.data.id);
  assert.equal(signalPacket.signal.test,"squad-radio-signal");
  const candidatePackets=[];
  const candidateBurst=new Promise((resolve,reject)=>{
    const timer=setTimeout(()=>reject(new Error("rapid ICE candidate relay timeout")),2000);
    const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="rtc_signal"&&packet.signal?.candidate){candidatePackets.push(packet.signal.candidate);if(candidatePackets.length===3){clearTimeout(timer);blue2.ws.off("message",handler);resolve();}}};
    blue2.ws.on("message",handler);
  });
  for(let n=0;n<3;n++){await new Promise(resolve=>setTimeout(resolve,12));blue.ws.send(JSON.stringify({type:"rtc_signal",to:blue2.data.id,signal:{candidate:{candidate:"candidate-"+n}}}));}
  await candidateBurst;
  assert.deepEqual(candidatePackets.map(candidate=>candidate.candidate),["candidate-0","candidate-1","candidate-2"]);
  // A normal WebRTC ICE burst must survive without the old fixed 10 ms packet drop.
  const burstCandidates=[];
  const burstDone=new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error("ICE burst was throttled")),2000);const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="rtc_signal"&&packet.signal?.candidate?.candidate?.startsWith("burst-")){burstCandidates.push(packet.signal.candidate.candidate);if(burstCandidates.length===12){clearTimeout(timer);blue2.ws.off("message",handler);resolve();}}};blue2.ws.on("message",handler);});
  for(let n=0;n<12;n++)blue.ws.send(JSON.stringify({type:"rtc_signal",to:blue2.data.id,signal:{candidate:{candidate:"burst-"+n}}}));
  await burstDone;
  assert.equal(burstCandidates.length,12);
  await new Promise(resolve=>setTimeout(resolve,40));
  let crossFactionSignal=false;
  const crossFactionHandler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="rtc_signal")crossFactionSignal=true;};
  red.ws.on("message",crossFactionHandler);
  blue.ws.send(JSON.stringify({type:"rtc_signal",to:red.data.id,signal:{test:"must-not-cross-faction"}}));
  await new Promise(resolve=>setTimeout(resolve,80));
  red.ws.off("message",crossFactionHandler);
  assert.equal(crossFactionSignal,false);
  const health=await fetch(base+"/health").then(r=>r.json());
  assert.equal(health.mode,"online-only");
  assert.equal(health.players,3);
  assert.equal(health.realPlayers,3);
  assert.equal(health.npcPlayers,0);
  assert.equal(health.maxPlayers,100);
  const missing=await fetch(base+"/not-a-route");
  assert.equal(missing.status,404);

  // A new match starts from a clean state after the previous room empties.
  blue.ws.close();
  blue2.ws.close();
  red.ws.close();
  await new Promise(resolve=>setTimeout(resolve,120));
  const restarted=await connect("zsu");
  const freshState=await waitForState(restarted.ws);
  assert.equal(freshState.match.phase,"waiting");
  assert.equal(freshState.match.remaining,1200);
  assert.deepEqual(freshState.match.tickets,{zsu:300,occupier:300});
  assert.ok(freshState.sectors.every(sector=>sector.owner===null&&sector.progress===0));
  assert.ok(freshState.vehicles.every(vehicle=>vehicle.health===vehicle.maxHealth));
  const freshRed=await connect("occupier");
  const newRound=await waitForState(restarted.ws);
  assert.equal(newRound.match.phase,"active");
  assert.equal(newRound.players.length,2);
});

test("NPCs fill a missing faction only after the waiting period and leave room for real players",async t=>{
  const botPort=18780,botBase=`http://127.0.0.1:${botPort}`;
  child=spawn(process.execPath,["server/server.js"],{cwd:fileURLToPath(new URL("..",import.meta.url)),env:{...process.env,PORT:String(botPort),BOT_WAIT_SECONDS:"1",JOIN_TIMEOUT_MS:"180"},stdio:["ignore","pipe","pipe"]});
  child.stdout.on("data",chunk=>{childError+=chunk.toString();});
  child.stderr.on("data",chunk=>{childError+=chunk.toString();});
  t.after(()=>{for(const ws of sockets)try{ws.close()}catch{};child?.kill("SIGTERM")});
  await waitForServerAt(botBase);
  const blue=await connectAt(botPort,"zsu");
  const waiting=await waitForState(blue.ws);
  assert.equal(waiting.match.phase,"waiting");
  const reinforcementState=await new Promise((resolve,reject)=>{
    const timer=setTimeout(()=>reject(new Error("NPC reinforcement timeout")),5000);
    const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="state"&&packet.players.some(p=>p.isBot)){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet)}};
    blue.ws.on("message",handler);
  });
  const bots=reinforcementState.players.filter(p=>p.isBot);
  assert.equal(bots.length,4);
  assert.ok(bots.every(p=>p.faction==="occupier"));
  for(let i=0;i<bots.length;i++)for(let j=i+1;j<bots.length;j++)assert.ok(Math.hypot(bots[i].x-bots[j].x,bots[i].z-bots[j].z)>=3.6,"NPC reinforcements must use separated spawn positions");
  assert.equal(reinforcementState.match.phase,"active");
  const botHealth=await fetch(botBase+"/health").then(r=>r.json());
  assert.equal(botHealth.realPlayers,1);
  assert.equal(botHealth.npcPlayers,4);
  const idleSocket=new WebSocket(`ws://127.0.0.1:${botPort}`);
  await new Promise((resolve,reject)=>{idleSocket.once("open",resolve);idleSocket.once("error",reject);});
  await new Promise(resolve=>setTimeout(resolve,80));
  const stillReinforced=await fetch(botBase+"/health").then(r=>r.json());
  assert.equal(stillReinforced.npcPlayers,4,"an unjoined connection must not erase active NPC reinforcements");
  idleSocket.close();
  const abandonedSocket=new WebSocket(`ws://127.0.0.1:${botPort}`);
  await new Promise((resolve,reject)=>{abandonedSocket.once("open",resolve);abandonedSocket.once("error",reject);});
  const abandonedClose=await new Promise((resolve,reject)=>{
    const timer=setTimeout(()=>reject(new Error("unjoined connection was not expired")),2000);
    abandonedSocket.once("close",(code)=>{clearTimeout(timer);resolve(code);});
  });
  assert.equal(abandonedClose,1008,"connections that never join must be closed");
  const afterAbandoned=await fetch(botBase+"/health").then(r=>r.json());
  assert.equal(afterAbandoned.realPlayers,1);
  assert.equal(afterAbandoned.npcPlayers,4,"unjoined disconnects must not erase live NPC reinforcements");
  const firstBot=bots[0];
  const movingBotState=await new Promise((resolve,reject)=>{
    let latestBot=null;
    const timer=setTimeout(()=>reject(new Error("NPC movement timeout: start="+firstBot.x+", latest="+JSON.stringify(latestBot))),3500);
    const handler=raw=>{const packet=JSON.parse(raw.toString());if(packet.type==="state"){const moving=packet.players.find(p=>p.id===firstBot.id);latestBot=moving||latestBot;if(moving&&moving.x!==firstBot.x){clearTimeout(timer);blue.ws.off("message",handler);resolve(packet);}}};
    blue.ws.on("message",handler);
  });
  assert.notEqual(movingBotState.players.find(p=>p.id===firstBot.id).x,firstBot.x);
  const red=await connectAt(botPort,"occupier");
  const realPlayerState=await waitForState(blue.ws);
  assert.equal(realPlayerState.players.length,2);
  assert.ok(realPlayerState.players.every(p=>!p.isBot));
  assert.equal(realPlayerState.match.phase,"active");
  const replacedHealth=await fetch(botBase+"/health").then(r=>r.json());
  assert.equal(replacedHealth.realPlayers,2);
  assert.equal(replacedHealth.npcPlayers,0);
});
