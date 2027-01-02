import {mkdirSync, writeFileSync, readFileSync, cpSync} from 'node:fs'
import {join} from 'node:path'
import {fileURLToPath} from 'node:url'
import {pages,images} from './pages.mjs'
import {es,pt} from './translations.mjs'

const here=fileURLToPath(new URL('.',import.meta.url))
const origin='https://yanix.app'
const trailer='https://www.youtube.com/watch?v=16M6gnOcmZw'
const watchLabel={en:'Watch on YouTube',es:'Ver en YouTube','pt-BR':'Assistir no YouTube'}
const title='Yandere Simulator Online — Play in Your Browser | Yanix'
const description='Play Yandere Simulator in your browser on a computer or phone. Choose 2026 or 1980s Mode, with touch controls and local saves. No installer or account required.'
const game={ '@type':['VideoGame','WebApplication'],'@id':origin+'/#game',name:'Yanix',alternateName:'Yandere Simulator Online',
  url:origin+'/',description,image:origin+'/guide/school.jpg',inLanguage:'en',applicationCategory:'GameApplication',
  browserRequirements:'WebGL 2, WebAssembly, JavaScript and DecompressionStream',operatingSystem:'Any OS with a compatible browser',
  gamePlatform:'Web browser',playMode:'https://schema.org/SinglePlayer',sameAs:'https://github.com/vincentes/yanix-browser'}
const locales={
  en:{pages,prefix:'',play:'Play now',guide:'Player guide',language:'Language',note:'Independent fan project. Yandere Simulator is by YandereDev.'},
  es:{pages:es,prefix:'/es',play:'Jugar',guide:'Guía del juego',language:'Idioma',note:'Proyecto de fans. Yandere Simulator es obra de YandereDev.'},
  'pt-BR':{pages:pt,prefix:'/pt-br',play:'Jogar',guide:'Guia do jogo',language:'Idioma',note:'Projeto de fãs. Yandere Simulator foi criado por YandereDev.'},
}
const pathFor=(lang,key)=>locales[lang].prefix+'/'+key
const esc=s=>s.replaceAll('&','&amp;').replaceAll('"','&quot;').replaceAll('<','&lt;')
const langs=key=>Object.keys(locales).filter(l=>locales[l].pages[key])
function metadata(lang,key,path,name,desc,image){
  const url=origin+path
  const page={'@type':'WebPage','@id':url+'#page',url,name,description:desc,inLanguage:lang,about:{'@id':game['@id']}}
  if(key==='about')page.video={'@type':'VideoObject',name:'Yandere Simulator in your browser',description:locales[lang].pages[key].caption,
    thumbnailUrl:origin+'/guide/school.jpg',contentUrl:origin+'/guide/launch.mp4',sameAs:trailer,
    duration:'PT1M',uploadDate:'2027-01-02T00:55:00-03:00',inLanguage:'en'}
  const variants=langs(key)
  return `<title>${esc(name)}</title>
<meta name="description" content="${esc(desc)}">
<link rel="canonical" href="${url}">
${variants.length>1?[...variants,'x-default'].map(l=>`<link rel="alternate" hreflang="${l}" href="${origin+pathFor(l==='x-default'?'en':l,key)}">`).join('\n'):''}
<meta property="og:type" content="website">
<meta property="og:site_name" content="Yanix">
<meta property="og:url" content="${url}">
<meta property="og:title" content="${esc(name)}">
<meta property="og:description" content="${esc(desc)}">
<meta property="og:image" content="${origin}/guide/${image}.jpg">
<meta property="og:image:alt" content="${esc(locales[lang].pages[key]?.alt||images[image])}">
<meta name="twitter:card" content="summary_large_image">
<meta name="twitter:title" content="${esc(name)}">
<meta name="twitter:description" content="${esc(desc)}">
<meta name="twitter:image" content="${origin}/guide/${image}.jpg">
<script type="application/ld+json">${JSON.stringify({'@context':'https://schema.org','@graph':[game,page]}).replaceAll('<','\\u003c')}</script>`
}

const actions=[
  ['Move','W A S D','Drag the left stick'],['Look around','Mouse','Swipe on the scene'],
  ['Run','Hold Shift','Tap the runner'],['Crouch or crawl','Tap or hold C','Tap or hold the crouching figure'],
  ['Interact','E','Tap the action button'],['Back','Q','Tap Back'],
  ['Open the phone','Enter','Tap the phone or notepad'],['Open the map','Space','Tap the map'],
  ['Change floors','F / R','Tap the floor arrows'],['Walk to class','G','Backpack → Walk to class'],
  ['Weapon wheel','Hold Tab, point and release','Tap the wheel, then a slot'],
  ['Take a photo','Hold right click, then left click','Tap the camera, then the shutter'],
]
const controls=`<section class="bindings"><h2>School shortcuts</h2><label class="search" hidden>Find a control<input type="search" placeholder="Try “map” or “run”" autocomplete="off"></label>
<table><thead><tr><th>Action</th><th>Keyboard &amp; mouse</th><th>Touch</th></tr></thead><tbody>
${actions.map(([action,key,tap])=>`<tr><th scope="row">${action}</th><td>${key}</td><td>${tap}</td></tr>`).join('\n')}
</tbody></table><p role="status" hidden>No matching controls. Try a shorter word.</p></section>`
const check=`<div class="check"><button type="button" id="check" hidden>Check this browser</button><p role="status">Checks graphics and browser features on this device. No game data is downloaded.</p><noscript>Enable JavaScript to run the check.</noscript></div>`
function article(lang,key,p){
  const {pages,prefix,guide,play,note,language}=locales[lang]
  const localized=langs(key)
  const links=Object.entries(pages).map(([id,topic])=>`<a href="${prefix}/${id}"${id===key?' aria-current="page"':''}>${esc(topic.label)}</a>`).join('')
  const languages=localized.length>1?`<nav class="languages" aria-label="${language}">${localized.map(l=>`<a lang="${l}" hreflang="${l}" href="${pathFor(l,key)}"${lang===l?' aria-current="page"':''}>${l==='pt-BR'?'PT-BR':l.toUpperCase()}</a>`).join('')}</nav>`:''
  const media=p.video?`<video controls playsinline preload="none" poster="/guide/school.jpg" width="1280" height="720" aria-label="${esc(p.caption)}">
<source src="/guide/launch.mp4" type="video/mp4"><track kind="captions" srclang="en" label="English" src="/guide/launch.en.vtt"></video>`
    :p.image?`<img width="${p.image==='touch'?1266:1200}" height="${p.image==='touch'?585:630}" src="/guide/${p.image}.jpg" alt="${esc(p.alt||images[p.image])}">`:''
  return `<!doctype html>
<html lang="${lang}"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
${metadata(lang,key,pathFor(lang,key),p.title+' | Yanix',p.intro,p.image||'school')}
<link rel="icon" href="/favicon.svg" type="image/svg+xml">
<link rel="stylesheet" href="/guide/read.css">
${p.controls||p.check?'<script defer src="/guide/help.js"></script>':''}
</head><body>
<header><div><a class="wordmark" href="${prefix}/about"><img alt="" src="/favicon.svg" width="27" height="27">Yanix</a>
<span class="subtitle">${guide}</span>${languages}<a class="play" href="/">${play}</a></div></header>
<div class="layout"><aside><nav aria-label="${guide}">${links}</nav><details><summary>${guide}</summary><nav>${links}</nav></details></aside>
<main><article><h1>${esc(p.heading)}</h1><p class="intro">${esc(p.intro)}</p>
${media?`<figure>${media}<figcaption>${esc(p.caption)}${p.video?` <a href="${trailer}">${watchLabel[lang]}</a>`:''}</figcaption></figure>`:''}
${p.controls?controls:''}${p.check?check:''}${p.body}
</article><footer><a href="https://github.com/vincentes/yanix-browser">GitHub</a>${note}</footer></main></div>
</body></html>`
}

export function guides(folder,html){
  const write=(file,content)=>writeFileSync(join(folder,file),content)
  mkdirSync(join(folder,'guide'),{recursive:true})
  cpSync(join(here,'media'),join(folder,'guide'),{recursive:true})
  for(const file of ['read.css','help.js'])write('guide/'+file,readFileSync(join(here,file)))
  const paths=['/'], routes=[]
  for(const [lang,{pages}] of Object.entries(locales)){
    for(const [key,page] of Object.entries(pages)){
      const path=pathFor(lang,key)
      paths.push(path)
      const dest=path+'.html'
      mkdirSync(join(folder,'.'+path,'..'),{recursive:true})
      write(dest.slice(1),article(lang,key,page))
      routes.push({src:'^'+path+'/?$',dest})
    }
  }
  write('robots.txt','User-agent: *\nAllow: /\nDisallow: /assets/\nDisallow: /voices/\nDisallow: /_framework/\nDisallow: /catalog.bin\n\nSitemap: '+origin+'/sitemap.xml\n')
  write('sitemap.xml','<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n'+
    paths.map(p=>'  <url><loc>'+origin+p+'</loc></url>').join('\n')+'\n</urlset>\n')
  write('llms.txt','# Yanix\n\n> '+description+' Yanix is an independent fan project.\n\n'+
    paths.map(path=>`- [${path==='/'?'Play':path.slice(1)}](${origin+path})`).join('\n')+'\n')
  const verification='google00053c6c38b26892.html'
  write(verification,'google-site-verification: '+verification)
  const indexKey='2e28a7302637490ba1c990fe6de893a1'
  write(indexKey+'.txt',indexKey)
  const bing='<meta name="msvalidate.01" content="A87478AC80605D3B755B939FF251DC68">'
  write('index.html',html.replace('<title>Yandere Simulator</title>',bing+'\n'+metadata('en','', '/',title,description,'school'))
    .replace('<button id="inspect"','<a class="guideLink" href="/about" target="_blank" rel="noopener">Player guide</a>\n          <button id="inspect"'))
  return routes
}
