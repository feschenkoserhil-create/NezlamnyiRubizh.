import {Texture, StandardMaterial, Color3} from "@babylonjs/core";

const MAPS = {
  terrain: {
    diffuse: "/assets/textures/rocky_terrain_02_diff_4k.jpg",
    normal: "/assets/textures/rocky_terrain_02_nor_gl_4k.jpg",
  },
  road: {
    diffuse: "/assets/textures/gravel_floor_02_diff_4k.jpg",
    normal: "/assets/textures/gravel_floor_02_nor_gl_4k.jpg",
  },
};

function makeTiledMaterial(scene, name, maps, repeatU, repeatV, tint) {
  const material = new StandardMaterial(name, scene);
  const diffuse = new Texture(maps.diffuse, scene, false, false, Texture.TRILINEAR_SAMPLINGMODE);
  diffuse.uScale = repeatU;
  diffuse.vScale = repeatV;
  diffuse.anisotropicFilteringLevel = 8;
  material.diffuseTexture = diffuse;
  material.diffuseColor = Color3.FromHexString(tint);
  const normal = new Texture(maps.normal, scene, false, false, Texture.TRILINEAR_SAMPLINGMODE);
  normal.uScale = repeatU;
  normal.vScale = repeatV;
  normal.anisotropicFilteringLevel = 8;
  material.bumpTexture = normal;
  material.specularColor = new Color3(0.035, 0.035, 0.035);
  material.specularPower = 48;
  material.usePhysicalLightFalloff = true;
  return material;
}

export function applyTerrainMaterials(scene, terrain, roads) {
  const terrainMaterial = makeTiledMaterial(scene, "pbr_ukrainian_terrain", MAPS.terrain, 36, 36, "#a3a18b");
  terrain.material = terrainMaterial;
  scene.metadata ??= {};
  scene.metadata.sourceTerrainMaterial = terrainMaterial;
  const roadMaterial = makeTiledMaterial(scene, "pbr_gravel_roads", MAPS.road, 2, 90, "#a09a8b");
  for (const road of roads) road.material = roadMaterial;
  return {terrainMaterial, roadMaterial};
}
