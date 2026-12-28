export const SECTOR_CAPTURE_REWARD=100;

export function completeSectorCapture(sector,faction,players){
  if(!sector||!(faction==="zsu"||faction==="occupier"))throw new TypeError("Invalid sector capture");
  const previousOwner=sector.owner;
  sector.owner=faction;
  sector.capturingFaction=null;
  sector.progress=0;
  if(previousOwner===faction)return [];
  const rewarded=[];
  for(const player of players){
    if(!player?.joined||!player.alive||player.isBot===true||player.faction!==faction)continue;
    if(!Number.isFinite(player.x)||!Number.isFinite(player.z))continue;
    if(Math.hypot(player.x-sector.x,player.z-sector.z)>48)continue;
    player.credits=Math.min(999999,Math.max(0,Number(player.credits)||0)+SECTOR_CAPTURE_REWARD);
    rewarded.push(player);
  }
  return rewarded;
}
