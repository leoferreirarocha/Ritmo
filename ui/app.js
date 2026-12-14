'use strict';
const $ = s => document.querySelector(s);
const main = $('#main'), modal = $('#modal');
const bridge = window.chrome?.webview;
const escapeText = s => String(s ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));

let preferences={language:'en',theme:'light',notify:false};
const t=(en,pt)=>preferences.language==='pt-BR'?pt:en;
const locale=()=>t('en-US','pt-BR');
function chromeLabels(){
  document.documentElement.lang=preferences.language;
  document.documentElement.dataset.theme=preferences.theme;
  const labels={routine:t('Routine','Rotina'),history:t('History','Histórico'),settings:t('Settings','Configurações')};
  document.querySelectorAll('nav [data-page]').forEach(b=>b.lastChild.textContent=labels[b.dataset.page]);
  $('nav').setAttribute('aria-label',t('Main','Principal'));
  $('#mode').textContent=plan.push?'GitHub':t('Local mode','Modo local');
  $('#lang').value=preferences.language;
  $('#lang').setAttribute('aria-label',t('Language','Idioma'));
  const dark=preferences.theme==='dark';
  const theme=$('[data-act=theme]');
  theme.innerHTML=icon(dark?'sun':'moon',19);
  for(const [button,label] of [[theme,dark?t('Light mode','Modo claro'):t('Dark mode','Modo escuro')],[$('[data-act=help]'),t('Help','Ajuda')]]){
    button.title=label;
    button.setAttribute('aria-label',label);
  }
}
async function prefer(patch){
  preferences=await call('preferences',{preferences:{...preferences,...patch}});
  render();
}
const switcher=(key,enabled,label)=>`<button class="toggle" role="switch" aria-label="${label}" aria-checked="${enabled}" data-act="${key}"></button>`;
const alertRow=()=>`<div class="line between"><h3 class="line">${icon('bell',19)}${t('Success notifications','Avisos de sucesso')}</h3>${switcher('notify',preferences.notify,t('Windows notifications','Notificações do Windows'))}</div>`;

const format = n => n.toLocaleString(locale());
const basename = path => path.split(/[\\/]/).pop();
const logo = l => `<img src="icons/${l.id}.svg" alt="" width="30" height="30">`;
let page='routine', saved, plan, project, catalog, git, active, issue, timer, running=false, seq=0;
const pending = new Map();
bridge?.addEventListener('message', ({data}) => {
  if ('progress' in data) {
    if ($('#progress')) $('#progress').textContent = format(data.progress) + t(' commits created',' commits criados');
    return;
  }
  const task = pending.get(data.id);
  if (!task) return;
  pending.delete(data.id);
  if (data.error) task.reject(new Error(data.error));
  else task.resolve(data.result);
});
function call(op, args={}) {
  return new Promise((resolve,reject) => {
    const id=++seq;
    if(!bridge) return reject(new Error(t('Open Ritmo.exe to use the app.','Abra Ritmo.exe para usar o aplicativo.')));
    pending.set(id,{resolve,reject});
    bridge.postMessage({id,op,...args});
  });
}
async function start(){
  const initial=await call('start');
  ({project,catalog,git,active,issue,preferences}=initial);
  plan=initial.plan;
  saved=JSON.stringify(plan);
  restoreMix(initial.draft);
  render();
}
function toast(text,error=false){
  clearTimeout(timer);
  const el=$('#toast');
  el.innerHTML=icon(error?'alert':'check') + escapeText(text);
  el.className=error?'error':'';
  el.hidden=false;
  timer=setTimeout(()=>el.hidden=true,error?5600:3000);
}
function dialog(title,body,actions,wide=false) {
  modal.className=wide?'wide':'';
  modal.innerHTML=`<div class="dialogTop"><h2 id="dialogTitle">${title}</h2>
    ${running?'':`<button class="icon" data-act="close" aria-label="${t('Close','Fechar')}">${icon('x',21)}</button>`}</div>
    <div class="body">${body}<div class="warning" id="modalError" hidden></div></div>
    ${actions?`<div class="dialogActions">${actions}</div>`:''}`;
  if(!modal.open) modal.showModal();
}
function errorView(e){
  const msg=e.message || t('Something went wrong. Please try again.','Ocorreu um erro. Tente novamente.');
  if (modal.open && $('#modalError')) {
    $('#modalError').textContent=msg; $('#modalError').hidden=false;
  } else toast(msg,true);
}
const button=(what,label,picture='',cls='')=>`<button data-act="${what}" class="btn ${cls}">${picture?icon(picture,17):''}${label}</button>`;
const save=()=>button('save',t('Save routine','Salvar rotina'),'save','primary');
const cancel=()=>button('close',t('Cancel','Cancelar'));
const toggle=(id,label)=>`<button class="toggle" role="switch" aria-label="${label}" aria-checked="${plan[id]}" data-act="${id}"></button>`;
const branch=()=>`<span class="branch">${icon('branch',14)}${escapeText(plan.branch)}</span>`;
const total=()=>plan.fixedTotal??Object.values(plan.counts).reduce((a,b)=>a+b,0);
const different=()=>fingerprint(JSON.parse(saved))!==fingerprint(plan);
function heading(title,sub,actions,badge=''){
  return `<section class="heading"><div><div class="line"><h1>${title}</h1>${badge}</div><p>${sub}</p></div><div class="actions">${actions}</div></section>`;
}
function projectBox(){
  const linked=!!plan.path;
  return `<section class="card project">
    <div class="folder">${icon('folder',24)}</div>
    <div class="projectText"><div class="line"><h3>${linked?escapeText(basename(plan.path)):t('Link a project','Vincule um projeto')}</h3>${linked?branch():''}</div>
    <p title="${escapeText(plan.path)}">${linked?escapeText(plan.path):t('Choose a Git repository or start a new project in an empty folder.','Escolha um repositório Git ou crie um projeto em uma pasta vazia.')}</p></div>
    ${button('link',linked?t('Switch project','Trocar projeto'):t('Choose folder','Escolher pasta'),linked?'swap':'folder',linked?'small':'small tinted')}
    </section>`;
}
function volumeArt() {
  // A deterministic mosaic, decorative rather than a chart of past activity.
  let grid='';
  const colors=['#ffffff13','#ffffff27','#ffffff42','#ffffff68','#ffffffA3','#ffffffEC'];
  for(let x=0;x<20;x++) for(let y=0;y<12;y++){
    const random=Math.abs(Math.sin(x*21.432+y*94.53)*1039)%1;
    const height=[0,1,1,2,3,4,5,5,4,4,5,7,7,9,8,7,7,9,10,11][x];
    const depth=height+y-12;
    if (depth < -3 && random < 0.45) continue;
    const level=Math.max(0,Math.min(5, Math.floor(random*3.5+Math.max(-3,Math.min(1.9,depth*.8)))));
    grid+=`<rect x="${x*15}" y="${y*15}" width="11.4" height="11.4" rx="2.4" fill="${colors[level]}"/>`;
  }
  return `<svg class="mosaic" aria-hidden="true" viewBox="0 0 300 180">${grid}</svg>`;
}
const mosaic=volumeArt();

function volume() {
  const sum=total(), random=plan.randomCount;
  const controls=random?numberField('minimum',plan.minimum,t('Edit daily minimum','Editar mínimo diário'))+'–'+numberField('maximum',plan.maximum,t('Edit daily maximum','Editar máximo diário')):
    numberField('fixedTotal',sum,t('Edit daily total','Editar total diário'));
  const number=random?format(plan.minimum)+'–'+format(plan.maximum):format(sum);
  return `${mosaic}<div class="volumeContent">
    <div class="line between"><div class="eyebrow">${icon('commit',19)} ${t('Daily volume','Volume diário')}</div>
    ${button('ranges',t('Randomize','Sortear'),'shuffle','small ghost')}</div>
    <div class="metric ${number.length>8?'long':number.length>4?'mid':''}"><strong>${controls}</strong><span id="unit">${!random&&sum===1?'commit':'commits'}</span></div>
    <div class="perweek" id="perweek">${random?t('One daily draw, split by weight','Um sorteio por dia, dividido por peso'):format(sum*7)+t(' per week',' por semana')}</div></div>`;
}
function row(l) {
  const id=l.id;
  const hint=t('Drag to reorder or use Alt + ↑ / ↓','Arraste para reordenar ou use Alt + ↑ / ↓');
  return `<div class="language" data-lang="${id}" tabindex="0" role="group" aria-label="${l.name}. ${hint}" aria-keyshortcuts="Alt+ArrowUp Alt+ArrowDown">
    <div class="dragArea" title="${hint}">${logo(l)}<span class="languageName">${l.name}</span>
    <code>.${l.file.split('.').pop()}</code></div>
    <div class="counter">
      <button aria-label="${t('Decrease ','Diminuir ')}${l.name}" data-act="dec">${icon('minus',16)}</button>
      <input type="text" inputmode="numeric" maxlength="3" aria-label="${showingWeights()?t('Weight for ','Peso de '):t('Commits for ','Commits de ')}${l.name}" value="${rowValue(id)}">
      <button aria-label="${t('Increase ','Aumentar ')}${l.name}" data-act="inc">${icon('plus',16)}</button>
    </div>
    <button class="icon remove" title="${t('Remove ','Remover ')}${l.name}" data-act="remove" aria-label="${t('Remove ','Remover ')}${l.name}">${icon('x',18)}</button></div>`;
}

function automation(){
  const today=new Date().toTimeString().slice(0,5)<(plan.randomTime?plan.start:plan.time);
  const old=JSON.parse(saved);
  const pendingTime=plan.daily!==old.daily||plan.randomTime!==old.randomTime||
    (plan.randomTime?plan.start!==old.start||plan.end!==old.end:plan.time!==old.time);
  const next=pendingTime && old.daily && active ?
    t('Saved schedule · ','Horário salvo · ')+(old.randomTime?old.start+' – '+old.end:old.time):
    pendingTime?t('Save to activate this schedule.','Salve para ativar este horário.'):plan.randomTime?t('Windows picks a time in this range each day.','O Windows sorteia um horário nessa faixa a cada dia.'):
    t('Next run ','Próxima execução ')+(today?t('today','hoje'):t('tomorrow','amanhã'))+t(' at ',' às ')+plan.time+'.';
  return `<div class="line between"><h2>${t('Schedule','Agendamento')}</h2>${toggle('daily',t('Daily schedule','Agendamento diário'))}</div>
    <div class="timing"><span>${icon('calendar',18)}${t('Every day','Todos os dias')}</span>
      ${plan.randomTime?button('ranges',plan.start+' – '+plan.end,'shuffle','small tinted'):
      `<label class="clock">${icon('clock',16)}<input aria-label="${t('Local time','Horário local')}" id="time" type="time" required value="${plan.time}"></label>`}
    </div>
    <p class="secondary" id="next">${plan.daily?next:t('Enable to run with the app closed.','Ative para executar com o app fechado.')}</p>
    <hr>
    <div class="line between"><h3 class="line">${icon('git',20)} ${t('Push to GitHub','Enviar ao GitHub')}</h3>${toggle('push',t('Push to GitHub','Enviar ao GitHub'))}</div>
    <p class="secondary">${plan.push?t('Push after each run when online.','Enviar após cada execução com conexão.'):t('Commits stay on this computer.','Os commits ficam apenas neste computador.')}</p>
    <hr>${alertRow()}`;
}
function ranges(){
  const field=(key,label,type='number')=>`<label>${label}<input id="${key}" type="${type}" value="${plan[key]}" ${type==='number'?'min="1" max="19980"':''} required></label>`;
  dialog(t('Randomize your routine','Sorteios da rotina'),`
    <section class="rangeSection">
      <div class="line between"><h3 class="line">${icon('commit',20)}${t('Daily commit count','Total de commits por dia')}</h3>
        ${switcher('randomCount',plan.randomCount,t('Random count','Quantidade aleatória'))}</div>
      <p>${t('Pick one total each day. The language values become weights.','Sorteie um total por dia. Os valores das linguagens viram pesos.')}</p>
      <fieldset id="countFields">${field('minimum',t('Minimum','Mínimo'))}${field('maximum',t('Maximum','Máximo'))}</fieldset>
    </section><hr>
    <section class="rangeSection">
      <div class="line between"><h3 class="line">${icon('clock',20)}${t('Run time','Horário da execução')}</h3>
        ${switcher('randomTime',plan.randomTime,t('Random time','Horário aleatório'))}</div>
      <p>${t('Use local time within one day. Missed windows are skipped.','Use o horário local dentro do mesmo dia. Janelas perdidas são ignoradas.')}</p>
      <fieldset id="timeFields">${field('start',t('From','De'),'time')}${field('end',t('Until','Até'),'time')}</fieldset>
    </section>
    <p class="rangeHint">${t('Apply, then save your routine. Turn on Schedule for automatic runs.','Aplique e salve a rotina. Ative o agendamento para execuções automáticas.')}</p>`,
    cancel()+button('setRanges',t('Apply','Aplicar'),'check','primary'));
  refreshRanges();
}
function refreshRanges(){
  $('#countFields').disabled=$('[data-act=randomCount]').getAttribute('aria-checked')!=='true';
  $('#timeFields').disabled=$('[data-act=randomTime]').getAttribute('aria-checked')!=='true';
  $('#modalError').hidden=true;
}
function switchRange(b){ b.setAttribute('aria-checked', b.getAttribute('aria-checked')!=='true');refreshRanges(); }
function setRanges(){
  const randomCount=!$('#countFields').disabled,randomTime=!$('#timeFields').disabled;
  const minimum=Number($('#minimum').value),maximum=Number($('#maximum').value);
  const start=$('#start').value,end=$('#end').value;
  if(randomCount && (![minimum,maximum].every(Number.isInteger)||minimum<1||maximum>19980||minimum>maximum))
    throw new Error(t('Choose whole numbers from 1 to 19,980, minimum first.','Use números inteiros de 1 a 19.980, começando pelo menor.'));
  if(randomTime && (!start||!end||start>end))
    throw new Error(t('Use two times on the same day, earlier time first.','Informe horários no mesmo dia, começando pelo mais cedo.'));
  editingWeights=false;
  Object.assign(plan,{randomCount,randomTime});
  if(randomCount)Object.assign(plan,{minimum,maximum});
  if(randomTime)Object.assign(plan,{start,end});
  modal.close();render();
}
function render(){
  document.querySelectorAll('nav button').forEach(b=>b.setAttribute('aria-current',b.dataset.page===page?'page':'false'));
  chromeLabels();
  if(page==='settings') return settings();
  if(page==='history') return historyView().catch(errorView);
  rememberMix();
  let warning=issue || (project && project.branch!==plan.branch?t('The branch changed. Link the project again.','A branch mudou. Selecione o projeto novamente.'):project && !project.clean?t('Commit or stash your changes before running.','Há alterações locais. Guarde-as antes de executar.'):plan.daily && !active && !different()?t('Save the routine again to register your Windows schedule.','Salve a rotina novamente para registrar o horário no Windows.'):'');
  main.innerHTML=heading(t('Daily routine','Rotina diária'),t('Choose languages and how many commits to create each day.','Escolha as linguagens e quantos commits gerar por dia.'),button('run',t('Run now','Executar agora'),'play')+save(),
    badgeHTML())
    +projectBox()+(warning?`<div class="warning">${escapeText(warning)}</div>`:'')+
    `<div class="layout"><section class="card languages">
      <div class="line between listTop"><h2 class="line">${languageHeading()}</h2>
      ${button('catalog',t('Add','Adicionar'),'plus','small tinted')}</div>
      ${plan.randomCount?'<div class="weights">'+t('Weights · Larger values get a bigger share of the daily total.','Pesos · Valores maiores recebem uma parte maior do total diário.')+'</div>':''}
      ${plan.order.map(id=>catalog.find(l=>l.id===id)).map(row).join('')||t('<p class="empty">Add a language to get started.</p>','<p class="empty">Adicione uma linguagem para começar.</p>')}
    </section>
    <aside><section class="volume" id="volume">${volume()}</section>
      <section class="card automation">${automation()}</section></aside></div>
    <div class="bottom"><span>${icon('shield',16)}${t('Examples stay in your project’s <code>.ritmo/</code> folder.','Os exemplos ficam na pasta <code>.ritmo/</code> do projeto.')}</span>
    <button data-page="history">${t('View history ','Ver histórico ')}${icon('arrow',15)}</button></div>`;
}
function dirty(){
  rememberMix();
  const badge=$('.heading .badge');
  if(badge)badge.outerHTML=badgeHTML();
}

function settings(){
  const push=t('Push to GitHub','Enviar ao GitHub');
  main.innerHTML=heading(t('Settings','Configurações'),t('Appearance, notifications and Git identity.','Aparência, avisos e identidade do Git.'),save())+projectBox()+`
    <section class="card prefs">
      <div class="line between"><h3 class="line">${icon('globe',18)}${t('Language','Idioma')}</h3><select id="language" aria-label="${t('Language','Idioma')}"><option value="en">English</option><option value="pt-BR">Português</option></select></div>
      <div class="line between"><h3 class="line">${icon('moon',18)}${t('Dark mode','Modo escuro')}</h3>${switcher('theme',preferences.theme==='dark',t('Dark mode','Modo escuro'))}</div>
      <div>${alertRow()}<button class="testAlert" data-act="testAlert">${t('Send a test notification','Testar notificação')}</button></div>
    </section>
    <div class="columns"><section class="card panel"><h2 class="line">${icon('user',21)}${t('Commit author','Autor dos commits')}</h2>
    <p>${t('Ritmo uses this identity for this routine only.','O Ritmo usa esses dados apenas nesta rotina.')}</p>
    <label>${t('Name','Nome')}<input id="name" placeholder="${t('Your name','Seu nome')}" maxlength="120" value="${escapeText(plan.name)}"></label>
    <label>${t('Email','E-mail')}<input id="email" type="email" placeholder="you@example.com" maxlength="254" value="${escapeText(plan.email)}"></label>
    <p>${t('You can use your GitHub private email.','Você pode usar o e-mail privado do GitHub.')}</p></section>
    <section class="card panel"><div class="line between"><h2 class="line">${icon('git',21)}${push}</h2>${toggle('push',push)}</div>
    <p>${t('Optional pushes use your Git for Windows credentials. Offline commits are saved locally.','O envio usa o login do Git para Windows. Sem internet, os commits ficam locais.')}</p>
    <label>${t('Remote repository (origin)','Repositório remoto (origin)')}<input id="origin" placeholder="https://github.com/user/project.git" value="${escapeText(plan.origin)}" ${project?.hasOrigin?'readonly':''}></label>
    <p>${!git?t('Install Git for Windows to push.','Instale o Git para Windows para publicar.'):project?.hasOrigin?(project.origin?t('Read from your local Git configuration.','Endereço lido da configuração local do Git.'):t('Unsupported origin. Check your Git configuration.','Origin incompatível. Confira a configuração do Git.')):t('If enabled, saving adds this URL as origin. Create the repository on GitHub first.','Ao ativar e salvar, o Ritmo adicionará esse origin. Crie o repositório no GitHub primeiro.')}</p>
    </section></div>
    <div class="bottom"><span>${icon('clock',16)}${t('Schedules follow the Windows clock. Appearance and notifications save immediately.','O horário segue o Windows. Aparência e avisos são salvos na hora.')}</span><button data-act="help">${t('Help','Ajuda')} ${icon('arrow',15)}</button></div>`;
  $('#language').value=preferences.language;
}
async function historyView(){
  const title=heading(t('History','Histórico'),t('The last 100 runs on this computer.','Últimas 100 execuções neste computador.'),button('refresh',t('Refresh','Atualizar'),'reload'));
  main.innerHTML=title+'<div class="empty">…</div>';
  const rows=await call('history');
  if(page!=='history')return;
  main.innerHTML=title+`<section class="card log">${!rows.length?
    `<div class="empty">${icon('history',36)}<h2>${t('No runs yet','Nenhuma execução ainda')}</h2><p>${t('Your results will appear here after the first run.','Os resultados aparecerão aqui após a primeira execução.')}</p>${button('home',t('View routine','Ver rotina'),'arrow')}</div>`:
    rows.map(r=>{
      const state=r.sync==='pending'?t('Push pending','Envio pendente'):r.error?t('Stopped','Interrompida'):r.sync==='sent'?t('Synced','Enviado'):'Local';
      const mode=r.mode==='Manual'?'Manual':t('Scheduled','Agendada');
      const when=new Date(r.at.replace(' ','T')).toLocaleString(locale(),{dateStyle:'medium',timeStyle:'short'});
      const alert=r.notification && r.notification!=='sent'?`<p>${t('Notification unavailable','Aviso indisponível')} · ${escapeText(r.notification)}</p>`:'';
      return `<article><div class="line between"><h3>${escapeText(basename(r.path||''))} <small>${when} · ${mode}</small></h3>
      <span class="badge ${r.error?'draft':'on'}">${state}</span></div>
      <p>${r.created} ${t('created','criados')} · ${r.existing} ${t('existing','já existentes')} · ${escapeText(r.branch)}</p>
      ${r.error?`<div class="warning">${escapeText(r.error)}</div>`:''}${alert}</article>`;
    }).join('')}</section>`;
}
let selection, actionAfterLink;
function chooseLanguages(){
  selection=new Set(Object.keys(plan.counts));
  dialog(t('Languages','Linguagens'),`<label class="search">${icon('search',19)}<input placeholder="${t('Search 20 languages','Buscar entre 20 linguagens')}" id="query" aria-label="${t('Search languages','Buscar linguagem')}" autocomplete="off"></label>
    <div class="line between selection"><span id="amount"></span><button data-act="all"></button></div>
    <div class="picker">${catalog.map(l=>`<button data-key="${l.id}" data-act="select">${logo(l)}${l.name}<span>${icon('check',15)}</span></button>`).join('')}</div>
    <p id="notfound" hidden>${t('No languages found.','Nenhuma linguagem encontrada.')}</p>`,
    cancel()+button('apply',t('Apply selection','Aplicar seleção'),'check','primary'),true);
  mark(); $('#query').focus();
}
function mark(){
  $('#amount').textContent=selection.size+t(' of 20 selected',' de 20 selecionadas');
  $('[data-act="all"]').textContent=selection.size===catalog.length?t('Clear selection','Limpar seleção'):t('Select all','Selecionar todas');
  $('[data-act="apply"]').disabled=selection.size===0;
  document.querySelectorAll('[data-key]').forEach(b=>b.setAttribute('aria-pressed',selection.has(b.dataset.key)));
}
function link(after=''){
  actionAfterLink=after;
  dialog(t('Link project','Vincular projeto'),`<p>${t('Choose a trusted Git project you control, or select an empty folder to start a new one.','Selecione a pasta de um projeto Git que você controla. Para iniciar um novo, escolha uma pasta vazia.')}</p>
    <label for="path">${t('Project folder','Pasta do projeto')}</label><div class="line"><input id="path" placeholder="C:\\Projects\\my-project" value="${escapeText(plan.path)}">${button('pick',t('Browse','Procurar'),'folder')}</div>
    <p>${t('One active routine at a time. Switching projects turns off scheduling and pushing until you enable them again.','Uma única rotina fica ativa por vez. Ao trocar o projeto, o envio e o agendamento começam desligados.')}</p>`,
    button('new',t('Create in empty folder','Criar em pasta vazia'))+button('connect',t('Link project','Vincular projeto'),'check','primary'));
  $('#path').focus(); $('#path').select();
}
async function connect(create){
  const path=$('#path').value.trim().replace(/^"|"$/g,'');
  if(!path) throw new Error(t('Choose a folder.','Escolha uma pasta.'));
  const info=await call(create?'create':'inspect',{path});
  if(info.path!==plan.path || info.branch!==plan.branch) {
    plan.daily=false;
    plan.push=false;
    plan.name=info.name || plan.name;
    plan.email=info.email || plan.email;
  }
  if(plan.path!==info.path || plan.branch!==info.branch)alternate=null;
  project=info; issue=null;
  Object.assign(plan,{path:info.path,branch:info.branch,origin:info.origin});
  modal.close();
  if(!plan.name || !plan.email) {
    page='settings'; render();
    toast(t('Enter the author name and email to continue.','Informe o nome e o e-mail do autor antes de continuar.'));
    return;
  }
  render();
  if(actionAfterLink==='run') return preview();
  if(actionAfterLink==='save') return savePlan();
  toast(t('Project selected. Save the routine to confirm.','Projeto selecionado. Salve a rotina para confirmar.'));
}
function ready(next){
  if(!plan.path) {link(next);return false;}
  if(!total()) throw new Error(t('Add a language.','Adicione uma linguagem.'));
  if(!plan.randomTime&&!plan.time) throw new Error(t('Choose a run time.','Escolha o horário da rotina.'));
  if (!plan.name.trim() || !/^[^\s@]+@[^\s@]+$/.test(plan.email) || (plan.push && (!plan.origin || !git))) {
    page='settings';render();
    throw new Error(!plan.name.trim()||!plan.email?t('Enter your name and email.','Preencha o nome e o e-mail.'):plan.push && !git?t('Pushing requires Git for Windows.','O envio exige o Git para Windows.'):t('Check your email and GitHub destination.','Confira o e-mail e o destino do GitHub.'));
  }
  return true;
}
async function savePlan(confirmed=false){
  if(!ready('save'))return;
  const old=JSON.parse(saved);
  if(!confirmed && ((plan.push && !project?.hasOrigin) || (old.path!==plan.path && old.daily) || (plan.daily && project?.legacy && !old.daily))){
    dialog(t('Confirm routine','Confirmar rotina'),`<p>${escapeText(plan.path)}</p>
      ${old.path!==plan.path && old.daily?t('<p>This will replace the previous project schedule.</p>','<p>O agendamento do projeto anterior será substituído.</p>'):''}
      ${plan.push && !project?.hasOrigin?`<p>${t('Git will add ','O Git vai adicionar o origin ')}<strong>${escapeText(plan.origin)}</strong>${t(' as the origin for this project.',' a este projeto.')}</p>`:''}
      ${plan.daily && project?.legacy?t('<div class="warning">An older routine used this project. Pause any old scheduler to avoid duplicate runs.</div>','<div class="warning">Este projeto já usou a rotina anterior. Pause o agendamento antigo para evitar duas execuções diárias.</div>'):''}`,
      cancel()+button('confirmSave',t('Confirm','Confirmar'),'save','primary')); return;
  }
  await splitWork;
  main.inert=true;
  let result;
  try { result=await call('save',{plan}); }
  finally { main.inert=false; }
  editingWeights=false;
  plan=result.plan;
  alternate=null;
  lastDraft=fingerprint(mixOf(plan));
  saved=JSON.stringify(plan);active=result.active;project=result.project;issue=null;
  modal.close();page='routine';render();
  toast(plan.daily?t('Schedule saved for ','Agendamento salvo para ')+(plan.randomTime?plan.start+' – '+plan.end:plan.time)+'.':t('Routine saved. Schedule paused.','Rotina salva. Agendamento pausado.'));
}
async function preview(){
  if(!ready('run'))return;
  if(plan.push && !project?.hasOrigin) throw new Error(t('Save the routine before pushing to the new destination.','Salve a rotina antes de enviar ao novo destino.'));
  await splitWork;
  const report=await call('preview',{plan});
  if(report.error) throw new Error(report.error);
  const done=!report.pending&&!plan.push;
  dialog(done?t('Daily target reached','Meta de hoje concluída'):t('Run now','Executar agora'),
    `<div class="line"><h3>${escapeText(basename(plan.path))}</h3>${branch()}</div>
     ${plan.randomCount?`<p>${t('Today’s draw','Sorteio de hoje')} · <strong>${format(report.target)} commits</strong></p>`:''}
     <div class="summary"><div><strong>${report.pending}</strong>${t('new commits','novos commits')}</div><div><strong>${report.existing}</strong>${t('already present','já existentes')}</div></div>
     <p>${done?t('This selection is already complete for today.','Essa seleção já foi concluída hoje.'):`${t('Each commit updates an example in <code>.ritmo/</code> and is labeled as automated.','Cada commit atualiza um exemplo em <code>.ritmo/</code> e traz uma identificação automática.')}`}</p>
     ${done?'':`<p>${plan.push?t('Ritmo will try to push to ','O Ritmo tentará enviar para ')+escapeText(plan.origin)+'.':t('Commits will stay on this computer.','Os commits ficarão só neste computador.')}</p>`}
     ${!done&&different()?t('<p>This run uses your current selection and leaves the saved schedule unchanged.</p>','<p>A execução usa a seleção atual sem alterar o agendamento salvo.</p>'):''}`,
    done?button('close',t('Done','Concluir'),'','primary'):cancel()+button('execute',report.pending?t('Run now','Executar agora'):t('Retry push','Tentar envio'),'play','primary'));
}
async function execute(){
  running=true;
  dialog(t('Running routine','Executando rotina'),t('<div class="line"><span class="spinner"></span><p id="progress">Preparing examples…</p></div>','<div class="line"><span class="spinner"></span><p id="progress">Preparando os exemplos…</p></div>'));
  let r;
  try {r=await call('run',{plan});}
  catch(e){modal.close();throw e;}
  finally{running=false;}
  const status=r.sync==='sent'?t('GitHub is up to date.','Envio ao GitHub concluído.'):r.sync==='pending'?t('Push pending.','Envio pendente.'):t('Saved locally.','Commits locais.');
  dialog(r.error?t('Review this run','Confira a execução'):t('Routine complete','Rotina concluída'),
    `<p>${r.created}${t(' commits created and ',' commits criados e ')}${r.existing}${t(' already present.',' já existentes.')} ${status}</p>
     ${r.error?`<div class="warning">${escapeText(r.error)}</div>`:''}`,
    button('see',t('View history','Ver histórico'))+button('close',t('Done','Concluir'),'check','primary'));
}

function help(){
  const steps=[
    [t('Link a project','Vincule um projeto'),t('Choose a trusted local repository or initialize an empty folder. Ritmo modifies only its generated examples inside .ritmo/.','Escolha um repositório local confiável ou uma pasta vazia. O Ritmo só modifica os próprios exemplos em .ritmo/.')],
    [t('Choose your mix','Escolha as quantidades'),t('Add languages and set counts. Randomize lets you pick a daily range. Counts become weights. If the draw is smaller than the number of languages, some will skip that day.','Adicione linguagens e ajuste os valores. Em Sortear, escolha o intervalo diário. Os valores viram pesos. Se o total for menor que o número de linguagens, algumas ficarão de fora nesse dia.')],
    [t('Edit the total','Ajuste o total'),t('Click the large number to split a fixed total by weight. To edit weights, click the number next to Languages. Enter confirms and Escape cancels. Drag a language or use Alt + ↑ / ↓. Higher rows win ties. Save the routine to apply a draft.','Clique no número grande para dividir o total pelos pesos. Para editar os pesos, clique no número ao lado de Linguagens. Enter confirma e Esc cancela. Arraste uma linguagem ou use Alt + ↑ / ↓. A que estiver acima vence empates. Salve a rotina para aplicar o rascunho.')],
    [t('Save your routine','Salve a rotina'),t('Enable Schedule for daily runs at a fixed time or inside your window. Keep Windows signed in. You can close Ritmo. Run now previews today’s remaining commits.','Ative o agendamento com hora fixa ou uma faixa. Mantenha a sessão do Windows iniciada. Pode fechar o Ritmo. Executar agora mostra a prévia de hoje.')],
    [t('Check results','Confira os resultados'),t('Review History or enable Windows success notifications. Pushing requires Git for Windows and internet. Run now retries without duplicating the daily draw.','Veja o histórico ou ative os avisos do Windows. O envio exige Git para Windows e internet. Executar agora tenta novamente sem duplicar o sorteio.')]];
  dialog(t('Using Ritmo','Como usar o Ritmo'),`<div class="guide">${steps.map(([title,body],i)=>`<h3>${i+1}. ${title}</h3><p>${body}</p>`).join('')}<p>Ritmo 1.2 · TIOBE 12/2026</p></div>`,button('close',t('Got it','Entendi'),'','primary'));
}
function adjust(input,value) {
  const id=input.closest('[data-lang]').dataset.lang;
  const n=Math.max(1,Math.min(999,Number(value)||1));
  if(String(value)===String(rowValue(id)))return;
  input.value=n;
  if(n===rowValue(id))return;
  if(showingWeights()){
    if(!plan.randomCount)plan.fixedTotal=total();
    plan.weights[id]=n;
    redistribute();
  }else{
    ++splitVersion;
    if(plan.fixedTotal==null && plan.order.every(key=>plan.weights[key]===plan.counts[key]))plan.weights[id]=n;
    plan.fixedTotal=null;
    plan.counts[id]=n;
    $('#volume').innerHTML=volume();
  }
  dirty();
}
const actions={
  weights:()=>{editingWeights=!editingWeights; render();},
  swapMix:()=>swapMix(), ranges, setRanges, randomTime:switchRange, randomCount:switchRange,
  theme:()=>prefer({theme:preferences.theme==='dark'?'light':'dark'}),
  notify:()=>prefer({notify:!preferences.notify}),
  testAlert:async()=>{await call('testAlert');toast(t('Sent to Windows.','Enviado ao Windows.'));},
  help, save:()=>savePlan(), confirmSave:()=>savePlan(true), run:preview, execute,
  close:()=>modal.close(),catalog:chooseLanguages,link:()=>link(),
  home:()=>{page='routine';render();},refresh:render,
  see:()=>{modal.close();page='history';render();},
  daily:()=>{plan.daily=!plan.daily;render();},
  push:()=>{plan.push=!plan.push;if(plan.push&&(!plan.origin||!git)) page='settings';render();},
  select:b=>{const key=b.dataset.key;if(selection.has(key))selection.delete(key);else selection.add(key);mark();},
  all:()=>{selection=selection.size===catalog.length?new Set():new Set(catalog.map(l=>l.id));mark();},
  apply:()=>{modal.close();updateSelection(selection);},
  remove:b=>{const ids=new Set(plan.order);ids.delete(b.closest('[data-lang]').dataset.lang);updateSelection(ids);},
  inc:b=>{const i=b.parentElement.querySelector('input');adjust(i,+i.value+1);},
  dec:b=>{const i=b.parentElement.querySelector('input');if(+i.value>0)adjust(i,+i.value-1);},
  pick:async()=>{const path=await call('pick');if(path&&$('#path'))$('#path').value=path;},
  connect:()=>connect(false), new:()=>connect(true)
};
let busy=false;
document.addEventListener('click',async e=>{
  const b=e.target.closest('button');
  if (!b || running || busy || !plan)return;
  if(b.dataset.page){page=b.dataset.page;render();window.scrollTo(0,0);return;}
  const action=actions[b.dataset.act];
  if(!action)return;
  busy=true;
  try {
    const result=action(b);
    if(result instanceof Promise)await result;
  }
  catch(error){errorView(error);}
  finally {busy=false;}
});
document.addEventListener('change',e=>{
  if(e.target.id==='lang'||e.target.id==='language')prefer({language:e.target.value}).catch(errorView);
});
document.addEventListener('input',e=>{
  const i=e.target;
  if(i.matches('.counter input')){
    i.value=i.value.replace(/\D/g,'');
    if(i.value)adjust(i,i.value);
  }
  if(i.id==='query'){
    let count=0;
    const q=i.value.trim().toLowerCase();
    document.querySelectorAll('[data-key]').forEach(b=>{
      b.hidden=!(b.textContent+' '+b.dataset.key).toLowerCase().includes(q);
      if(!b.hidden)count++;
    });
    $('#notfound').hidden=!!count;
  }
  if(['name','email','origin','time'].includes(i.id)){
    plan[i.id]=i.value.trim();dirty();
    if(i.id==='time' && plan.daily) $('#next').textContent=plan.time?t('Save to apply the new time.','Salve para aplicar o horário.'):t('Enter hours and minutes.','Preencha a hora e os minutos.');
  }
});
document.addEventListener('focusout',e=>{
  if(e.target.matches('.counter input')) adjust(e.target,e.target.value);
});
document.addEventListener('keydown',e=>{
  if(e.key==='Enter'&&e.target.id==='path') $('[data-act="connect"]').click();
  if(e.key==='Enter'&&e.target.id==='query'&&document.querySelectorAll('[data-key]:not([hidden])').length===1) $('[data-key]:not([hidden])').click();
  if(e.target.matches('.counter input')&&['ArrowUp','ArrowDown'].includes(e.key)&&!e.altKey){
    e.preventDefault();
    if(e.key==='ArrowUp'||+e.target.value>0)adjust(e.target,+e.target.value+(e.key==='ArrowUp'?1:-1));
  }
  if(e.ctrlKey&&e.key==='s'&&!modal.open){e.preventDefault();if(e.target.matches('.inlineNumber'))e.target.blur();$('[data-act="save"]')?.click();}
});
modal.addEventListener('cancel',e=>{if(running||busy)e.preventDefault();});
document.addEventListener('DOMContentLoaded',()=>start().catch(e=>{main.innerHTML=`<div class="warning">${escapeText(e.message)}</div>`;}));
