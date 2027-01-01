// Graphic marks are upright in screen space. Silhouettes and large cutouts
// keep the symbols legible when a phone draws the map only 120 CSS pixels wide.
const ink='#181a29',ivory='#fff9f1',blue='#a5ecff',gold='#ffdb83',mint='#a5f3bd',rose='#ff98bb'
const symbols={
  // Each mark occupies a 16 by 16 grid. The last path is a dark detail.
  'Storage Room':[ivory,'M2 2H14V14H2Z','M2 6H14M6 9H10'],
  'Tea House':[mint,'M1 5H12V6H15V11H11L9 14H4L1 11ZM4 1H6V3H4ZM8 1H10V3H8Z','M12 8H13V9H12'],
  'Greenhouse':[mint,'M1 7L8 1L15 7V15H1Z','M3 7H13M6 7V14M10 7V14'],
  'Shed':[ivory,'M1 7L8 1L15 7V15H10V9H6V15H1Z','M7 6H9'],
  'Interview Room':[blue,'M5 4A3 3 0 0 1 11 4V8A3 3 0 0 1 5 8ZM1 7H3Q4 12 8 12Q12 12 13 7H15Q15 13 9 14V16H7V14Q1 13 1 7Z'],
  'Freezer Room':[blue,'M7 1H9V6L14 3L15 5L10 8L15 11L14 13L9 10V15H7V10L2 13L1 11L6 8L1 5L2 3L7 6Z'],
  'Pool Pump Room':[blue,'M8 1Q15 8 14 11C12 17 4 17 2 11Q1 8 8 1Z','M5 10Q5 12 8 12'],
  'Gym Backstage':[mint,'M1 2H15V15H11L13 11L8 5L3 11L5 15H1Z'],
  'Gym Walkway':[mint,'M1 3H15V13H1Z','M4 8H12M9 5L12 8L9 11'],
  'Infirmary':[ivory,'M6 1H10V6H15V10H10V15H6V10H1V6H6Z'],
  'Faculty Room':[ivory,'M1 5H15V14H1ZM5 5V2H11V5Z','M1 8H15M8 8V10'],
  'Guidance Counselor':[ivory,'M1 2H15V12H8L4 15V12H1Z','M4 5.5H12M4 8.5H9'],
  'Calligraphy Room':[blue,'M2 14L4 6L11 1L15 5L10 12Z','M2 14L7 9M10 3L13 6'],
  'Student Council Room':[blue,'M1 4L5 7L8 2L11 7L15 4L13 14H3Z','M3 11H13'],
  'Library':[blue,'M1 3Q4 2 8 4Q12 2 15 3V13Q12 12 8 14Q4 12 1 13Z','M8 4V13'],
  'Announcement Room':[blue,'M1 5H6L14 1V13L6 10H5L7 15H4L2 10H1Z','M6 5V10'],
  'Computer Room':[blue,'M1 2H15V12H10V14H12V15H4V14H6V12H1Z','M4 9H12'],
  'Audio/Visual Room':[blue,'M1 3H15V13H1Z','M6 5L11 8L6 11Z'],
  'Home Ec':[blue,'M6 1H10L11 5L14 7V15H2V7L5 5Z','M6 3H10M5 10H11'],
  'Sewing Room':[blue,'M3 1H13V4H12V12H13V15H3V12H4V4H3Z','M4 4H12M4 8L12 6M4 12L12 10'],
  'Meeting Room':[blue,'M1 2H12V10H7L4 13V10H1ZM12 5H15V13H13V15L9 13H7V10H12Z'],
  'Science Lab':[blue,'M10 1L15 6L7 14Q2 17 1 11L10 2Z','M7 6L11 10M6 9L7 10'],
  'Workshop':[blue,'M1 6L6 1L13 2L15 5L11 9L9 7L4 15L1 12L7 6L5 4Z'],
  'Art Room':[blue,'M1 15L2 10L11 1L15 5L6 14Z','M3 10L6 13M9 3L13 7'],
  'Biology Lab':[blue,'M2 10Q1 3 15 1Q15 15 6 14L2 15Z','M3 13L11 6M7 10V6'],
  'Foreign Studies Room':[blue,'M8 1A7 7 0 1 1 7.99 1Z','M1 8H15M8 1Q2 8 8 15Q14 8 8 1'],
  "Headmaster's Office":[ivory,'M4 1H12L10 5L12 12L8 15L4 12L6 5Z','M6 5H10'],
  "Info-chan's Room":[rose,'M6 1H10V4H6ZM4 6H10V12H12V15H4V12H6V9H4Z'],
  'Sociology Classroom':[blue,'M1 14V11Q5 6 9 11V14ZM3 5A2.5 2.5 0 1 1 8 5A2.5 2.5 0 1 1 3 5ZM10 4A2 2 0 1 1 14 4A2 2 0 1 1 10 4ZM10 9Q15 7 15 13H11Z'],
  'Girls’ restroom':[ivory,'M6 3A2 2 0 1 1 10 3A2 2 0 1 1 6 3ZM6 6H10L14 12H10V15H6V12H2Z'],
  'Boys’ restroom':[ivory,'M6 3A2 2 0 1 1 10 3A2 2 0 1 1 6 3ZM3 6H13V10H11V15H5V10H3Z','M8 12V15'],
  'Showers':[ivory,'M1 9L7 3L13 9ZM6 5V2H15V4H8ZM2 11H4V14H2ZM6 11H8V15H6ZM10 11H12V14H10Z'],
  'Shoe locker':[ivory,'M3 1H13V15H3Z','M6 4H10M6 7H10M10 10V11'],
  'School gate':[ivory,'M1 3H4V15H1ZM12 3H15V15H12ZM4 5H12V8H4ZM7 8H9V14H7Z'],
  'Fountain':[blue,'M1 8H15Q14 12 9 12V14H12V15H4V14H7V12Q2 12 1 8ZM7 7V2H9V7ZM2 5L4 3L6 6L5 7ZM10 6L12 3L14 5L11 7Z'],

  'Sports Club':[gold,'M1 2H7V5H9V2H15V5Q15 9 11 9L9 11V13H12V15H4V13H7V11L5 9Q1 9 1 5Z','M5 3V7M11 3V7'],
  'Drink machine':[blue,'M4 1H12V4L13 6V13Q13 15 11 15H5Q3 15 3 13V6L4 4Z','M5 4H11M4 9Q8 6 12 9M4 12Q8 9 12 12'],
  'Snack machine':[gold,'M2 1H14L13 5V11L14 15H2L3 11V5Z','M4 4H12M4 12H12M6.5 8Q8 5 10 8Q8 11 6.5 8Z'],
  'Cooking Club':[gold,'M4 14V10Q-2 8 2 4L5 4Q8 -2 11 4Q17 3 15 9L12 10V14Z','M4 11H12'],
  'Drama Club':[gold,'M1 2Q8 5 15 2L14 9Q8 20 2 9Z','M4 6L6 7M10 7L12 6M6 10Q8 12 10 10'],
  'Occult Club':[gold,'M10 1A7 7 0 1 0 15 10A6 6 0 0 1 10 1ZM12 2L13 4L15 5L13 6L12 8L11 6L9 5L11 4Z'],
  'Art Club':[gold,'M10 15C-2 17 -2 1 8 1C14 1 18 9 12 9C7 9 14 14 10 15Z','M4 8V8.2M7 5V5.2M11 5V5.2'],
  'Light Music Club':[gold,'M5 4L15 1V11C15 15 9 15 9 12Q9 10 13 10V5L7 7V13C7 17 1 17 1 14Q1 11 5 11Z'],
  'Martial Arts Club':[gold,'M5 1L8 5L11 1L16 5L13 8L12 7V15H4V7L3 8L0 5Z','M11 2L6 10M4 10H12M7 10L9 13'],
  'Photography Club':[gold,'M1 4H5L6 2H10L11 4H15V14H1Z','M5 9A3 3 0 1 0 11 9A3 3 0 1 0 5 9Z'],
  'Science Club':[gold,'M5 1H11V3H10V7L15 14Q15 15 13 15H3Q1 15 1 14L6 7V3H5Z','M5 10H11'],
  'Gaming Club':[gold,'M1 11L2 6Q2 2 6 4H10Q14 2 14 6L15 11Q15 16 10 11H6Q1 16 1 11Z','M3 7.5H7M5 5.5V9.5M10 8L12 7'],
  'Newspaper Club':[gold,'M1 2H13V5H15V14H1Z','M4 5H10M4 8H6M4 11H6M9 8H10V11H9ZM13 5V12'],
  'Gardening Club':[gold,'M7 15V9Q1 9 1 3Q7 3 8 7Q9 1 15 1Q15 9 9 9V15Z'],

  'Matchmaking Area':[rose,'M8 15L2 9C-3 2 5 -1 8 5C11 -1 19 2 14 9Z'],
  'Outdoor Cafeteria':[ivory,'M1 1H3V5H4V1H6V5H7V1H9V7L6 9V15H4V9L1 7ZM12 2L15 1V15H12V10H11Z'],
  'Hedge Maze':[mint,'M1 1H15V15H1Z','M1 5H7V11H5V9M11 1V7H15M11 11V15'],
  'Zen Garden':[mint,'M1 2Q8 4 15 2V5H12V7H14V9H12V15H10V9H6V15H4V9H2V7H4V5H1ZM6 5H10V7H6Z'],
  'Swimming Pool':[blue,'M1 7Q4 10 8 7Q12 10 15 7V10Q12 13 8 10Q4 13 1 10ZM1 12Q4 15 8 12Q12 15 15 12V14Q12 17 8 14Q4 17 1 14ZM3 7V1H6V3H5V7ZM9 7V1H12V3H11V7ZM5 4H9V6H5Z'],
  'Gymnasium':[mint,'M8 1A7 7 0 1 1 7.99 1Z','M2 5L14 11M11 2L5 14M2 10Q8 8 6 2M14 6Q8 8 10 14'],
  'Running Track':[mint,'M2 1H15V10H4V15H2Z','M5 4H6V5H5ZM8 7H9V8H8ZM11 4H12V5H11Z'],
  'Legendary Cherry Tree':[rose,'M7 15V11C0 13 -1 5 4 5C3 0 12 -1 12 5C17 5 16 13 9 11V15Z','M8 11V8L11 6M8 9L5 7'],
  'Incinerator':[ivory,'M7 1Q12 3 11 8L14 6C18 19 -2 18 3 6L5 8Q8 5 7 1Z','M7 14L8 11L9 14'],
}

function symbol(name){
  if(/^Classroom \d-\d$/.test(name))return 'Classroom'
  if(name.endsWith("Girls' Bathroom"))return 'Girls’ restroom'
  if(name.endsWith("Boys' Bathroom"))return 'Boys’ restroom'
  if(name.endsWith('Shower Building'))return 'Showers'
  if(name.endsWith('Zen Garden'))return 'Zen Garden'
  if(Object.hasOwn(symbols,name))return name
}

// These points have no full-map label. Use the active machine transforms
// and the team's meeting spot in the gym, before their track and pool laps.
export function campusLandmarks({data,locations,school},classic){
  const objects=data?.SchoolScene??{}
  const places=[]
  const manager=Object.values(objects).find(o=>o.type==='StudentManagerScript')?.fields
  const clubs=objects[(classic?manager?.EightiesClubs:manager?.Clubs)?.m_PathID]?.fields.List
  for(const student of (classic?school.classic:school.modern)??[]){
    if(Number(student.Club)!==9)continue
    const patrol=school.points[clubs?.[student.ID]?.m_PathID]?.[4]
    const start=school.points[patrol?.[0]]
    if(!start)continue
    const [x,y,z]=start
    places.push({x,y,z,name:'Sports Club',kind:'Sports Club'})
    break
  }
  // Machines standing side by side share a symbol. Keep snacks separate.
  for(const [id,location] of Object.entries(locations?.SchoolScene??{})){
    if(location.type!=='VendingMachineScript'||!location.active)continue
    const [x,y,z,yaw]=location.at
    const snack=objects[id]?.fields.SnackMachine
    const kind=snack?'Snack machine':'Drink machine'
    const row=places.find(p=>p.kind===kind&&Math.abs(p.y-y)<1&&Math.hypot(p.x-x,p.z-z)<4.5)
    if(row){
      row.count++
      row.x+=(x-row.x)/row.count
      row.z+=(z-row.z)/row.count
    }else{
      const name=snack?kind:y>2?'Drink machines':(x<0?'West drink machine':'East drink machines')
      places.push({x,y,z,yaw,kind,name,count:1,grounds:y<2})
    }
  }
  return places
}

// Visible from the pool deck and the raised path to the tree. Each of
// these landmarks still gets just one directory entry, under Grounds.
export function levelPlaces(levels,n){
  if(n!==1&&n!==2)return levels[n]
  const extra=levels[0].filter(p=>p.kind==='Legendary Cherry Tree'||p.kind==='Running Track'||
    p.kind==='Swimming Pool'||n===1&&p.kind==='Gymnasium')
  return levels[n].concat(extra)
}

// Reuse the same room labels and parent transform as the full map. Reading
// them here does not instantiate its UI, advance the clock or pause play.
export function campusPlaces(view,{classic,areas,gate,locker,doors,landmarks=[]}={}){
  const places=[]
  const rooms=view.nodes.filter(n=>n.tag==='Rooms')
  const panel=rooms.find(n=>n.name==='TopDownPanel')
  for(const node of rooms){
    if(!panel||node.parent!==panel.t||!node.active)continue
    const label=node.widgets.find(w=>w.kind==='UILabel'&&w.enabled)
    if(!label)continue
    const era=classic?view.changes.indexOf(label.id):-1
    const rename=['Newspaper Club','Sociology Classroom'][era]
    const name=rename??label.text.replace(/\s+/g,' ').trim()
    const kind=symbol(name)
    if(!kind)continue
    const [x,y,z]=node.p.map((v,i)=>panel.p[i]+v*panel.s[i])
    places.push({x,y,z,name,kind})
  }
  // The map labels omit utility rooms. Use their actual door positions.
  // Long gym spaces have entrances at both ends of the same room.
  const gym=new Map()
  for(const {name,at:[x,y,z]} of doors??[]){
    if(['Gym Storage Room','Gym Backstage','Gym Walkway'].includes(name)){
      const other=gym.get(name)
      if(other){
        other.x=(other.x+x)/2
        other.z=(other.z+z)/2
      }else{
        const place={x,y,z,name,kind:name==='Gym Storage Room'?'Storage Room':name}
        gym.set(name,place)
        places.push(place)
      }
    }else if(name==='Interview Room'||name==='Freezer Room'){
      // Each of these doors splits a 3F room into two. The map label sits
      // on the divider. Place the symbols inside the two halves instead.
      const outer=name==='Interview Room'?'Announcement Room':'Biology Lab'
      const room=places.find(p=>p.name===outer&&Math.hypot(p.x-x,p.y-y,p.z-z)<4)
      if(room){
        const side=Math.sign(x)
        places.push({x:x+2*side,y,z:room.z-3,name,kind:name})
        room.x-=side
        room.z+=2.5
      }else places.push({x,y,z,name,kind:name})
    }else if(['Storage Room','Tea House','Greenhouse','Shed','Pool Pump Room'].includes(name)){
      const label=name==='Storage Room'?(x<0?'West':'East')+' Storage Room':name
      places.push({x,y,z,name:label,kind:name})
    }
  }
  if(gate)places.push({x:gate.x,z:gate.z,y:gate.y,name:'School gate',kind:'School gate'})
  if(locker)places.push({x:locker[0],y:locker[1],z:locker[2],name:'Shoe locker',kind:'Shoe locker'})
  for(const side of ['East','West']){
    const a=areas?.[side+'Fountain']
    if(a)places.push({x:(a[0]+a[3])/2,y:a[1],z:(a[2]+a[5])/2,name:side+' fountain',kind:'Fountain'})
  }
  return places.concat(landmarks)
}

const paths=new Map()
function outline(d){
  if(!paths.has(d))paths.set(d,new Path2D(d))
  return paths.get(d)
}

export function drawPlace(ctx,place,x,y,scale){
  ctx.save()
  ctx.translate(x,y)
  ctx.scale(scale,scale)
  if(place.kind==='Classroom'){
    ctx.fillStyle=ink
    ctx.beginPath()
    ctx.roundRect(-12,-7.5,24,15,3)
    ctx.fill()
    ctx.font='800 11px system-ui, sans-serif'
    ctx.textAlign='center'
    ctx.textBaseline='middle'
    ctx.fillStyle=blue
    ctx.fillText(place.name.slice(-3),0,0,21)
  }else{
    const [color,d,detail]=symbols[place.kind]
    ctx.translate(-8,-8)
    const path=outline(d)
    ctx.strokeStyle=ink
    ctx.lineWidth=3.4
    ctx.stroke(path)
    ctx.fillStyle=color
    ctx.fill(path,'evenodd')
    if(detail){
      ctx.lineWidth=1.8
      ctx.stroke(outline(detail))
    }
  }
  ctx.restore()
}
