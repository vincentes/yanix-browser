const doorNames={
  'Computer Room':'Computer Lab','Audio/Visual Room':'Audiovisual Room',
  'Home Ec':'Home Ec Room','Gaming Club':'Sociology Classroom',
  "Info-chan's Room":'Newspaper Club','Incinerator':'Incinerator Area'
}

// Room labels are above desks, walls or water. The walkable destination
// is on the corridor side of a door or at the edge of an outdoor feature.
export function approach(place,y,doors,from){
  const {name,kind,x,z}=place
  if(kind==='Guidance Counselor')return {x:x+5,y,z:z-4}
  if(kind==='Storage Room')return {x:x-Math.sign(x)*1.5,y,z}
  if(kind==='Girls’ restroom'||kind==='Boys’ restroom')return {x:x-Math.sign(x)*4,y,z:z-1.75}
  if(kind==='Swimming Pool')return {x:x+14.75,y:4,z:z-5}
  if(kind==='Legendary Cherry Tree')return {x,y:6.5,z:z-4}
  if(kind==='Fountain')return {x,y,z:z-2.5}
  if(kind==='Drink machine'||kind==='Snack machine')return {x:x+Math.sin(place.yaw),y,z:z+Math.cos(place.yaw)}
  const label=doorNames[kind]??(kind==='Classroom'?name.replace('Classroom','Class'):name)
  let near,dist=Infinity
  for(const door of doors??[]){
    if(door.name!==label)continue
    const [u,v,w,yaw]=door.at
    if(Math.abs(v-y)>1.5)continue
    const d=(u-from.x)**2+(w-from.z)**2
    if(d<dist){
      near={x:u+1.25*Math.sin(yaw),y,z:w+1.25*Math.cos(yaw)}
      dist=d
    }
  }
  return near??{x,y,z}
}

function distance2(a,b){
  return (a.x-b.x)**2+(a.y-b.y)**2+(a.z-b.z)**2
}

// Find the current leg in three dimensions. A path may double back on a
// different floor. Walking back to a previous junction must work as well.
function nearestLeg(route,pos){
  const {start,points}=route
  let a=start,best=Infinity
  for(let i=0;i<points.length;i++){
    const b=points[i]
    const x=b.x-a.x,y=b.y-a.y,z=b.z-a.z
    const u=pos.x-a.x,v=pos.y-a.y,w=pos.z-a.z
    const t=Math.max(0,Math.min(1,(x*u+y*v+z*w)/(x*x+y*y+z*z||1)))
    const d=(u-x*t)**2+(v-y*t)**2+(w-z*t)**2
    if(d<=best){
      best=d
      route.i=i
    }
    a=b
  }
  return best
}

// Read-only route for a pinned room. It never sends movement, opens a
// door, overwrites the player's trail or changes a save file.
export function schoolWaypoint(findPath,doors,floorHeight){
  let place,route
  function select(next){
    place=next
    route=null
  }
  function update(time,pos){
    if(!place)return
    if(!route||nearestLeg(route,pos)>2.5**2&&time>=route.retry&&distance2(pos,route.start)>1){
      const end=approach(place,floorHeight(place),doors,pos)
      const raw=findPath(pos,end)
      const points=raw.map(([x,y,z])=>({x,y,z}))
      route={place,points,i:0,start:{x:pos.x,y:pos.y,z:pos.z},end:points.at(-1)??end,retry:time+1400}
    }
    if(distance2(route.end,pos)<1.35**2){
      select(null)
      return
    }
    return route
  }
  return {select,update,get place(){return place}}
}
