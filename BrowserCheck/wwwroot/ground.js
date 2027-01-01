// Each column holds ordered surfaces in millimetres. Bit 15 marks the
// pathfinding obstruction above a surface, not a missing floor. The smaller
// player, falling props and students can have different clearance.
export function ground(grid, bytes) {
  const cell=grid.nodeSize
  const nx=Math.round(grid.unclampedSize.x/cell),nz=Math.round(grid.unclampedSize.y/cell)
  const x0=grid.center.x-(nx-1)*cell*.5,z0=grid.center.z-(nz-1)*cell*.5
  const levels=grid.layerCount,climb=grid.maxClimb+.04
  const view=new Uint16Array(bytes.buffer,bytes.byteOffset,bytes.byteLength/2)
  function sample(x,z,y){
    if(x<0||x>=nx||z<0||z>=nz)return
    const start=(z*nx+x)*levels
    let best=climb,height
    for(let i=start;i<start+levels;i++){
      const v=view[i]
      if(v===65535)break
      const h=((v&32767)-16384)*.001
      const diff=Math.abs(h-y)
      // At the foot of a stair both the ground and the ramp can be in
      // the same column. Keep ascending if the next ramp sample is within
      // a half-cell diagonal. Otherwise the first riser drops back to zero.
      if(diff<best||height<y-.001&&h>y&&diff<=cell*Math.SQRT1_2&&h-height<climb){
        best=diff;height=h
      }
    }
    return height
  }
  function interpolate(a,b,h){
    const i=Math.floor(a),j=Math.floor(b),u=a-i,v=b-j
    const h00=sample(i,j,h)??h,h10=sample(i+1,j,h)??h
    const h01=sample(i,j+1,h)??h,h11=sample(i+1,j+1,h)??h
    return (1-v)*((1-u)*h00+u*h10)+v*((1-u)*h01+u*h11)
  }
  function height(x,z,y){
    const a=(x-x0)/cell,b=(z-z0)/cell
    const h=sample(Math.round(a),Math.round(b),y)
    if(h!==undefined)return interpolate(a,b,h)
  }
  // Airborne objects may cross several storeys. Compare against each
  // interpolated ramp, not a rounded grid node or the top of the building.
  function surface(x,z,y,up){
    const a=(x-x0)/cell,b=(z-z0)/cell
    const i=Math.round(a),j=Math.round(b)
    if(i<0||i>=nx||j<0||j>=nz)return
    const start=(j*nx+i)*levels
    for(let k=0;k<levels;k++){
      const v=view[start+(up?k:levels-1-k)]
      if(v===65535)continue
      const h=interpolate(a,b,((v&32767)-16384)*.001)
      if(up?h>=y-.0005:h<=y+.0005)return h
    }
  }
  height.below=(x,z,y)=>surface(x,z,y,false)
  height.above=(x,z,y)=>surface(x,z,y,true)
  return height
}
