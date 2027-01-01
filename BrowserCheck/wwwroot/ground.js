// Each column holds ordered surfaces in millimetres. Bit 15 marks the
// pathfinding obstruction above a surface, not a missing floor. The smaller
// player, falling props and students can have different clearance.
export function ground(grid, bytes) {
  const cell=grid.nodeSize
  const nx=Math.round(grid.unclampedSize.x/cell),nz=Math.round(grid.unclampedSize.y/cell)
  const x0=grid.center.x-(nx-1)*cell*.5,z0=grid.center.z-(nz-1)*cell*.5
  const levels=grid.layerCount,climb=grid.maxClimb+.04
  // maxClimb links graph nodes. It can be larger than a walkable slope,
  // especially at the exposed side of a stair with flat ground below.
  const slope=Math.tan((grid.maxSlope??45)*Math.PI/180)
  const rise=Math.min(climb,cell*slope+.002)
  const diagonal=Math.min(climb,cell*slope*Math.SQRT2+.002)
  const view=new Uint16Array(bytes.buffer,bytes.byteOffset,bytes.byteLength/2)
  function sample(x,z,y,limit=rise){
    if(x<0||x>=nx||z<0||z>=nz)return
    const start=(z*nx+x)*levels
    let best=limit,height
    for(let i=start;i<start+levels;i++){
      const v=view[i]
      if(v===65535)break
      const h=((v&32767)-16384)*.001
      const diff=Math.abs(h-y)
      // At the foot of a stair both the ground and the ramp can be in
      // the same column. Keep ascending if the next ramp sample is within
      // a half-cell diagonal. Otherwise the first riser drops back to zero.
      if(diff<best||height<y-.001&&h>y&&diff<=Math.min(limit,cell*Math.SQRT1_2)&&h-height<climb){
        best=diff;height=h
      }
    }
    return height
  }
  function interpolate(a,b,h){
    const i=Math.round(a),j=Math.round(b),u=Math.abs(a-i),v=Math.abs(b-j)
    const x=i+(a<i?-1:1),z=j+(b<j?-1:1)
    const hx=sample(x,j,h),hz=sample(i,z,h),corner=sample(x,z,h,diagonal)
    // A diagonal may be higher than either neighbour on a continuous
    // ramp. It must connect via at least one of them, not across a void.
    const linked=corner!==undefined&&(
      hx!==undefined&&Math.abs(hx-corner)<=rise||hz!==undefined&&Math.abs(hz-corner)<=rise)
    return (1-v)*((1-u)*h+u*(hx??h))+v*((1-u)*(hz??h)+u*(linked?corner:h))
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
