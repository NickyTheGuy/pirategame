// Run with Node and pass the directory containing the two project fleet folders.
const fs=require('fs'), path=require('path')
const out=path.join(__dirname,'../Assets/Shipwright/Resources/Warships')
const plans=[]
for(const [letter,dir,first] of [['B','BritishFleet47',4],['S','ArmadaFleet',1]]){
 for(let t=first;t<=9;t++){
  const h=JSON.parse(fs.readFileSync(path.join(process.argv[2],dir,'T'+t+'.json')))
  const active=h.active||h.levels.map((_,i)=>i)
  const y=h.z[1]
  const point=p=>({x:p.x,y:p.z-y,z:p.y})
  const roles=['Captain','Shipwright','Gunner','Rifleman']
  const posts=h.posts.map(p=>({at:point(p),deck:p.deck,role:roles.indexOf(p.job)})).sort((a,b)=>a.role-b.role)
  const guns=h.guns.map(g=>({at:point(g),side:g.side,scale:g.scale||1,bow:g.heading==='forward',
    hand:posts.map((p,i)=>({i,d:p.role===2&&p.deck===g.deck?Math.abs(p.at.z-g.y):1e6})).sort((a,b)=>a.d-b.d)[0].i}))
  if(posts.some(p=>p.role<0)||guns.some(g=>posts[g.hand].role!==2))throw Error('invalid watch')
  plans.push({key:letter+t,code:t+(letter==='S'?10:0),title:h.ship,gate:h.gate,length:h.L,beam:h.B,
    water:h.WL-y,posts,guns,decks:active.map(d=>({id:d,y:h.z[d]-y,start:h.ranges[d][0],end:h.ranges[d][1],
      width:h.outline[d].map(pair=>pair[1]),first:h.outline[d][0][0],step:h.outline[d][1][0]-h.outline[d][0][0],
      boxes:h.obstacles[d].filter(b=>['gun','mast','wheel','capstan'].includes(b[4])).map(b=>({x:b[0],z:b[1],w:b[2],l:b[3]}))})),
    stairs:h.flights.map(([hi,lo,x,start,end])=>({x,start,end,top:h.z[hi]-y,bottom:h.z[lo]-y}))})
 }
}
fs.writeFileSync(path.join(out,'Plans.json'),JSON.stringify({plans},(_,v)=>typeof v==='number'?Math.round(v*10000)/10000:v,1)+'\n')
