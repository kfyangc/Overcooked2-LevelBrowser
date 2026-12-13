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
  const [water,light,dark,wood] = palettes[(n%4+Math.floor(n/4)*3)%6]
  let body = ''
  layouts[n%layouts.length].forEach((row,y)=>[...row].forEach((v,x)=>{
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
const diyPacks=['深夜食堂','海风小镇','甜品工坊','星际快递']
const authors=['阿栗','北岛','一勺糖','小行星']
const diy=packs.push('DIY')-1
const diyNames=['月下拉面 暴走串烧 宵夜档 旋转寿司 午夜便当 双人火锅',
  '浮岛渔港 灯塔早餐 海浪食堂 椰林派对 双桥集市 潮汐码头',
  '奶油迷宫 布丁工厂 松饼大作战 糖果列车 可可火山 冰雪蛋糕',
  '失重披萨 太空补给 极光餐车 星际汉堡 流星厨房 银河速递']
diyNames.forEach((names,group)=>{
  names.split(' ').forEach((name,i)=>{
    const n=i*4+group
    levels.push({pack:diy,id:'d_'+n,n,name,group,author:authors[group],required:0})
  })
})
const pins=new Set(['d_0','1_1','3_2','d_1','1_4','d_2','d_3','2_0','d_4','4_1','d_5','5_2'])
const sources=['我的收藏','官方关卡','DIY 关卡']
const filters=[['全部','官方','DIY'],packs.slice(1,diy),['全部关卡',...diyPacks]]
const views=sources.map(()=>({filter:0,query:'',level:null}))
let source=0
const origin=l=>l.pack===diy?'DIY · '+diyPacks[l.group]:packs[l.pack]
const results=new Map()
const combos=new Set()
const confirmed=new Map()
const preview=packs.map((_,i)=>[2,5].includes(i)?1:i===4?2:0)
const members=['1P　房主','2P　已装 Mod','3P　未装 Mod','4P　已装 Mod']
let role=0, mode=0, page='wall', selected, list=[]
let room='all', activePack=null, mapLevel=null, notice=''
const mixed=()=>room==='mixed'
const vanilla=()=>mixed()&&role===2
const slotOf=l=>preview[l.pack]
const needsSave=l=>confirmed.get(l.pack)!==slotOf(l)
const memberSlot=(dlc,p)=>p===0?confirmed.get(dlc):[0,1,0,2][p]
const scoreKey=(l,s,p)=>[l.id,s,p].join(':')
function score(l,s,p) {
  const key=scoreKey(l,s,p)
  if(results.has(key)) return results.get(key)
  if(l.hidden||l.n>=[8,4,2][s]+p) return null
  return 570+((l.n+3)*739+l.pack*71+s*277+p*413)%1450
}
function rating(value) {return Math.min(4,Math.floor(value/395))}
function total(dlc,s) {
  return levels.reduce((sum,l)=>l.pack===dlc?sum+rating(score(l,s,0)):sum,0)
}
function gate(l,s=slotOf(l)) {
  if(l.hidden) return combos.has(s)?'':'在 1-3 按顺序连续交付 2 单（示例）'
  if(score(l,s,0)!=null) return ''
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
function details() {
  const l=selected
  if(!l) return '<p>可更换筛选条件，或在其他分类按 F 收藏厨房。</p>'
  const players=room==='solo'?[0]:[0,1,2,3]
  const ready=activePack===l.pack
  const rows=[0,1,2].map(s=>`<tr class="${slotOf(l)===s?'active':''}"><th>档 ${s+1}</th>${players.map(p=>{
    const v=mixed()&&p===2?null:score(l,s,p)
    return '<td>'+(v!=null?v+stars(v):'—')+'</td>'
  }).join('')}</tr>`).join('')
  // A vanilla guest shares only the score for this session, with no slot label.
  const current=ready&&room!=='solo'?`<tr class="session-scores"><th>当前</th>${players.map(p=>
    '<td>'+(score(l,memberSlot(l.pack,p),p)??'—')+'</td>').join('')}</tr>`:''
  const reason=gate(l)
  const action=reason?'尚未解锁':needsSave(l)?'确认存档 ›':'进入厨房 ›'
  return `<small>${origin(l)}${l.author?'　作者 · '+l.author:''}</small>
  <div class="line"><strong>${l.name}</strong>${btn('pin',pins.has(l.id)?'♥ 已收藏':'♡ 收藏',role)}</div>
  ${reason?`<div class="reason">${l.hidden?'隐藏关卡':'星级门槛'} · ${reason}</div>`:''}
  <div class="line">玩家最高分<small>${mixed()?'3P 未装 Mod':'个人存档进度'}</small></div>
  <table><tr><th>存档</th>${players.map(p=>'<th>'+(p+1)+'P</th>').join('')}</tr>${rows}${current}</table>
  <small>${mixed()?(ready?'3P 仅共享当前存档分数。':'3P 尚未选档。'):''}卡片星级与解锁状态跟随房主。</small>
  ${btn('enter',role?'跟随房主选关':action,role||reason,'primary')}`
}
function card(l) {
  const s=slotOf(l), v=score(l,s,0), reason=gate(l)
  const art=l.hidden&&reason?'<div class="art mystery"><span>?</span></div>':kitchen(l)
  const overlay=reason?'<span class="lock">'+(l.hidden?'隐藏关卡':'🔒 '+reason)+'</span>':''
  const badge=source===0?`<span class="badge ${l.author?'custom':''}">${origin(l)}</span>`:''
  return btn('pick'+l.id,art+overlay+badge+
    (pins.has(l.id)?'<span class="pin">♥</span>':'')+
    `<div class="meta"><b>${l.name}</b>${v!=null?stars(v):reason?'—':'未完成'}</div>`,role,
    'card'+(selected===l?' current':'')+(reason?' locked':''))
}
function updateList() {
  const {filter,query}=views[source]
  const pool=source===0?[...pins].map(id=>levels.find(l=>l.id===id)):levels
  list=pool.filter(l=>{
    if(source===0&&filter&&filter!==(l.pack===diy?2:1)) return false
    if(source===1&&l.pack!==filter+1) return false
    if(source===2&&(l.pack!==diy||(filter&&l.group!==filter-1))) return false
    return [l.name,origin(l),l.author].join(' ').toLowerCase().includes(query.trim().toLowerCase())
  })
  if(!list.includes(selected)) selected=list[0]
  views[source].level=selected
}
function wall() {
  $('sources').innerHTML=sources.map((p,i)=>btn('source'+i,i?p:'♥ '+p+' '+pins.size,role,i===source?'on':'')).join('')
  $('tabs').innerHTML=filters[source].map((p,i)=>btn('pack'+i,p,role,i===views[source].filter?'on':'')).join('')
  const tab=$('tabs').querySelector('.on')
  $('tabs').scrollLeft=tab.offsetLeft-$('tabs').firstChild.offsetLeft-($('tabs').clientWidth-tab.offsetWidth)/2
  $('query').disabled=!!role
  $('query').value=views[source].query
  $('wall').innerHTML=list.map(card).join('')||'<div class="empty">'+(!source&&!pins.size?'还没有收藏的厨房':'没有匹配的厨房')+'</div>'
  $('details').innerHTML=details()
  const active=$('wall').querySelector('.current')
  if(active) {
    const grid=$('wall')
    const margin=grid.clientWidth*.012
    const bottom=active.offsetTop+active.offsetHeight+margin
    if(active.offsetTop-margin<grid.scrollTop) grid.scrollTop=active.offsetTop-margin
    else if(bottom>grid.scrollTop+grid.clientHeight) grid.scrollTop=bottom-grid.clientHeight
  }
  $('controls').innerHTML=role?'房主正在选关，切回 1P 可继续操作。':
    hot('next','Q / E','切换分类')+'<span><kbd>↑ ↓ ← →</kbd>移动</span>'+hot('enter','Enter','确认')+
    hot('pin','F','收藏')+hot('mode','M',modes[mode]+'模式')+hot('slot','S','预览存档')+hot('back','Esc','主菜单')
}
function scene() {
  const l=selected
  if(page==='play') return kitchen(l)+'<h2>'+packs[l.pack]+' '+l.name+' · '+modes[mode]+'模式</h2>'+
    '<p>'+(mode?'本模式不更新星级。':l.id==='1_2'?'模拟按顺序交付 2 单，完成凯文 1 的示例条件。':'模拟正常结算，更新成绩并保存。')+'</p>'+
    btn('finish','模拟结算',role,'primary')+btn('retry','重试',role)+btn('back','中途退出',role)
  if(page==='save') return '<h2>选择存档 · '+packs[l.pack]+' '+l.name+'</h2>'+
    '<p>本次游玩按内容包记住选择。'+(room==='solo'?'':'队友各自选档的过程自动模拟。')+'</p>'+
    [0,1,2].map(s=>btn('save'+s,'存档 '+(s+1)+'　'+(gate(l,s)?'未解锁':total(l.pack,s)+' ★'),role||gate(l,s),s===slotOf(l)?'primary':'')).join('　')+
    '<p>'+btn('back','取消',role)+'</p>'
  if(page==='menu'||mapLevel===null)
    return '<h2>故事模式</h2><p>'+(role?'等待房主选择厨房。':'从独立入口打开卡片墙。')+'</p>'+btn('open','厨房速选',role,'primary')
  return `<svg class="map" viewBox="0 0 600 240"><rect width="600" height="240" fill="#57bcd8" rx="18"/>
  <path d="M49 116Q40 12 165 32T365 40Q568-8 548 127Q565 221 410 206T189 210Q28 224 49 116" fill="#92c66a" stroke="#ffdc9a" stroke-width="12"/>
  <path d="M90 147Q175 36 275 132T496 78" fill="none" stroke="#ffefbd" stroke-width="24"/>
  <circle cx="273" cy="129" r="29" fill="#2576a0" stroke="white" stroke-width="4"/>
  <text x="273" y="135" fill="white" text-anchor="middle" font-size="16">${mapLevel.name}</text></svg>
  <h2>${packs[mapLevel.pack]} · 世界地图</h2><p>已按原版流程模拟保存，等待房主选择下一关。</p>`
}
function render() {
  if(page==='wall') updateList()
  const show=page==='wall'&&!vanilla()
  $('roles').innerHTML=members.map((label,i)=>btn('role'+i,i===2&&!mixed()?'3P　已装 Mod':label,false,i===role?'on':'')).join('')
  $('roles').hidden=room==='solo'
  $('room').disabled=page!=='wall'
  $('hint').textContent=vanilla()?'原版队友视角':role?'跟随房主 · 只读':'房主操作'
  $('heading').textContent=show?'厨房速选':page==='play'?'厨房体验':page==='save'?'选择存档':mapLevel&&page!=='menu'?'世界地图':'主菜单'
  $('sources').hidden=!show
  $('switch').hidden=!show||!selected
  $('switch').disabled=!!role
  $('session').hidden=!show||!selected
  if(show&&selected) {
    const s=slotOf(selected)
    $('switch').textContent=(needsSave(selected)?'预览':'已选')+' · 房主档 '+(s+1)+' ↻'
    $('session').textContent='★ '+total(selected.pack,s)+'　'+modes[mode]
  }
  $('browser').hidden=!show
  $('scene').hidden=show
  if(show) wall()
  else {
    $('scene').innerHTML=scene()
    $('controls').innerHTML=role?'切回 1P 继续体验房主操作。':page==='play'?hot('finish','Enter','结算')+hot('back','Esc','中途退出'):
      page==='menu'?hot('open','Enter','厨房速选'):hot('enter','Enter','使用预览存档')+hot('back','Esc','取消')
  }
  $('status').textContent=(notice?notice+'　·　':'')+'离线原型，成绩、解锁条件和联机均为模拟数据'
}

function start(s) {
  const dlc=selected.pack
  preview[dlc]=s
  confirmed.set(dlc,s)
  activePack=dlc
  mapLevel=null
  page='play'
  notice='直接进入厨房，跳过世界地图'
}
function leaveKitchen(finished) {
  const l=selected
  if(finished&&!mode) {
    for(let p=0;p<(room==='solo'?1:4);p++) {
      const s=memberSlot(l.pack,p)
      results.set(scoreKey(l,s,p),Math.max(1620,(score(l,s,p)??0)+50))
    }
    if(l.id==='1_2') combos.add(slotOf(l))
  }
  page='wall'
  mapLevel=mixed()&&finished&&l.pack!==diy?l:null
  notice=mapLevel?'混装结算 → 世界地图保存 → 恢复选关，可切换到 3P 查看':
    (finished?'结算保存':'中途退出')+' → 主菜单 → 恢复选关，未加载地图'
}
function act(key) {
  if(key.startsWith('role')) {
    role=+key[4]
    render()
    return
  }
  if(role) return
  if(page==='play') {
    if(key==='retry') notice='重新开始当前厨房'
    else if(['enter','finish','back'].includes(key)) leaveKitchen(key!=='back')
    else return
  } else if(page==='save') {
    const s=key==='enter'?slotOf(selected):/^save[012]$/.test(key)?+key[4]:null
    if(key==='back') page='wall'
    else if(s!=null&&!gate(selected,s)) start(s)
    else return
  } else if(page==='menu') {
    if(!['open','enter'].includes(key)) return
    page='wall'
  } else if(key==='back') {
    page='menu'
    activePack=mapLevel=null
    notice=''
  } else if(key.startsWith('source')||key==='next'||key==='prev') {
    source=key.startsWith('source')?+key[6]:(source+(key==='next'?1:2))%3
    selected=views[source].level
    notice=''
  } else if(key.startsWith('pack')) {
    views[source].filter=+key[4]
    notice=''
  } else if(key==='mode') mode=(mode+1)%3
  else if(!selected) return
  else if(key==='slot') {
    preview[selected.pack]=(slotOf(selected)+1)%3
    notice='只切换预览，确认进关后才更换存档'
  } else if(key==='pin') {
    if(pins.has(selected.id)) pins.delete(selected.id)
    else pins.add(selected.id)
  } else if(key.startsWith('pick')) {
    const target=list.find(l=>l.id===key.slice(4))
    if(target===selected) return act('enter')
    selected=target
  } else if(key==='enter') {
    if(gate(selected)) return
    if(needsSave(selected)) page='save'
    else start(slotOf(selected))
  } else if(key.startsWith('Arrow')) {
    const cols=getComputedStyle($('wall')).gridTemplateColumns.split(' ').length
    const delta={ArrowLeft:-1,ArrowRight:1,ArrowUp:-cols,ArrowDown:cols}[key]
    selected=list[list.indexOf(selected)+delta]||selected
  } else return
  render()
}
$('room').onchange=e=>{
  room=e.target.value
  e.target.blur()
  role=0
  activePack=mapLevel=null
  confirmed.clear()
  notice='模拟房间已切换，首次进关需重新确认存档'
  render()
}
$('query').oninput=e=>{
  views[source].query=e.target.value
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
  if(e.ctrlKey||e.altKey||e.metaKey||role||e.target.matches('select')) return
  if(e.key==='Enter'&&document.activeElement.matches('button:focus-visible,a')) return
  if(e.target===$('query')) {
    if(!e.isComposing&&['Enter','Escape'].includes(e.key)) {
      e.preventDefault()
      if(e.key==='Escape') { views[source].query=''; render() }
      e.target.blur()
    }
    return
  }
  const key={Enter:'enter',Escape:'back',q:'prev',e:'next',f:'pin',m:'mode',s:'slot'}[e.key]||e.key
  if(key.startsWith('Arrow')||key!==e.key) {
    e.preventDefault()
    if(!e.repeat||key.startsWith('Arrow')) act(key)
  }
})
render()
