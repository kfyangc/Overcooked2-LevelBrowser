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
  const n = level.n + (level.pack-1)*5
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
const levels = packs.flatMap((name,pack)=>Array.from({length:pack===1?36:pack?12:0},(_,n)=>{
  const width = pack===1?6:4
  return {pack,n,id:pack+'_'+n,name:(Math.floor(n/width)+1)+'-'+(n%width+1)}
}))
const pins = new Set(['1_1','1_4','3_2'])
const results = new Map()
let role=0, pack=1, slot=0, mode=0, page='wall', atlas=false, selected=levels[0], list=[]
const currentPack = () => atlas ? pack : sessionPack
let sessionPack=1
const unlocked = (l,s=slot) => l.n < (l.pack===1?[28,14,5]:[10,6,2])[s]
function score(l,s,p) {
  if(!unlocked(l,s)) return null
  const key=l.id+'-'+s
  if(!p && results.has(key)) return results.get(key)
  return 570+((l.n+3)*739+l.pack*71+s*277+p*413)%1450
}
function stars(value) {
  const count=Math.min(4,Math.floor(value/395))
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
  if(!l) return '<p>在其他分组按 F 收藏厨房。</p>'
  const rows=[0,1,2].map(s=>`<tr class="${slot===s?'active':''}"><th>档 ${s+1}</th>${[0,1,2,3].map(p=>{
    // Vanilla peers never publish numbered slots or saved stars.
    const v=p===2?null:score(l,s,p)
    return '<td>'+(v!=null?v+stars(v):'—')+'</td>'
  }).join('')}</tr>`).join('')
  // The map session starts after everyone has chosen a save. Model the
  // vanilla message with a score only, independent of the host's slot.
  const vanillaScore=l.n<18 ? 720+(l.pack*113+l.n*347)%1250 : null
  const current=atlas?'':`<tr class="session-scores"><th>当前</th>${[
    score(l,mapSlot,0),score(l,1,1),vanillaScore,score(l,2,3)
  ].map(v=>'<td>'+(v??'—')+'</td>').join('')}</tr>`
  return `<div class="line"><strong>${packs[l.pack]} ${l.name}</strong>${btn('pin',pins.has(l.id)?'♥ 已收藏':'♡ 收藏',role)}</div>
  <div class="line">玩家最高分<small>3P 未装 Mod</small></div>
  <table><tr><th>存档</th><th>1P</th><th>2P</th><th>3P</th><th>4P</th></tr>${rows}${current}</table>
  <small>${atlas?'3P 尚未选档，选档后仅共享当前存档分数。':'「当前」为各自选用的存档。3P 仅共享这一行的分数。'}</small>
  <small>卡片显示 ${role+1}P 的存档 ${slot+1} 成绩<br>锁定状态以房主存档为准</small>
  ${btn('enter',role?'跟随房主选关':atlas?'选择存档 ›':unlocked(l)?'进入厨房 ›':'当前存档未解锁',role||(!atlas&&!unlocked(l)),'primary')}`
}
function wall() {
  list=levels.filter(l=>currentPack()?l.pack===currentPack():pins.has(l.id))
  if(!list.includes(selected)) selected=list[0]
  $('tabs').innerHTML=atlas?packs.map((p,i)=>btn('pack'+i,p,role,i===pack?'on':'')).join(''):
    '<b>'+packs[sessionPack]+'　·　世界地图</b><small>当前存档已载入</small>'
  $('wall').innerHTML=list.map(l=>{
    const v=score(l,slot,role)
    return btn('pick'+l.id,kitchen(l)+
      (pins.has(l.id)?'<span class="pin">♥</span>':'')+
      (!unlocked(l)?'<span class="lock">档 '+(slot+1)+' 未解锁</span>':'')+
      `<div class="meta"><b>${l.name}</b>${v?stars(v):'—'}</div>`,role,
      'card'+(selected===l?' current':'')+(unlocked(l)?'':' locked'))
  }).join('')||'<div class="empty">还没有收藏的厨房</div>'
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
    '<span><kbd>↑ ↓ ← →</kbd>移动</span>'+hot('enter','Enter',atlas?'选择存档':'进入')+
    hot('pin','F','收藏')+hot('mode','M',modes[mode]+'模式')+
    (atlas?hot('slot','S','切换预览存档'):hot('map','Esc','返回地图'))
}
function scene() {
  const l=selected
  if(page==='play') return kitchen(l)+'<h2>'+packs[l.pack]+' '+l.name+' · '+modes[mode]+'模式</h2>'+
    '<p>已进入厨房 · 全员视角一致</p>'+btn('finish','模拟结算并返回',role,'primary')
  if(page==='save') return '<h2>选择存档 · '+packs[l.pack]+' '+l.name+'</h2>'+
    '<p>模拟原版选档。房主确认后，队友各自选档并准备就绪的过程自动完成。</p>'+
    [0,1,2].map(s=>btn('save'+s,'存档 '+(s+1)+'　'+(unlocked(l,s)?score(l,s,0)+' 分':'未解锁'),role||!unlocked(l,s),unlocked(l,s)?'primary':'')).join('　')+
    '<p>'+btn('back','取消',role)+'</p>'
  if(atlas) return '<h2>原版大厅</h2><p>房主正在浏览图鉴。未安装 Mod 的玩家看不到选关界面。</p>'
  return `<svg class="map" viewBox="0 0 600 240"><rect width="600" height="240" fill="#57bcd8" rx="18"/>
  <path d="M49 116Q40 12 165 32T365 40Q568-8 548 127Q565 221 410 206T189 210Q28 224 49 116" fill="#92c66a" stroke="#ffdc9a" stroke-width="12"/>
  <path d="M90 147Q175 36 275 132T496 78" fill="none" stroke="#ffefbd" stroke-width="24"/>
  ${[[108,128],[216,94],[334,158],[470,110]].map(([x,y],i)=>`<circle cx="${x}" cy="${y}" r="24" fill="#2576a0" stroke="white" stroke-width="4"/><text x="${x}" y="${y+6}" fill="white" text-anchor="middle" font-size="18">1-${i+1}</text>`).join('')}</svg>
  <h2>${packs[sessionPack]} · 世界地图</h2><p>${role?'未安装 Mod 时停留在原版地图，等待房主进入厨房。':'已载入存档 '+(slot+1)+'，可以连续选关。'}</p>${role?'':btn('back','打开快速选关','', 'primary')}`
}
function render() {
  Array.from($('roles').children).forEach((b,i)=>b.classList.toggle('on',role===i))
  $('hint').textContent=['选择厨房后可切换队友视角','跟随房主 · 只读','原版界面示意'][role]
  const show=page==='wall'&&role!==2
  $('heading').textContent=show?(atlas?'关卡图鉴':'快速选关'):page==='play'?'厨房体验':page==='save'?'原版选档':atlas?'联机大厅':'世界地图'
  $('switch').hidden=!!role||!['wall','map'].includes(page)
  $('switch').textContent=atlas?'体验地图选关 ›':'查看全局图鉴 ›'
  $('session').textContent=page==='save'||(atlas&&role===2)?'联机模拟':'存档 '+(slot+1)+' · '+modes[mode]
  $('browser').hidden=!show
  $('scene').hidden=show
  if(show) wall()
  else {
    $('scene').innerHTML=scene()
    $('controls').innerHTML=role?'切回 1P 继续体验房主操作。':page==='play'?hot('finish','Enter','模拟结算'):hot('back','Esc',page==='map'?'打开卡片墙':'返回')
  }
  $('status').textContent='离线交互原型　·　厨房示意图与模拟成绩　·　不连接游戏或真实房间'
}
let mapSlot=0
function act(key) {
  if(role) return
  if(page==='play') {
    if(!['enter','finish'].includes(key)) return
    const l=selected
    if(!mode) results.set(l.id+'-'+slot,score(l,slot,0)+50)
    page='wall'
  } else if(page==='save') {
    if(key==='back') page='wall'
    else if(/^save[012]$/.test(key)&&unlocked(selected,+key[4])) {
      slot=mapSlot=+key[4]
      sessionPack=selected.pack
      atlas=false
      page='play'
    } else return
  } else if(key==='switch') {
    atlas=!atlas
    if(atlas) pack=sessionPack
    else slot=mapSlot
    page='wall'
  } else if(page==='map') {
    if(key==='back'||key==='enter') page='wall'
    else return
  } else if(key==='back'||key==='map') {
    if(atlas) return
    page='map'
  } else if(key.startsWith('pack')&&atlas) pack=+key[4]
  else if(key==='slot'&&atlas) slot=(slot+1)%3
  else if(key==='mode') mode=(mode+1)%3
  else if(!selected) return
  else if(key==='pin') {
    if(pins.has(selected.id)) pins.delete(selected.id)
    else pins.add(selected.id)
  } else if(key.startsWith('pick')) {
    const target=list.find(l=>l.id===key.slice(4))
    if(target===selected) return act('enter')
    selected=target
  } else if(key==='enter') {
    if(atlas) page='save'
    else if(unlocked(selected)) page='play'
    else return
  } else if(key.startsWith('Arrow')) {
    const cols=getComputedStyle($('wall')).gridTemplateColumns.split(' ').length
    const delta={ArrowLeft:-1,ArrowRight:1,ArrowUp:-cols,ArrowDown:cols}[key]
    selected=list[list.indexOf(selected)+delta]||selected
  } else return
  render()
}
$('roles').onclick=e=>{
  const i=Array.from($('roles').children).indexOf(e.target)
  if(i>=0) {role=i;e.target.blur();render()}
}
$('switch').onclick=()=>{$('switch').blur();act('switch')}
document.addEventListener('click',e=>{
  const b=e.target.closest('[data-do]')
  if(b&&!b.disabled) act(b.dataset.do)
})
document.addEventListener('keydown',e=>{
  if(e.ctrlKey||e.altKey||e.metaKey||role) return
  if(e.key==='Enter'&&document.activeElement.matches('button:focus-visible')) return
  const key={Enter:'enter',Escape:'back',f:'pin',m:'mode',s:'slot'}[e.key]||e.key
  if(key.startsWith('Arrow')||key!==e.key) {
    e.preventDefault()
    act(key)
  }
})
render()
