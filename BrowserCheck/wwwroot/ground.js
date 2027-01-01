// Use nearest-height samples rather than the topmost surface, so the same
// horizontal coordinates work on the ground, balconies, stairs and rooftop.
export function ground(grid, bytes) {
  const cell = grid.nodeSize
  const nx=Math.round(grid.unclampedSize.x/cell),nz=Math.round(grid.unclampedSize.y/cell)
  const x0=grid.center.x-(nx-1)*cell*.5,z0=grid.center.z-(nz-1)*cell*.5
  const levels=grid.layerCount
  const view=new Uint16Array(bytes.buffer,bytes.byteOffset,bytes.byteLength/2)
  function sample(x,z,y){
    if(x<0||x>=nx||z<0||z>=nz)return
    const start=(z*nx+x)*levels
    let best=grid.maxClimb+.04, height
    for(let i=start;i<start+levels;i++){
      const v=view[i]
      if(v===65535)break
      const h=((v&32767)-16384)*.001
      const diff=Math.abs(h-y)
      if(diff<best){best=diff;height=h}
    }
    return height
  }
  return (x,z,y)=>{
    const a=(x-x0)/cell,b=(z-z0)/cell
    const height=sample(Math.round(a),Math.round(b),y)
    if(height===undefined)return
    const i=Math.floor(a),j=Math.floor(b),u=a-i,v=b-j
    const h00=sample(i,j,height)??height,h10=sample(i+1,j,height)??height
    const h01=sample(i,j+1,height)??height,h11=sample(i+1,j+1,height)??height
    return (1-v)*((1-u)*h00+u*h10)+v*((1-u)*h01+u*h11)
  }
}
