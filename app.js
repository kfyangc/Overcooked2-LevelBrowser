const $ = id => document.getElementById(id)
const modes = ['正常','练习','生存']
const packs = ['收藏','本体','节日大餐','海岛度假','野营篝火','饥饿部落','狂欢节']
const pinIcon = name => `<svg aria-hidden="true"><use href="#${name}"/></svg>`
const levels = []
// Sample catalog. The last two packs demonstrate new saves and missing DLC.
for (let pack=1; pack<packs.length; pack++) {
  const size = pack === 1 ? 6 : 4
  const count = pack === 1 ? 36 : 12
  for (let n=0; n<count+2; n++) {
    levels.push({pack,n,id:pack+'-'+n,name:n<count ?
      Math.floor(n/size)+1+'-'+(n%size+1) : '凯文 '+(n-count+1),
      slots:[0,1,2].map(i=>pack===6 ? '未拥有' : pack===5 ?
        (n===0?'新建存档':'未解锁') : n<[10,6,3][i] ? '可进入':'未解锁')})
  }
}
let pins = new Set()
try { pins = new Set(JSON.parse(localStorage.getItem('levelPins') || '[]')) } catch {}
let pack=1, cursor=1, area='levels', index=0, mode=0, list=[], modalIndex=0
const popup=$('popup')
const locked = level => level.slots.every(s=>s==='未解锁'||s==='未拥有')
function rebuild() {
  list=levels.filter(l=>pack ? l.pack===pack : pins.has(l.id))
  list.sort((a,b)=>Number(pins.has(b.id))-Number(pins.has(a.id)))
  index=Math.max(0,Math.min(index,list.length-1))
}
function toggle(level) {
  if(!level) return
  const current=list[index]
  if(pins.has(level.id)) pins.delete(level.id)
  else pins.add(level.id)
  try { localStorage.setItem('levelPins',JSON.stringify([...pins])) } catch {}
  rebuild()
  if(list.includes(current)) index=list.indexOf(current)
  render()
}
function preview(l) {
  // Original schematic kitchens for testing the preview panel.
  const floor=['#b89470','#9cccca','#d4b28f','#92b79e','#b49bb6','#ca9462'][l.pack-1]
  let tiles=''
  for(let y=0;y<8;y++) for(let x=0;x<15;x++){
    const counter=!x||x===14||!y||y===7||(y===3+l.n%2&&x>2&&x<12&&x!==5+l.n%5)
    tiles+=`<rect x="${x*20}" y="${y*20}" width="20" height="20" fill="${counter?'#5f4941':floor}"/>`
    if(counter) tiles+=`<rect x="${x*20+1}" y="${y*20+1}" width="18" height="15" rx="2" fill="${(x+y+l.n)%4?'#ded5bf':'#45515a'}"/>`
    if(counter&&(x+3*y+l.n)%5===0) tiles+=`<circle cx="${x*20+10}" cy="${y*20+8}" r="6" fill="#ef6142"/>`
  }
  return `<svg viewBox="0 0 300 160"><g stroke="#594d46" stroke-width=".7">${tiles}</g></svg>`
}
const results=new Map()
function updateScroll(){
  const el=$('levels')
  const total=el.scrollHeight
  $('thumb').style.height=100*el.clientHeight/total+'%'
  $('thumb').style.top=100*el.scrollTop/total+'%'
  $('track').hidden=total<=el.clientHeight
}
$('levels').onscroll=updateScroll
window.addEventListener('resize',updateScroll)
function scrollTrack(e){
  const rect=$('track').getBoundingClientRect()
  const el=$('levels')
  el.scrollTop=(e.clientY-rect.top)/rect.height*el.scrollHeight-el.clientHeight/2
}
$('track').onpointerdown=e=>{
  $('track').setPointerCapture(e.pointerId)
  scrollTrack(e)
}
$('track').onpointermove=e=>{
  if($('track').hasPointerCapture(e.pointerId)) scrollTrack(e)
}
function details(l){
  $('picture').innerHTML=l?preview(l):''
  if(l===levels[0]){
    const image=new Image()
    image.onload=()=>{
      if(list[index]===l) $('picture').innerHTML='<div style="width:100%;height:100%;background:url(../example.png) 95.88% 35.26% / 685.6% 637.1%"></div>'
    }
    image.src='../example.png'
  }
  $('scores').innerHTML=[0,1,2].map(i=>{
    const score=l && l.slots[i]==='可进入' ? [1936,3592,3356][i]+l.n*32+(l.pack-1)*78 : 0
    const cells=[0,0,1,2].map(p=>{
      if(!score||p===2) return '<td>—</td>'
      const bonus=p?0:results.get(l.id+':'+i)||0
      const stars=Math.min(4,4-(l.n+i+p)%4+bonus)
      return `<td>${score-p*176+bonus*50}<span>${'★'.repeat(stars)+'☆'.repeat(4-stars)}</span></td>`
    })
    return '<tr><th>存档 '+(i+1)+'</th>'+cells.join('')+'</tr>'
  }).join('')
  $('note').textContent=!l?'':l.pack===6?'未拥有此内容包':locked(l)?'此关卡尚未解锁':'同机玩家共用存档'
}
function render(){
  $('groups').innerHTML=packs.map((name,i)=>`<button class="${i===pack?'chosen ':''}${area==='groups'&&i===cursor?'active':''}">${name}</button>`).join('')
  $('levels').innerHTML=list.map((l,i)=>{
    const pinned=pins.has(l.id)
    return `<div class="row ${locked(l)?'muted':''} ${pinned?'pinned':''} ${index===i?(area==='levels'?'active':'chosen'):''}">
      <button>${pack?'':packs[l.pack]+'　'}${l.name}${locked(l)?pinIcon('lock'):''}</button>
      <button aria-label="${pinned?'取消置顶':'置顶'} ${l.name}" aria-pressed="${pinned}">${pinIcon('pin')}</button></div>`
  }).join('')||'<div class="empty">点击关卡旁的图钉即可收藏</div>'
  const l=list[index]
  $('mode').textContent='模式：'+modes[mode]
  $('favorite').lastChild.textContent=pins.has(l?.id)?'取消置顶':'置顶'
  $('levels').children[index]?.scrollIntoView({block:'nearest'})
  updateScroll()
  details(l)
}
function selectGroup(i){
  cursor=pack=i
  area='levels'
  index=0
  rebuild()
  render()
}
function openBrowser(){
  $('browser').hidden=false
  $('menu').hidden=true
  $('title').textContent='官方关卡'
  mode=0
  selectGroup(1)
  index=list.indexOf(levels[0])
  render()
}
$('groups').onclick=e=>{
  const i=[...$('groups').children].indexOf(e.target)
  if(i>=0) selectGroup(i)
}
$('levels').onclick=e=>{
  const row=e.target.closest('.row')
  if(!row) return
  const i=[...$('levels').children].indexOf(row)
  if(row.lastElementChild.contains(e.target)) return toggle(list[i])
  const again=index===i&&area==='levels'
  index=i
  area='levels'
  render()
  if(again) accept()
}
function dialog(title,options){
  $('heading').textContent=title
  const box=$('choices')
  box.replaceChildren()
  for(const [label,action] of [...options,['返回',()=>{}]]){
    const btn=document.createElement('button')
    btn.textContent=label
    btn.disabled=!action
    btn.onclick=()=>{popup.close();action()}
    box.append(btn)
  }
  modalIndex=0
  popup.showModal()
  moveModal(0)
}
function moveModal(diff){
  const items=[...popup.querySelectorAll('button:enabled')]
  modalIndex=(modalIndex+diff+items.length)%items.length
  items.forEach((el,i)=>el.classList.toggle('active',i===modalIndex))
  items[modalIndex].focus()
}
function accept(){
  if(popup.open) return popup.querySelector('.active').click()
  if($('browser').hidden) return openBrowser()
  if(area==='groups') return selectGroup(cursor)
  const l=list[index]
  if(!l) return
  if(locked(l)) return dialog($('note').textContent,[])
  dialog(l.name+' · 选择存档',l.slots.map((state,i)=>[
    '存档 '+(i+1)+'　'+state, ['可进入','新建存档'].includes(state)?()=>{
      dialog(packs[l.pack]+' '+l.name+' · '+modes[mode]+' · 存档 '+(i+1),[
        ['模拟结算并返回列表',()=>{
          l.slots[i]='可进入'
          const key=l.id+':'+i
          if(mode===0) results.set(key,(results.get(key)||0)+1)
          render()
        }]
      ])
    }:null
  ]))
}
function back(){
  if(popup.open) return popup.close()
  if($('browser').hidden) return
  if(area==='levels'){area='groups';cursor=pack;render();return}
  $('browser').hidden=true
  $('menu').hidden=false
  $('title').textContent='主菜单'
}
function command(key){
  if(key==='Escape') return back()
  if(key==='Enter') return accept()
  const diff=key==='ArrowUp'?-1:key==='ArrowDown'?1:0
  if(popup.open) return moveModal(diff)
  if($('browser').hidden) return
  if(key==='f'&&area==='levels') return toggle(list[index])
  if(key==='m') mode=(mode+1)%modes.length
  if(key==='ArrowLeft'){area='groups';cursor=pack}
  if(key==='ArrowRight'){area='levels';cursor=pack}
  if(area==='groups') cursor=Math.max(0,Math.min(packs.length-1,cursor+diff))
  else index=Math.max(0,Math.min(list.length-1,index+diff))
  render()
}
for(const [id,key] of Object.entries({accept:'Enter',open:'Enter',back:'Escape',favorite:'f',mode:'m',switchMode:'m'}))
  $(id).onclick=()=>command(key)
document.addEventListener('keydown',e=>{
  if(e.ctrlKey||e.altKey||e.metaKey)return
  const key=e.key.length===1?e.key.toLowerCase():e.key
  if(!['Enter','Escape','ArrowLeft','ArrowRight','ArrowUp','ArrowDown','f','m'].includes(key))return
  e.preventDefault()
  if(!e.repeat||key.startsWith('Arrow'))command(key)
})
let previous=[]
function poll(){
  const pad=navigator.getGamepads?.()[0]
  if(pad){
    const keys=['Enter','Escape','f','m','ArrowUp','ArrowDown','ArrowLeft','ArrowRight']
    const now=[0,1,2,3,12,13,14,15].map(i=>pad.buttons[i]?.pressed)
    now[4] ||= pad.axes[1]<-.6
    now[5] ||= pad.axes[1]>.6
    now[6] ||= pad.axes[0]<-.6
    now[7] ||= pad.axes[0]>.6
    now.forEach((on,i)=>{if(on&&!previous[i])command(keys[i])})
    previous=now
  }
  requestAnimationFrame(poll)
}
openBrowser()
poll()
