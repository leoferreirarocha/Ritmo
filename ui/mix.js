'use strict';

// Counts are the fixed output. Weights survive rounding, mode changes and reselecting a language.
const mixKeys=['counts','order','weights','fixedTotal','time','randomTime','start','end','randomCount','minimum','maximum'];
let lastDraft='', alternate=null, splitVersion=0, splitWork=Promise.resolve();
const mixOf=p=>Object.fromEntries(mixKeys.map(k=>[k,p[k]]));
const fingerprint=obj=>JSON.stringify(obj,(_,v)=>v && typeof v==='object' && !Array.isArray(v)?
  Object.fromEntries(Object.keys(v).sort().map(k=>[k,v[k]])):v);

function restoreMix(draft){
  alternate=null;
  if(draft && fingerprint(mixOf(plan))!==fingerprint(mixOf(draft))){
    alternate=structuredClone(mixOf(plan));
    Object.assign(plan,mixOf(draft));
  }
  lastDraft=fingerprint(mixOf(plan));
}
function rememberMix(){
  if(!plan || !saved || !plan.path)return;
  const base=JSON.parse(saved);
  if(base.path!==plan.path || base.branch!==plan.branch)return;
  const current=fingerprint(mixOf(plan));
  if(current===lastDraft) return;
  lastDraft=current;
  alternate=current!==fingerprint(mixOf(base))?mixOf(base):null;
  call('draft',{plan}).catch(e=>{lastDraft='';errorView(e);});
}
function swapMix(){
  if(!alternate)return;
  ++splitVersion;
  editingWeights=false;
  const copy=structuredClone(mixOf(plan));
  Object.assign(plan,alternate);
  alternate=copy;
  // Looking at the saved version must not overwrite the draft.
  lastDraft=fingerprint(mixOf(plan));
  render();
}
function badgeHTML(){
  const draft=different();
  const badge=draft?['draft',t('Draft','Rascunho')]:plan.daily&&active?['on',t('Active','Ativa')]:['',t('Paused','Pausada')];
  const label=draft?t('View saved routine','Ver rotina salva'):t('Resume draft','Retomar rascunho');
  const choice=alternate && fingerprint(alternate)!==fingerprint(mixOf(plan)) &&
    (!draft || fingerprint(alternate)===fingerprint(mixOf(JSON.parse(saved))));
  if(!choice)return `<span class="badge ${badge[0]}"><b></b>${badge[1]}</span>`;
  return `<button class="badge ${badge[0]}" data-act="swapMix" title="${label}" aria-label="${label}"><b></b>${badge[1]} ${icon('swap',12)}</button>`;
}

let editingWeights=false;
const showingWeights=()=>plan.randomCount||editingWeights;
function languageHeading(){
  const count=plan.order.length;
  if(plan.randomCount)return `${t('Languages','Linguagens')} <span class="count">${count}</span>`;
  const label=editingWeights?t('View commit counts','Ver quantidades'):t('Edit language weights','Editar pesos das linguagens');
  return `${editingWeights?t('Weights','Pesos'):t('Languages','Linguagens')} <button class="count" data-act="weights" title="${label}" aria-label="${label}" aria-pressed="${editingWeights}">${count}</button>`;
}
function rowValue(id){
  return showingWeights()?plan.weights[id]:plan.counts[id];
}
function showCounts(){
  document.querySelectorAll('[data-lang]').forEach(row=>{
    const i=row.querySelector('input');
    if(i!==document.activeElement)i.value=rowValue(row.dataset.lang);
  });
}
function redistribute(){
  const version=++splitVersion;
  if(plan.fixedTotal==null || !plan.order.length) return;
  plan.fixedTotal=Math.min(plan.fixedTotal,999*plan.order.length);
  splitWork=call('split',{plan}).then(counts=>{
    if(version!==splitVersion)return;
    plan.counts=counts;
    showCounts();
    dirty();
  }).catch(errorView);
}
function updateSelection(selected){
  const order=[...new Set([...plan.order,...catalog.map(l=>l.id)])].filter(id=>selected.has(id));
  const counts={};
  for(const id of order){
    plan.weights[id]??=plan.counts[id]||1;
    counts[id]=plan.counts[id]??plan.weights[id];
  }
  plan.counts=counts;
  plan.order=order;
  if(!order.length) plan.fixedTotal=null;
  if(order.length && !Object.values(counts).some(Boolean)) counts[order[0]]=1;
  redistribute();
  render();
}

function numberField(key,value,label) {
  const display=format(value);
  return `<span class="volumeNumber"><span aria-hidden="true">${display}</span><input class="inlineNumber" data-number="${key}" aria-label="${label}" title="${label}" type="text" inputmode="numeric" autocomplete="off" spellcheck="false" maxlength="6" value="${display}"></span>`;
}
function resizeNumber(i) {
  i.previousElementSibling.textContent=i.value||'0';
  const metric=i.closest('.metric'),n=metric.querySelector('strong').textContent.length;
  metric.classList.toggle('mid',n>4&&n<=8);
  metric.classList.toggle('long',n>8);
}
function previewTotal(i){
  const n=Number(i.value);
  if(i.dataset.number!=='fixedTotal'||!Number.isInteger(n)||n<1||n>999*plan.order.length)return;
  plan.fixedTotal=n;
  $('#perweek').textContent=format(n*7)+t(' per week',' por semana');
  $('#unit').textContent=n===1?'commit':'commits';
  redistribute();
  dirty();
}
function beginNumber(i){
  if(!plan.order.length){i.blur();toast(t('Add a language first.','Adicione uma linguagem primeiro.'),true);return;}
  i.original={counts:{...plan.counts},fixedTotal:plan.fixedTotal};
  i.value=String(i.dataset.number==='fixedTotal'?total():plan[i.dataset.number]);
  resizeNumber(i);
  i.select();
}
function finishNumber(i,abort=false) {
  if(!i.original)return;
  const key=i.dataset.number, n=Number(i.value);
  const lower=key==='maximum'?plan.minimum:1;
  const upper=key==='minimum'?plan.maximum:key==='maximum'?19980:999*plan.order.length;
  const invalid=!Number.isInteger(n)||n<lower||n>upper;
  if(abort || invalid){
    ++splitVersion;
    Object.assign(plan,i.original);
    showCounts();
    if(!abort)toast(t('Choose a value between ','Escolha um valor entre ')+format(lower)+t(' and ',' e ')+format(upper)+'.',true);
  } else if(key==='fixedTotal'){
    if(n!==total())previewTotal(i);
  } else plan[key]=n;
  i.original=null;
  i.value=format(key==='fixedTotal'?total():plan[key]);
  resizeNumber(i);
  if(key==='fixedTotal'){
    $('#perweek').textContent=format(total()*7)+t(' per week',' por semana');
    $('#unit').textContent=total()===1?'commit':'commits';
  }
  dirty();
}
main.addEventListener('focusin',e=>{if(e.target.matches('.inlineNumber'))beginNumber(e.target);});
main.addEventListener('focusout',e=>{if(e.target.matches('.inlineNumber'))finishNumber(e.target);});
main.addEventListener('click',e=>{if(e.target.matches('.inlineNumber'))e.target.select();});
main.addEventListener('input',e=>{
  const i=e.target;
  if(!i.matches('.inlineNumber'))return;
  i.value=i.value.replace(/\D/g,'').slice(0,5);
  resizeNumber(i);previewTotal(i);
});
main.addEventListener('keydown',e=>{
  const i=e.target;
  if(i.matches('.inlineNumber') && ['Enter','Escape'].includes(e.key)){
    e.preventDefault();
    finishNumber(i,e.key==='Escape');i.blur();
  }
});

// Keep pointer capture on the stable list while its children move.
let dragging=null;
function reordered(list) {
  const order=Array.from(list.querySelectorAll('[data-lang]'),el=>el.dataset.lang);
  if(order.join()===plan.order.join())return;
  plan.order=order;
  redistribute();
  dirty();
}
function dragFrame() {
  if(!dragging?.started)return;
  const d=dragging, edge=54;
  const speed=d.y<edge?-Math.min(17,Math.ceil((edge-d.y)/3)):
    d.y>innerHeight-edge?Math.min(17,Math.ceil((d.y-innerHeight+edge)/3)):0;
  if(speed)window.scrollBy(0,speed);
  const center=d.y-d.offset+d.row.offsetHeight/2;
  const before=Array.from(d.list.querySelectorAll('[data-lang]')).find(other=>{
    if(other===d.row)return false;
    const r=other.getBoundingClientRect();
    return r.top+r.height/2>center;
  })||null;
  if(before!==d.row.nextElementSibling)d.list.insertBefore(d.row,before);
  d.row.style.transform='';
  d.row.style.transform='translateY('+(d.y-d.offset-d.row.getBoundingClientRect().top)+'px)';
  d.frame=requestAnimationFrame(dragFrame);
}
function finishDrag(cancel=false){
  const d=dragging;
  if(!d)return;
  dragging=null;
  cancelAnimationFrame(d.frame);
  if(d.list.hasPointerCapture(d.pointer))d.list.releasePointerCapture(d.pointer);
  d.row.classList.remove('moving');
  d.row.style.transform='';
  if(!d.started)return;
  if(cancel)d.list.insertBefore(d.row,d.next);
  else reordered(d.list);
}
main.addEventListener('pointerdown',e=>{
  const row=e.target.closest('[data-lang]');
  if(!row||e.button!==0||!e.isPrimary||dragging||busy||e.target.closest('input,button,.counter'))return;
  const list=row.closest('.languages');
  if(document.activeElement instanceof HTMLInputElement) document.activeElement.blur();
  e.preventDefault();
  list.setPointerCapture(e.pointerId);
  dragging={list,row,pointer:e.pointerId,y:e.clientY,start:e.clientY,
    offset:e.clientY-row.getBoundingClientRect().top,next:row.nextElementSibling};
});
main.addEventListener('pointermove',e=>{
  const d=dragging;
  if(!d || d.pointer!==e.pointerId)return;
  d.y=e.clientY;
  if(!d.started && Math.abs(d.y-d.start)>=4){
    d.started=true;
    d.row.classList.add('moving');
    dragFrame();
  }
});
main.addEventListener('pointerup',e=>{
  if(dragging?.pointer!==e.pointerId)return;
  if(dragging.started){
    dragging.y=e.clientY;
    cancelAnimationFrame(dragging.frame);dragFrame();
  }
  finishDrag();
});
for(const name of ['lostpointercapture','pointercancel'])main.addEventListener(name,e=>{
  if(dragging?.pointer===e.pointerId)finishDrag(true);
});
window.addEventListener('blur',()=>finishDrag(true));
document.addEventListener('keydown',e=>{
  if(e.key==='Escape'&&dragging)finishDrag(true);
  const row=e.target.closest('[data-lang]');
  if(!row||!e.altKey||!['ArrowUp','ArrowDown'].includes(e.key))return;
  e.preventDefault();
  const up=e.key==='ArrowUp', other=up?row.previousElementSibling:row.nextElementSibling;
  if(!other?.matches('[data-lang]'))return;
  const list=row.parentElement;
  list.insertBefore(row,up?other:other.nextElementSibling);
  reordered(list);
  row.focus();
  row.scrollIntoView({block:'nearest'});
});
