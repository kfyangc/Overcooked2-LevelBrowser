const $ = id => document.getElementById(id)
const packs = ['♥ 收藏','故事模式','节日大餐','海岛度假','野营篝火','饥饿部落','狂欢节']
const modes = ['正常','练习','生存']
const layouts = [
  ['  twwspp  ',' b      b ','   wwww   ',' d      d ','  ppswwt  '],
  ['wwpp  twws','b   ww   d','w        w','s   ww   b','dwww  ppww'],
  [' tww  ppw ',' b w  w d ','   w  w   ',' d w  w b ',' pps  wwt '],
  ['  wwppww  ','  b    s  ','tw  ww  wd','  d    b  ','  wwppww  '],
  ['twwppwwwws','b        b','  wwwwww  ','d        d','swwwwppwwt'],
  ['tpw    wsd','w   ww   w','w b    b w','w   ww   w','dsw    wpt'],
  ['   wwwt   ',' p      d ',' p bwwb d ',' s      w ','   twww   '],
  ['wwww  wwww','p  b  b  s','p  w  w  t','w        w','dsww  wwpp'],
  ['twws  wppw','   b     w','wwww  wwww','w     b   ','wppw  swwd'],
  ['  ww  ww  ','  pp  bb  ','ts      dt','  bb  pp  ','  ww  ww  '],
  [' wwwwwwww ',' p      t ',' p  bb  s ',' b      w ',' dwwwwppw '],
  ['tsww  wppw','b   ww   w','  w    w  ','w   ww   b','wppw  wwst']
]
// Original miniature kitchen plans. Each letter places one piece of equipment.
const palettes = [
  ['#4697af','#efd2a1','#daac74','#985535'],['#669445','#dad8c3','#b2b49f','#895038'],
  ['#4286a2','#e2f0ef','#adcee0','#436386'],['#963d36','#68565c','#51434c','#733429'],
  ['#158ea6','#e9bb82','#d79255','#805035'],['#477558','#c49e89','#a17e73','#684745']
]
const tools = {
  p:'<rect width="22" height="22" rx="2" fill="#40505a"/><circle cx="11" cy="11" r="9" fill="#fa7940"/><circle cx="11" cy="10" r="7" fill="#202c3a" stroke="#c9d9dc" stroke-width="2"/>',
  b:'<rect x="2" y="3" width="18" height="15" rx="3" fill="#ffcf7c"/><path d="M6 15L15 5" stroke="#634533" stroke-width="4"/><path d="M9 12L16 5" stroke="white" stroke-width="4"/>',
  d:'<circle cx="11" cy="11" r="9" fill="white"/><circle cx="11" cy="11" r="6" fill="#cee4ee"/>',
  s:'<rect width="22" height="22" rx="3" fill="#a6b6bf"/><rect x="3" y="3" width="16" height="16" rx="3" fill="#51b7d7"/><path d="M11 0V9" stroke="white" stroke-width="4"/>',
  t:'<circle cx="11" cy="12" r="9" fill="#ef493f"/><path d="M5 4L11 6L17 2L13 10H8Z" fill="#6da72e"/>'
}
function kitchen(level) {
  const n = level.n + (level.pack-1)*5 + (level.author?2:0)
  const theme=level.author?level.group+Math.floor(level.group/6)+level.index%2:n%4+Math.floor(n/4)*3
  const [water,light,dark,wood] = palettes[theme%palettes.length]
  let body = ''
  layouts[(n+(level.group??0)*3)%layouts.length].forEach((row,y)=>[...row].forEach((v,x)=>{
    const color = (x+y)%2 ? light : dark
    body += `<g transform="translate(${15+x*23} ${15+y*23})"><rect width="23.3" height="23.3" fill="${color}"/>`
    if(v!==' ') body += `<rect y="-2" width="23" height="25" rx="2" fill="#57312c"/><rect y="-5" width="22" height="22" rx="2" fill="${wood}" stroke="#e19f64"/><g transform="translate(0 -5)">${tools[v]||''}</g>`
    body += '</g>'
  }))
  return `<svg class="art" viewBox="0 0 260 144" aria-hidden="true"><rect width="260" height="144" fill="${water}"/><path d="M4 26v26m248 30v30M45 6h38m60 131h52" stroke="#ffffff54" stroke-width="4"/><rect x="10" y="9" width="240" height="126" rx="5" fill="#57342c"/>${body}</svg>`
}
// The catalog and unlock targets are deliberately small, fictional test cases.
const levels = packs.flatMap((_,pack)=>{
  if(!pack) return []
  const width=pack===1?6:4
  const rows=Array.from({length:pack===1?36:12},(_,n)=>({
    pack,n,id:pack+'_'+n,name:(Math.floor(n/width)+1)+'-'+(n%width+1),
    required:Math.floor(n/4)*9
  }))
  if(pack===1) rows.splice(6,0,{pack,n:36,id:'1_k1',name:'凯文 1',hidden:true})
  return rows
})
// DIY packs are filters over a single simulated DIY save library.
const diyPacks=('深夜食堂 海风小镇 甜品工坊 星际快递 一人寿司 双子茶楼 三味面馆 海底厨房 '+
  '山间小屋 霓虹夜市 魔法学院 冬日集市 风车农场 天空之城 南瓜小镇 古堡宴会 '+
  '森林派对 迷雾港口 纸船早餐 西部酒馆 沙漠绿洲 桃花源 粽夏夜 樱花车站 '+
  '云端烧烤 热带风暴 小熊咖啡馆 彩虹工厂 大漠驿站 烟花大会 雪山营地 潜水艇 '+
  '披萨快线 月球基地 火锅英雄 熊猫饭庄 幽灵邮局 旋转餐厅 向日葵田 夏日祭 '+
  '雪糕列车 竹林客栈 跨海大桥 海盗宝藏 大理石宫殿 火山脚下 旧城故事 花园餐厅').split(' ')
const authors='阿栗 北岛 一勺糖 小行星 青柠 白桃 木棉 团子'.split(' ')
const diy=packs.push('DIY')-1
const diyNames=['月下拉面 暴走串烧 宵夜档 旋转寿司 午夜便当 双人火锅',
  '浮岛渔港 灯塔早餐 海浪食堂 椰林派对 双桥集市 潮汐码头',
  '奶油迷宫 布丁工厂 松饼大作战 糖果列车 可可火山 冰雪蛋糕',
  '失重披萨 太空补给 极光餐车 星际汉堡 流星厨房 银河速递']
const groups=diyPacks.map((name,group)=>{
  const author=authors[group%authors.length]
  const count=[6,6,6,6,1,2,3][group]??(8+group%6)
  const items=Array.from({length:count},(_,i)=>{
    const n=group<4?i*4+group:group*16+i
    return {pack:diy,id:'d_'+n,n,name:diyNames[group]?.split(' ')[i]??name+' '+(i+1),
      group,index:i,author,required:0}
  })
  levels.push(...items)
  return {pack:diy,id:'g_'+group,group,name,author,items}
})
const remoteGroups=['云朵面包','冰河码头','七彩小铺'].map((name,i)=>({
  pack:diy,id:'remote_'+i,name,author:authors[i],remote:true,items:[]
}))
const pins=new Set(['d_0','1_1','3_2','d_1','1_4','d_2','d_3','2_0','d_4','4_1','d_5','5_2'])
const sources=['我的收藏','官方关卡','DIY 关卡']
const filters=[['全部','官方','DIY'],packs.slice(1,diy),[]]
const views=sources.map(()=>({filter:0,query:'',level:null}))
let source=1
const origin=l=>l.pack===diy?'DIY · '+diyPacks[l.group]:packs[l.pack]
const results=new Map()
const combos=new Set()
// Browsing, consent and the actual loaded session are independent.
const confirmed=new Map(), choices=new Map(), created=new Set()
let role=0, mode=0, page='wall', selected, list=[], room='mixed', notice=''
let session=null, mapLevel=null, vanTimer, vanTarget=null
const mixed=()=>room==='mixed'
const players=()=>room==='solo'?[0]:mixed()?[0,1,2]:[0,1,2,3]
const native=p=>mixed()&&p===1
const vanilla=()=>native(role)
const frozen=()=>page==='ready'
const slotKey=(pack,p)=>pack+':'+p
const slotOf=(l,p=0)=>choices.get(slotKey(l.pack,p))??(p===2?1:0)
const emptySlot=(pack,p,s)=>s===2&&!created.has(slotKey(pack,p))
const sameSession=()=>session?.pack===selected.pack
const ready=p=>native(p)?sameSession()||nativeChoice!=null:
  confirmed.get(slotKey(selected.pack,p))===slotOf(selected,p)
let nativeChoice=null
const scoreKey=(l,s,p)=>[l.id,s,p].join(':')
let opened=null
const browsing=()=>source===2&&!opened
const currentView=()=>source===2&&opened?opened.view:views[source]
const labels={ok:'全员可玩',missing:'缺少关卡集',version:'版本不一致',unknown:'未上报',sync:'同步中',remote:'队友独有',solo:'已安装'}
function availability(l) {
  if(l.pack!==diy) return null
  const states=players().map(p=>native(p)?'unknown':'ok')
  if(l.remote) states[0]='missing'
  else if(room!=='solo') {
    const issue=['ok','missing','version','sync','ok','ok','ok','ok','missing','version'][l.group%10]
    const player=1+l.group%(states.length-1)
    if(issue!=='ok') states[mixed()?2:player]=issue
  }
  const kind=l.remote?'remote':room==='solo'?'solo':states.includes('missing')?'missing':
    states.includes('sync')?'sync':states.includes('version')?'version':states.includes('unknown')?'unknown':'ok'
  const text=states.map((v,i)=>v==='ok'?'':(i+1)+'P '+labels[v]).filter(Boolean).join(' · ')||labels[kind]
  return {states,kind,text,blocked:['missing','remote','sync'].includes(kind),warn:['unknown','version'].includes(kind)}
}
function library() {
  const all=room==='solo'?groups:groups.concat(remoteGroups)
  const byKind=kind=>all.filter(g=>availability(g).kind===kind)
  const ready=byKind('ok')
  const pending=all.filter(g=>['sync','unknown'].includes(availability(g).kind))
  const pools=[room==='solo'?groups:ready.concat(groups.filter(g=>availability(g).kind!=='ok')),
    ready,byKind('missing'),byKind('version'),pending,byKind('remote')]
  const tabs=['本地','全员可玩','缺包','版本异常','待确认','队友独有']
  return {tabs:tabs.slice(0,room==='solo'?1:6).map((name,i)=>name+' '+pools[i].length),pool:pools[views[2].filter]}
}
function progress(g) {
  return g.items.filter(l=>score(l,slotOf(l),0)!=null).length
}
const thumbnails=new Map()
function thumbnail(l) {
  if(!thumbnails.has(l.id)) {
    const svg=kitchen(l).replace('<svg ','<svg xmlns="http://www.w3.org/2000/svg" ')
    thumbnails.set(l.id,URL.createObjectURL(new Blob([svg],{type:'image/svg+xml'})))
  }
  return thumbnails.get(l.id)
}
function groupCard(g) {
  const a=availability(g)
  const art=g.remote?'<div class="art mystery">仅队友安装</div>':
    `<div class="art cover"><img loading="lazy" alt="" src="${thumbnail(g.items[0])}"><span>${g.items.length+' 关'}</span></div>`
  const count=g.remote?'':'通关 '+progress(g)+'/'+g.items.length
  return btn('pick'+g.id,'<div class="paper">'+art+'<div class="meta"><b>'+g.name+'</b>'+count+'</div>'+
    '<div class="state '+a.kind+'">'+(g.remote?labels.remote:a.text)+'</div></div>',role,'card collection'+(g.remote?'':' stack')+(selected===g?' current':''))
}
function groupDetails(g) {
  const a=availability(g)
  const mods=[
    ['BepInEx','5.4.23.4'],['DIYLevel','0.11.1'],['Runtime','4.2.0'],
    ['FastInit','1.10.1','1.10.0'],['长消息修复','0.2.3',''],['体验优化','2.0.6'],
    ['LevelBrowser','0.1.0.17']
  ]
  const rows=mods.map(([name,host,second=host])=>'<tr><th>'+name+'</th>'+a.states.map((_,i)=>{
    const v=native(i)?(name==='LevelBrowser'?'':'?'):i?second:host
    const cls=v==='?'?'':!v?'missing':v===host?'ok':'version'
    return '<td class="'+cls+'">'+(v||'未安装')+'</td>'
  }).join('')+'</tr>').join('')
  return `<small>DIY 关卡集　·　${g.author}</small><div class="line"><strong>${g.name}</strong></div>
    ${g.remote?'<p>房主未安装，仅显示队友上报的信息。</p>':
    '<div class="line">房主通关进度 <b>'+progress(g)+' / '+g.items.length+'</b></div><progress max="'+g.items.length+'" value="'+progress(g)+'"></progress>'}
    <table class="versions"><tr><th>Mod</th>${a.states.map((_,i)=>'<th>'+(i+1)+'P</th>').join('')}</tr>${rows}</table>
    <small>关卡集 · ${a.text}</small>
    ${btn('enter',g.remote?'房主未安装':'浏览关卡 ›',role||g.remote,'primary')}`
}
function score(l,s,p) {
  const key=scoreKey(l,s,p)
  if(results.has(key)) return results.get(key)
  if(s===2) return null
  if(l.pack===diy) return (l.n*7+s*3+p)%13<6-s?620+(l.n*137+s*259+p*73)%1300:null
  if(l.hidden||l.n>=[8,4,2][s]+p) return null
  return 570+((l.n+3)*739+l.pack*71+s*277+p*413)%1450
}
function rating(value) {return Math.min(4,Math.floor(value/395))}
function total(dlc,s) {
  return levels.reduce((sum,l)=>l.pack===dlc?sum+rating(score(l,s,0)):sum,0)
}
function gate(l,s=slotOf(l)) {
  if(l.pack===diy) return ''
  if(l.hidden) return combos.has(s)?'':'在 1-3 按顺序连续交付 2 单（示例）'
  if(score(l,s,0)!=null) return ''
  if(l.n>0&&score(levels.find(x=>x.pack===l.pack&&x.n===l.n-1),s,0)==null) return '需完成前一关'
  const have=total(l.pack,s)
  return have<l.required?have+' / '+l.required+' ★':''
}
function stars(value) {
  const count=rating(value)
  return '<span class="stars">'+'★'.repeat(count)+'<i>'+'★'.repeat(4-count)+'</i></span>'
}
function btn(action,text,disabled=false,cls='') {
  return `<button data-do="${action}" class="${cls}" ${disabled?'disabled':''}>${text}</button>`
}
function hot(action,key,label) {
  return btn(action,'<kbd>'+key+'</kbd>'+label)
}
function slotTable(l,a) {
  const header=players().map(p=>'<th class="'+(p===role?'self':'')+'">'+(p+1)+'P'+(p===role?' · 我':'')+'</th>').join('')
  const rows=[0,1,2].map(s=>{
    const cells=players().map(p=>{
      if(native(p)||['missing','sync'].includes(a?.states[p])) return '<td>—</td>'
      const v=score(l,s,p), mine=p===role, picked=slotOf(l,p)===s
      const content=emptySlot(l.pack,p,s)?'空存档':v==null?'未完成':v+stars(v)
      return '<td class="'+(mine?'self ':'')+(picked?'chosen':'')+'">'+
        (mine?btn('slot'+s,content,false,'score'):content)+'</td>'
    }).join('')
    return '<tr><th>档 '+(s+1)+'</th>'+cells+'</tr>'
  }).join('')
  const current=mixed()?'<tr class="session-scores"><th>当前</th>'+players().map(p=>
    '<td>'+(sameSession()?(score(l,session.slots[p],p)??'—'):'—')+'</td>').join('')+'</tr>':''
  return '<table class="saves"><tr><th>存档</th>'+header+'</tr>'+rows+current+'</table>'
}
function slotControls(l) {
  const s=slotOf(l,role), empty=emptySlot(l.pack,role,s)
  const confirm=ready(role)?'<b>✓ 已确认</b>':btn('confirm',empty?'确认新建':'确认存档',false,'accept')
  return '<div class="selector">'+btn('minus','‹')+'我的存档 '+(s+1)+btn('slot','›')+confirm+'</div>'
}
function details() {
  const l=selected
  if(!l&&browsing()) return '<p>没有匹配的关卡集，请切换筛选或清空搜索。</p>'
  if(!l) return '<p>可更换筛选条件，或在其他分类按 F 收藏厨房。</p>'
  if(browsing()) return groupDetails(l)
  const a=availability(l), reason=gate(l)
  const action=a?.blocked?'暂不可进入':reason?'尚未解锁':!ready(0)?'请先确认存档':a?.warn?'核对关卡集 ›':'开始游戏 ›'
  const hint=emptySlot(l.pack,role,slotOf(l,role))?'新档在开始游戏时创建，不覆盖已有存档。':
    mixed()?'2P 仅共享已加载的当前分数。':'卡片星级和解锁状态跟随房主。'
  const status=players().map(p=>'<span class="'+(ready(p)?'yes':'')+'">'+(p+1)+'P '+
    (ready(p)?'✓ 已准备':native(p)?'原版选档中':'待确认')+'</span>').join('')
  return `<small>${origin(l)}${l.author?'　'+l.author:''}</small>
    <div class="line"><strong>${l.name}</strong>${btn('pin',pins.has(l.id)?'♥ 已收藏':'♡ 收藏',role||frozen())}</div>
    ${reason?'<div class="reason">'+reason+'</div>':a?'<div class="state '+a.kind+'">'+a.text+'</div>':''}
    ${slotTable(l,a)}${slotControls(l)}
    ${frozen()?'<div class="readiness">'+status+'</div>':'<small>'+hint+'</small>'}
    ${frozen()?(role?'<div class="waiting">等待全员准备</div>':btn('back','取消准备',false,'cancel')):
       role?'<div class="waiting">跟随房主选关</div>':btn('enter',action,reason||a?.blocked||!ready(0),'primary')}`
}
function card(l) {
  const s=slotOf(l), v=score(l,s,0), reason=gate(l)
  const art=l.hidden&&reason?'<div class="art mystery"><span>?</span></div>':kitchen(l)
  const overlay=reason?'<span class="lock">'+(l.hidden?'隐藏关卡':'🔒 '+reason)+'</span>':''
  const a=availability(l)
  const status=a&&room!=='solo'?'<span class="signal '+a.kind+'">'+labels[a.kind]+'</span>':''
  const badge=source===0?`<span class="badge ${l.author?'custom':''}">${origin(l)}</span>`:''
  return btn('pick'+l.id,art+overlay+badge+status+
    (pins.has(l.id)?'<span class="pin">♥</span>':'')+
    `<div class="meta"><b>${l.name}</b>${v!=null?stars(v):reason?'—':'未完成'}</div>`,role,
    'card'+(selected===l?' current':'')+(reason?' locked':''))
}
function updateList() {
  const {filter,query}=currentView()
  const term=query.trim().toLowerCase()
  const pool=source===0?[...pins].map(id=>levels.find(l=>l.id===id)):
    source===1?levels.filter(l=>l.pack===filter+1):opened?opened.items:library().pool
  list=pool.filter(l=>{
    if(source===0&&filter&&filter!==(l.pack===diy?2:1)) return false
    return !term||[l.name,l.items?'':origin(l),l.author].join(' ').toLowerCase().includes(term)||
      l.items?.some(item=>item.name.toLowerCase().includes(term))
  })
  if(!list.includes(selected)) selected=list[0]
  currentView().level=selected
}
function wall() {
  $('sources').innerHTML=sources.map((p,i)=>btn('source'+i,i?p:'♥ '+p+' '+pins.size,role,i===source?'on':'')).join('')
  const tabs=browsing()?library().tabs:filters[source]
  $('tabs').innerHTML=source===2&&opened?btn('back','‹ 关卡集　/　'+opened.name,role,'on'):tabs.map((p,i)=>btn('pack'+i,p,role,i===views[source].filter?'on':'')).join('')
  const tab=$('tabs').querySelector('.on')
  $('tabs').scrollLeft=tab.offsetLeft-$('tabs').firstChild.offsetLeft-($('tabs').clientWidth-tab.offsetWidth)/2
  $('query').hidden=source!==2
  $('query').disabled=!!role
  $('query').value=currentView().query
  $('wall').innerHTML=list.map(browsing()?groupCard:card).join('')||'<div class="empty">'+(browsing()?'没有匹配的关卡集':!source&&!pins.size?'还没有收藏的厨房':'没有匹配的厨房')+'</div>'
  $('details').innerHTML=details()
  const active=$('wall').querySelector('.current')
  if(active) {
    const grid=$('wall')
    const margin=grid.clientWidth*.012
    const bottom=active.offsetTop+active.offsetHeight+margin
    if(active.offsetTop-margin<grid.scrollTop) grid.scrollTop=active.offsetTop-margin
    else if(bottom>grid.scrollTop+grid.clientHeight) grid.scrollTop=bottom-grid.clientHeight
  }
  if(frozen()) {
    for(const node of document.querySelectorAll('#sources button,#tabs button,#wall button,#query')) node.disabled=true
  }
  const personal=browsing()||!selected?'':hot('slot','S','切换存档')+hot('confirm','R','确认存档')
  $('controls').innerHTML=frozen()?personal+(role?'':hot('back','Esc','取消准备')):
    role?personal+'<span>仅可操作自己的存档</span>':
    hot('next','Q / E','切换分类')+'<span><kbd>↑ ↓ ← →</kbd>移动</span>'+hot('enter','Enter','确认')+
    (browsing()?'':hot('pin','F','收藏'))+hot('mode','M',modes[mode]+'模式')+personal+hot('back','Esc','返回')
}
function nativePicker() {
  return '<h2>'+packs[selected.pack]+' · 选择存档</h2><p>2P　'+(selected.pack===diy?'DIYLevel':'原版')+' 选档</p>'+
    '<div class="native-slots">'+[0,1,2].map(s=>btn('native'+s,'存档 '+(s+1)+'<br><small>'+
      (emptySlot(selected.pack,role,s)?'新建存档':(score(selected,s,role)??'—')+' 分')+'</small>')).join('')+'</div>'
}
function nativeView() {
  if(frozen()) return ready(role)?'<h2>存档已选择</h2><p>等待其他玩家准备</p>':nativePicker()
  if(!session) return '<h2>餐车 · 主菜单</h2><p>等待房主选择厨房</p>'
  if(session.pack===diy) return '<h2>DIYLevel · 关卡列表</h2><p>'+origin(session.level)+' · 等待房主</p>'+kitchen(session.level)
  const l=mapLevel
  const x=95+(l.n%6)*82,y=127-46*Math.sin((x-90)/90)
  return `<h2>${packs[l.pack]} · 世界地图</h2>
    <svg class="map" viewBox="0 0 600 240" aria-label="餐车位于 ${l.name}">
    <rect width="600" height="240" fill="#57bcd8" rx="18"/>
    <path d="M49 116Q40 12 165 32T365 40Q568-8 548 127Q565 221 410 206T189 210Q28 224 49 116" fill="#92c66a" stroke="#ffdc9a" stroke-width="12"/>
    <polyline points="${Array.from({length:26},(_,i)=>[90+i*17,127-46*Math.sin(i*17/90)]).join(' ')}" fill="none" stroke="#ffefbd" stroke-width="23" stroke-linecap="round"/>
    <g transform="translate(${x} ${y})"><ellipse rx="34" ry="10" fill="#326e6255"/>
    <path d="M-29 0V-34H12L28-16V0Z" fill="#fa8335" stroke="white" stroke-width="4"/>
    <path d="M7-29H12L22-16H7Z M-22-28H0V-15H-22Z" fill="#defaff"/>
    <g fill="#183f5d"><circle cx="-16" r="7"/><circle cx="17" r="7"/></g></g></svg>
    <div class="preview">${kitchen(l)}<div>关卡预览<h2>${l.name}</h2></div></div>`
}
// Only a stable host focus on the current official map moves the van.
function syncVan() {
  const target=mixed()&&page==='wall'&&selected&&sameSession()&&selected.pack!==diy&&!gate(selected)?selected:null
  if(vanTarget===target) return
  clearTimeout(vanTimer)
  vanTarget=target
  if(target&&target!==mapLevel) vanTimer=setTimeout(()=>{
    mapLevel=target
    if(vanilla()) render()
  },1000)
}
function scene() {
  const l=selected
  if(page==='menu') return '<h2>餐车 · 主菜单</h2><p>房间已保留</p>'+btn('open','厨房速选',role,'primary')
  if(page==='play') return kitchen(l)+'<h2>'+origin(l)+' · '+l.name+' · '+modes[mode]+'模式</h2>'+
    '<p>'+(mode?'本模式不更新星级。':'模拟正常结算，更新各自存档的成绩。')+'</p>'+
    btn('finish','模拟结算',role,'primary')+btn('retry','重试',role)+btn('back','中途退出',role)
  if(vanilla()) return nativeView()
  if(role) return '<h2>等待房主确认</h2>'
  if(page==='exit') return '<h2>退出选关？</h2><p>所有玩家将返回餐车，保留当前房间和已确认的存档。</p>'+
    btn('quit','返回餐车',false,'primary')+btn('back','继续选关')
  return '<h2>'+origin(l)+' · '+l.name+'</h2><p>'+availability(l).text+
    '，请先与队友核对版本。</p>'+btn('continue','仍然继续',false,'primary')+btn('back','取消')
}
function render() {
  if(page==='wall') updateList()
  syncVan()
  const show=(page==='wall'||frozen())&&!vanilla()
  $('roles').innerHTML=players().map(p=>btn('role'+p,(p+1)+'P　'+
    (!p?'房主':native(p)?'无 LevelBrowser':'已安装'),false,p===role?'on':'')).join('')
  $('roles').hidden=room==='solo'
  $('room').disabled=!['wall','menu'].includes(page)
  $('auto').hidden=!frozen()||role!==0||!ready(0)
  const waiting=frozen()?players().filter(p=>!ready(p)).map(p=>(p+1)+'P').join('、'):''
  $('hint').textContent=frozen()?(ready(role)?'等待 '+waiting+' 确认存档':'请确认自己的存档'):
    vanilla()?'原版队友视角':role?'跟随房主 · 可独立选档':'房主操作'
  $('heading').textContent=show?'厨房速选':page==='play'?'厨房体验':vanilla()?'2P 视角':page==='warning'?'检查关卡集':page==='exit'?'退出选关':'主菜单'
  $('sources').hidden=!show
  $('session').hidden=!show||!selected
  if(show&&selected) $('session').textContent='房主档 '+(slotOf(selected)+1)+'　★ '+total(selected.pack,slotOf(selected))+'　'+modes[mode]
  $('browser').hidden=!show
  $('scene').hidden=show
  if(show) wall()
  else {
    $('scene').innerHTML=scene()
    $('controls').innerHTML=role?'顶部可切换玩家视角':page==='play'?hot('finish','Enter','结算')+hot('back','Esc','中途退出'):
      page==='menu'?hot('open','Enter','厨房速选'):hot('back','Esc','取消')
  }
  const prompt=frozen()?'在顶部切换视角，逐个确认存档':notice
  $('status').textContent=(prompt?prompt+'　·　':'')+'离线原型 · 存档、关卡、联机及场景切换均为模拟'
}
function confirmSlot(p) {
  confirmed.set(slotKey(selected.pack,p),slotOf(selected,p))
}
function begin() {
  nativeChoice=null
  page='ready'
}
function loadIfReady() {
  if(!frozen()||!players().every(ready)) return
  const l=selected
  if(gate(l)||availability(l)?.blocked) { page='wall'; return }
  const slots=players().map(p=>native(p)?nativeChoice??session.slots[p]:slotOf(l,p))
  slots.forEach((s,p)=>{if(s===2) created.add(slotKey(l.pack,p))})
  session={pack:l.pack,level:l,slots}
  mapLevel=null
  page='play'
  notice='已加载各自存档 · 直接进入厨房'
}
function leaveKitchen(finished) {
  const l=selected
  if(finished&&!mode) {
    session.slots.forEach((s,p)=>results.set(scoreKey(l,s,p),Math.max(1620,(score(l,s,p)??0)+50)))
    if(l.id==='1_2') combos.add(slotOf(l))
  }
  page='wall'
  mapLevel=mixed()&&l.pack!==diy?l:null
  notice=(finished?'已结算':'中途退出')+' · 已返回选关'+(mixed()?'，切换至 2P 查看队友画面':'，未加载世界地图')
}
function act(key) {
  if(key.startsWith('role')) {
    role=+key[4]
    render()
    return
  }
  if((page==='wall'||frozen())&&selected&&!browsing()&&!vanilla()&&
      (key==='minus'||/^slot[012]?$/.test(key)||key==='confirm')) {
    const id=slotKey(selected.pack,role)
    const before=slotOf(selected,role)
    if(key==='confirm') confirmSlot(role)
    else {
      const next=/^slot[012]$/.test(key)?+key[4]:(before+(key==='minus'?2:1))%3
      if(next!==before) {
        choices.set(id,next)
        confirmed.delete(id)
        if(frozen()&&!role&&gate(selected)) {
          page='wall'
          nativeChoice=null
        }
      }
    }
    notice=key==='confirm'?'已确认，开始游戏时加载':'仅切换预览，尚未读写存档'
  } else if(frozen()) {
    if(key==='back'&&!role) {page='wall'; nativeChoice=null; notice='已取消准备'}
    else if(key==='auto'&&!role&&ready(0)) {
      for(const p of players().filter(p=>!ready(p))) {
        if(native(p)) nativeChoice=0
        else confirmSlot(p)
      }
    } else if(vanilla()&&!ready(role)&&/^native[012]$/.test(key)) nativeChoice=+key[6]
    else return
  } else if(role) return
  else if(page==='exit') {
    if(key==='back') page='wall'
    else if(key==='quit') {page='menu'; session=mapLevel=null; notice=''}
  } else if(page==='warning') {
    if(key==='back') page='wall'
    else if(key==='continue'&&!availability(selected).blocked) begin()
    else return
  } else if(page==='play') {
    if(key==='retry') notice='重新开始当前厨房'
    else if(['enter','finish','back'].includes(key)) leaveKitchen(key!=='back')
    else return
  } else if(page==='menu') {
    if(!['open','enter'].includes(key)) return
    page='wall'
  } else if(key==='back') {
    if(source===2&&opened) {
      opened=null
      selected=views[2].level
      render()
      return
    }
    page='exit'
    notice=''
  } else if(key.startsWith('source')||key==='next'||key==='prev') {
    source=key.startsWith('source')?+key[6]:(source+(key==='next'?1:2))%3
    selected=currentView().level
    notice=''
  } else if(key.startsWith('pack')) {
    views[source].filter=+key[4]
    notice=''
  } else if(key==='mode') mode=(mode+1)%3
  else if(!selected) return
  else if(key==='pin') {
    if(browsing()) return
    if(pins.has(selected.id)) pins.delete(selected.id)
    else pins.add(selected.id)
  } else if(key.startsWith('pick')) {
    const target=list.find(l=>l.id===key.slice(4))
    if(target===selected) return act('enter')
    selected=target
  } else if(key==='enter') {
    if(browsing()) {
      if(selected.remote) return
      opened=selected
      opened.view??={query:'',level:null}
      const term=views[2].query.toLowerCase().trim()
      opened.view.query=[opened.name,opened.author].some(v=>v.toLowerCase().includes(term))?'':term
      selected=opened.view.level
    } else if(gate(selected)||availability(selected)?.blocked) return
    else if(!ready(0)) notice='请先在右侧确认自己的存档'
    else if(availability(selected)?.warn) page='warning'
    else begin()
  } else if(key.startsWith('Arrow')) {
    const cols=getComputedStyle($('wall')).gridTemplateColumns.split(' ').length
    const delta={ArrowLeft:-1,ArrowRight:1,ArrowUp:-cols,ArrowDown:cols}[key]
    selected=list[list.indexOf(selected)+delta]||selected
  } else return
  loadIfReady()
  render()
}
$('room').onchange=e=>{
  room=e.target.value
  views[2].filter=0
  if(!opened) views[2].level=null
  if(browsing()) selected=null
  e.target.blur()
  role=0
  session=mapLevel=null
  confirmed.clear()
  notice='模拟房间已切换，首次进关需重新确认存档'
  render()
}
$('query').oninput=e=>{
  currentView().query=e.target.value
  render()
}
document.addEventListener('click',e=>{
  const b=e.target.closest('[data-do]')
  if(b&&!b.disabled) {
    b.blur()
    act(b.dataset.do)
  }
})
document.addEventListener('keydown',e=>{
  if(e.ctrlKey||e.altKey||e.metaKey||e.target.matches('select')) return
  if(e.key==='Enter'&&document.activeElement.matches('button:focus-visible,a')) return
  if(e.target===$('query')) {
    if(!e.isComposing&&['Enter','Escape'].includes(e.key)) {
      e.preventDefault()
      if(e.key==='Escape') { currentView().query=''; render() }
      e.target.blur()
    }
    return
  }
  const key={Enter:'enter',Escape:'back',q:'prev',e:'next',f:'pin',m:'mode',s:'slot',r:'confirm'}[e.key]||e.key
  if(key.startsWith('Arrow')||key!==e.key) {
    e.preventDefault()
    if(!e.repeat||key.startsWith('Arrow')) act(key)
  }
})
render()
