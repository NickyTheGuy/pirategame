// Convert only the project's own light GLB studies into the local PG-Test display format.
// node Tools/BakeCombatStudies.cjs <Melee1710/Models> <folder beside PirateGame.exe>
const fs = require("node:fs"), path = require("node:path");
const [src,dest] = process.argv.slice(2);
fs.mkdirSync(dest,{recursive:true});
for(const family of ["Rapier","BoardingAxe","Dagger","Sabre","BoardingPike"]){
  for(const grade of ["Issue","Purchase","Presentation"]){
    const name = family+"-"+grade;
    const b = fs.readFileSync(path.join(src,name+"-Light.glb"));
    const end = 20+b.readUInt32LE(12);
    const g = JSON.parse(b.toString("utf8",20,end));
    if(g.meshes.length!==1 || g.nodes.some(x=>x.matrix||x.rotation||x.translation||x.scale)) throw Error(name);
    function view(i){
      const v=g.bufferViews[i], start=end+8+(v.byteOffset||0);
      if(v.byteStride) throw Error("Unexpected interleaving");
      return b.subarray(start,start+v.byteLength);
    }
    const chunks=[Buffer.from("PGM1")];
    function word(i){const v=Buffer.alloc(4);v.writeUInt32LE(i);chunks.push(v)}
    function scalar(x){const v=Buffer.alloc(4);v.writeFloatLE(x);chunks.push(v)}
    function block(i,type){
      const a=g.accessors[i];
      if(a.byteOffset || a.componentType!==type) throw Error("Unexpected component");
      chunks.push(view(a.bufferView));
    }
    const parts=g.meshes[0].primitives;
    word(parts.length);
    for(const p of parts){
      const m=g.materials[p.material].pbrMetallicRoughness, a=p.attributes;
      const map=m.baseColorTexture ? view(g.images[g.textures[m.baseColorTexture.index].source].bufferView) : Buffer.alloc(0);
      word(map.length);chunks.push(map);
      for(const x of m.baseColorFactor || [1,1,1,1]) scalar(x);
      scalar(m.metallicFactor??1);scalar(m.roughnessFactor??1);
      word(g.accessors[a.POSITION].count);
      block(a.POSITION,5126);block(a.NORMAL,5126);
      block(a.TEXCOORD_0,5126);
      word(g.accessors[p.indices].count);
      block(p.indices,5123);
    }
    fs.writeFileSync(path.join(dest,name+".pgm"),Buffer.concat(chunks));
  }
}
