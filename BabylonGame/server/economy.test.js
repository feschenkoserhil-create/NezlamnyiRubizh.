import test from "node:test";
import assert from "node:assert/strict";
import {completeSectorCapture,SECTOR_CAPTURE_REWARD,consumeSupply} from "./economy.js";

test("sector capture rewards only living joined real squad members in range",()=>{
  const sector={id:"A",name:"Гуляйполе",x:820,z:600,owner:null,capturingFaction:"zsu",progress:100};
  const nearby={id:"near",joined:true,alive:true,isBot:false,faction:"zsu",x:810,z:600,credits:500};
  const far={id:"far",joined:true,alive:true,isBot:false,faction:"zsu",x:900,z:600,credits:500};
  const enemy={id:"enemy",joined:true,alive:true,isBot:false,faction:"occupier",x:820,z:600,credits:500};
  const dead={id:"dead",joined:true,alive:false,isBot:false,faction:"zsu",x:820,z:600,credits:500};
  const bot={id:"bot",joined:true,alive:true,isBot:true,faction:"zsu",x:820,z:600,credits:500};
  const notJoined={id:"pending",joined:false,alive:true,isBot:false,faction:"zsu",x:820,z:600,credits:500};
  const rewarded=completeSectorCapture(sector,"zsu",[nearby,far,enemy,dead,bot,notJoined]);
  assert.equal(SECTOR_CAPTURE_REWARD,100);
  assert.deepEqual(rewarded.map(p=>p.id),["near"]);
  assert.equal(nearby.credits,600);
  assert.equal(far.credits,500);
  assert.equal(enemy.credits,500);
  assert.equal(dead.credits,500);
  assert.equal(bot.credits,500);
  assert.equal(notJoined.credits,500);
  assert.equal(sector.owner,"zsu");
  assert.equal(sector.capturingFaction,null);
  assert.equal(sector.progress,0);
});

test("retaking a sector rewards the new side once and never rewards the existing owner",()=>{
  const sector={id:"B",name:"Запоріжжя",x:540,z:260,owner:"zsu",capturingFaction:"occupier",progress:100};
  const player={joined:true,alive:true,isBot:false,faction:"occupier",x:540,z:260,credits:999950};
  assert.deepEqual(completeSectorCapture(sector,"occupier",[player]),[player]);
  assert.equal(player.credits,999999,"credit balance must be capped");
  assert.deepEqual(completeSectorCapture(sector,"occupier",[player]),[]);
  assert.equal(player.credits,999999);
});

test("purchased supplies are consumed and grant bounded timed effects",()=>{
  const player={joined:true,alive:true,cigarettes:1,energyDrinks:1,aimFocusUntil:0,energyBoostUntil:0};
  const first=consumeSupply(player,"energyDrink",1000);
  assert.deepEqual(first,{ok:true,buff:"energyBoostUntil",expiresAt:31000,label:"Енергетичний ривок"});
  assert.equal(player.energyDrinks,0);
  const second=consumeSupply(player,"cigarettes",2000);
  assert.deepEqual(second,{ok:true,buff:"aimFocusUntil",expiresAt:22000,label:"Фокус"});
  assert.equal(player.cigarettes,0);
  assert.equal(consumeSupply(player,"energyDrink",3000).ok,false,"cannot use an item without stock");
  assert.equal(consumeSupply({...player,alive:false,cigarettes:1},"cigarettes",4000).ok,false,"dead players cannot consume items");
});

test("reusing an item extends the existing effect without duplicating inventory",()=>{
  const player={joined:true,alive:true,cigarettes:2,energyDrinks:0,aimFocusUntil:15000};
  const result=consumeSupply(player,"cigarettes",10000);
  assert.equal(result.expiresAt,35000);
  assert.equal(player.cigarettes,1);
});
