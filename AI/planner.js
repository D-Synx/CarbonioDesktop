const fold=s=>(s||'').normalize('NFD').replace(/\p{M}/gu,'').toLowerCase();
const months='janvier fevrier mars avril mai juin juillet aout septembre octobre novembre decembre'.split(' ');
const days='dimanche lundi mardi mercredi jeudi vendredi samedi'.split(' ');
const pad=n=>String(n).padStart(2,'0');
const dayKey=d=>d.getFullYear()+'-'+pad(d.getMonth()+1)+'-'+pad(d.getDate());
const localTime=d=>dayKey(d)+'T'+pad(d.getHours())+':'+pad(d.getMinutes());
const kinds=['Événement','Échéance','Rappel','Tâche','Visio','Engagement','Relance'];
const screens=['tasks','agenda','today','plan','meets','docs','search','log'];
export function weekOf(date){
  const monday=new Date(date);monday.setDate(monday.getDate()-(monday.getDay()+6)%7);
  return dayKey(monday);
}
export function suggestDate(text,stamp,weekOnly=false){
  const base=new Date(stamp), d=new Date(base), s=fold(text);
  if(!Number.isFinite(+base))return '';
  const iso=s.match(/\b(\d{4})-(\d{2})-(\d{2})\b/);
  const n=iso?[iso[0],iso[3],iso[2],iso[1]]:s.match(/\b(\d{1,2})[/-](\d{1,2})(?:[/-](\d{4}|\d{2}))?\b/);
  const named=s.match(new RegExp('\\b(\\d{1,2})(?:er)? ('+months.join('|')+')(?: (\\d{4}))?\\b'));
  if(n||named){
    const m=n?Number(n[2])-1:months.indexOf(named[2]), day=Number((n||named)[1]), year=(n||named)[3];
    d.setFullYear(year?(+year<100?2000+ +year:+year):base.getFullYear(),m,day);
    if(d.getDate()!==day||d.getMonth()!==m)return '';
    if(!year&&base.getMonth()===11&&m===0)d.setFullYear(d.getFullYear()+1);
  }else if(/semaine (?:prochaine|suivante)|dans (?:\d{1,2}|une|deux|trois) semaines?/.test(s)){
    const delay=s.match(/dans (\d{1,2}|une|deux|trois) semaines?/);
    const weeks=delay?(Number(delay[1])||({une:1,deux:2,trois:3})[delay[1]]):1;
    const weekday=days.findIndex(day=>new RegExp('\\b'+day+'\\b').test(s));
    if(weekday<0&&!delay&&!weekOnly)return '';
    d.setDate(d.getDate()+(weeks||0)*7+(weekday>=0?(weekday+6)%7-(base.getDay()+6)%7:delay?0:-(base.getDay()+6)%7));
  }else if(/avant.hier/.test(s))d.setDate(d.getDate()-2);
  else if(/\bhier\b/.test(s))d.setDate(d.getDate()-1);
  else if(/apres.demain/.test(s))d.setDate(d.getDate()+2);
  else if(/demain/.test(s))d.setDate(d.getDate()+1);
  else if(!/aujourd.hui/.test(s)){
    const weekday=s.match(new RegExp('\\b('+days.join('|')+')\\b'));
    if(!weekday)return '';
    d.setDate(d.getDate()+(days.indexOf(weekday[1])-base.getDay()+7)%7);
  }
  const time=s.match(/\b([01]?\d|2[0-3])\s*(?:h\s*([0-5]\d)?|:([0-5]\d))\b/);
  return dayKey(d)+(time?'T'+pad(+time[1])+':'+pad(+(time[2]||time[3]||0)):'');
}
export function detect(text,important){
  const s=fold(text), matches=[
    ['Visio',/visio|videoconference|teams\.microsoft|meet\.google|zoom\.us|reunion en ligne/],
    ['Événement',/rendez-vous|reunion|invitation|atelier/],
    ['Échéance',/avant le|au plus tard|date limite|echeance|deadline|avant demain/],
    ['Rappel',/rappel|penser a|ne pas oublier/],
    ['Tâche',/merci de|pouvez-vous|a faire|a preparer|a valider|a confirmer/],
    ['Engagement',/je (?:vous |te )?(?:confirme|transmettrai|enverrai|preparerai|m.engage)|nous (?:vous )?(?:enverrons|transmettrons)/],
    ['Relance',/relanc|sans reponse|en attente de|reviens vers vous|retour attendu/]
  ];
  const found=matches.flatMap(([kind,re])=>{const m=re.exec(s);return m?[{kind,cue:text.slice(m.index,m.index+m[0].length)}]:[]});
  if(found.some(x=>x.kind==='Visio'))return found.filter(x=>x.kind!=='Événement');
  return found.length?found:important?[{kind:'Tâche',cue:'Mail classé prioritaire'}]:[];
}
function cleanSubject(s){
  return fold(s).replace(/^\s*(?:(?:re|rep|tr|fw|fwd|aw)\s*(?:\[\d+\])?\s*:\s*)+/i,'').replace(/\s+/g,' ').trim();
}
// Without a server conversation ID only collapse an original with explicit replies.
function threadKeys(rows){
  const bySubject=new Map();
  for(const r of rows){
    const s=cleanSubject(r.subject);
    if(!bySubject.has(s))bySubject.set(s,{ids:new Set(), originals:0,reply:false});
    const group=bySubject.get(s);
    if(r.conversationId)group.ids.add(String(r.conversationId));
    if(s!==fold(r.subject).trim().replace(/\s+/g,' '))group.reply=true;else group.originals++;
  }
  return r=>{
    if(r.conversationId)return 'cid:'+r.conversationId;
    const s=cleanSubject(r.subject),g=bySubject.get(s);
    if(s.length>=8&&g.reply&&g.originals<=1&&g.ids.size<=1){
      if(g.ids.size)return 'cid:'+g.ids.values().next().value;
      return 'subject:'+s;
    }
    return 'mail:'+r.id;
  };
}
export function groupAlerts(rows){
  const key=threadKeys(rows), groups=new Map();
  for(const r of rows){
    const id=key(r);
    if(!groups.has(id))groups.set(id,{...r,members:[]});
    groups.get(id).members.push(r);
  }
  return [...groups.values()];
}
function node(tag,text){const e=document.createElement(tag);if(text!=null)e.textContent=text;return e;}
function collect(detail){
  const template=document.createElement('template');template.innerHTML=detail.html||'';
  template.content.querySelectorAll('script,style').forEach(e=>e.remove());
  const body=(detail.content+'\n'+(template.content.textContent||'')).trim().slice(0,32000);
  const links=new Set();
  for(const raw of [...Array.from(template.content.querySelectorAll('a[href]'),a=>a.getAttribute('href')),...(body.match(/https?:\/\/[^\s<>"']+/gi)||[])]){
    try{const u=new URL(raw.replace(/[.,;)]+$/,''));if(['https:','http:'].includes(u.protocol)&&!u.username&&!u.password)links.add(u.href);}catch{}
  }
  return {body,links:[...links],parts:detail.attachments||[],people:[detail.address,...(detail.recipients||[]).map(r=>r.address)].filter(Boolean),replyTo:detail.replyTo};
}
export function createPlanner(api){
  let data=new Map(), view='', query='', semantic=new Map(), notice='', limit=40, indexing=false, version=0, queue=Promise.resolve(), signature='';
  let thumbnailQueue=Promise.resolve(), thumbnailObservers=[];
  const get=id=>data.get(id)||{};
  const root=()=>document.getElementById('alert-'+view);
  const rows=()=>api.rows();
  function storedRows(){
    const list=new Map((['docs','search'].includes(view)?api.inventory():view==='agenda'||view==='today'?api.calendarRows():rows()).map(r=>[r.id,r]));
    for(const [id,p] of data)if(!list.has(id)&&p.source&&api.allowed(p.source))list.set(id,p.source);
    return [...list.values()];
  }
  function write(id,mutate,event){
    const gen=api.generation(), operation=queue.then(async()=>{
      if(gen!==api.generation())return;
      const next=structuredClone(get(id));mutate(next);
      if(event)(next.log??=[]).push({time:new Date().toISOString(),text:event});
      await api.save('p:'+id,next);
      if(gen===api.generation()){data.set(id,next);version++;}
    });
    queue=operation.catch(()=>{});return operation;
  }
  function button(label,fn){
    const b=node('button',label);b.type='button';
    b.onclick=async()=>{const gen=api.generation();b.disabled=true;let keep=false;try{keep=await fn()===false;}catch(e){if(gen===api.generation())notice=e.message;}finally{if(gen===api.generation()){b.disabled=false;if(!keep)render();}}};
    return b;
  }
  function select(options,value,label){const s=node('select');s.ariaLabel=label;for(const [v,t] of options)s.add(new Option(t,v));s.value=value;return s;}
  async function enrich(r){
    const gen=api.generation();
    if(get(r.id).detail)return get(r.id).detail;
    const d=collect(await api.detail(r.id));
    if(gen!==api.generation())throw Error('Compte changé.');
    await write(r.id,p=>{p.detail=d;p.source??=r;});return d;
  }
  function entries(r){
    const p=get(r.id), text=r.subject+' '+(p.detail?.body||r.content||'');
    const hints=detect(text,r.priority!==api.ranks[2]);
    for(const kind of Object.keys(p.items||{}))if(!hints.some(h=>h.kind===kind))hints.push({kind,cue:''});
    return hints.map(({kind,cue})=>({kind,cue,when:suggestDate(text,r.date),state:'suggested',...p.items?.[kind]}));
  }
  function projection(r,now=new Date()){
    const local=get(r.id),today=dayKey(now),week=weekOf(now);
    const stored=Object.values(local.items||{});
    const dates=stored.filter(i=>!i.calendarHidden&&!['done','dismissed'].includes(i.state))
      .map(i=>i.snooze||i.when).filter(Boolean);
    const text=r.subject+' '+(local.detail?.body||r.content||'');
    for(const cue of detect(text,true)){
      if(local.items?.[cue.kind])continue;
      // An undated week is useful for ranking, without requiring an appointment time.
      const fragments=text.split(/(?:[;!?\n]|\.\s+|\b(?:mais|puis|desormais|désormais)\b)/i);
      for(const fragment of fragments){
        const when=suggestDate(fragment,r.date,true);
        if(when){
          const wholeWeek=!suggestDate(fragment,r.date)&&/semaine/i.test(fragment);
          dates.push(wholeWeek&&when.slice(0,10)===week?today:when);
        }
      }
      break;
    }
    const next=dates.map(d=>d.slice(0,10)).filter(d=>d>=today).sort()[0];
    if(next)return {week:weekOf(new Date(next+'T12:00')),day:next,dated:true};
    if(dates.length||stored.length||!r.date||!Number.isFinite(Date.parse(r.date)))return null;
    const received=dayKey(new Date(r.date));
    return received>=week&&received<=today?{week,day:received,dated:false}:null;
  }
  function groupedEntries(all){
    const thread=threadKeys(all), groups=new Map(), first=new Map();
    for(const r of all){
      const key=JSON.stringify([thread(r),cleanSubject(r.subject)]);
      if(!first.has(key)||r.date<first.get(key))first.set(key,r.date);
    }
    for(const r of all){
      const origin=first.get(JSON.stringify([thread(r),cleanSubject(r.subject)]));
      for(const entry of entries(r)){
        const detected=suggestDate(r.subject,origin)||suggestDate(r.subject+' '+(get(r.id).detail?.body||r.content||''),r.date);
        const item={...entry};
        if(item.state==='suggested')item.when=detected;
        const key=JSON.stringify([thread(r),item.kind,detected||item.when]);
        const automatic=item.when&&['Visio','Événement'].includes(item.kind)&&!r.spamWarning&&r.folderId!=='4';
        if(item.state==='suggested'&&automatic)item.state='automatic';
        const weight=item.calendarHidden&&['automatic','accepted'].includes(item.state)?6:{done:7,dismissed:7,accepted:4,automatic:3,suggested:1}[item.state]||0;
        const old=groups.get(key);
        if(!old||weight>old.weight||(weight===old.weight&&String(r.date)<String(old.r.date)))
          groups.set(key,{r,item,weight,key});
      }
    }
    return [...groups.values()];
  }
  function decision(r,item,patch,reason){
    return write(r.id,p=>{p.source={...r};p.items??={};p.items[item.kind]={...item,...patch};},reason);
  }
  function mailHeader(r){
    const head=node('div');head.className='plan-heading';head.append(node('strong',r.subject),button('Mail source',()=>api.source(r)));return head;
  }
  function card(r,item){
    const c=node('article');c.className='action-card';c.dataset.priority=String(api.ranks.indexOf(get(r.id).rank||r.priority));c.append(mailHeader(r));
    const p=get(r.id),rank=p.rank||r.priority;
    c.append(node('small',[item.kind,api.levels[api.ranks.indexOf(rank)],item.state==='accepted'?'Validé':item.state==='automatic'?'Ajouté automatiquement':'À valider',r.sender].join(' · ')));
    c.append(node('p',p.rank?'Priorité choisie par vous · '+p.rank:'Classement du mail · '+rank+(item.cue?' · Indice relevé « '+item.cue+' »':'')));
    const date=node('input');date.type='date';date.ariaLabel='Date';date.value=item.when.slice(0,10);
    const time=node('input');time.type='time';time.ariaLabel='Heure facultative';time.value=item.when.slice(11);
    const when=()=>date.value+(date.value&&time.value?'T'+time.value:'');
    const controls=node('div');controls.className='plan-actions';
    controls.append(date,time,button(item.state==='accepted'?'Enregistrer la date':'Valider',()=>{
      if(!date.value)throw Error('Choisissez une date pour placer cet élément dans votre agenda local.');
      return decision(r,item,{state:'accepted',when:when(),snooze:''},item.kind+' validé pour le '+when());
    }));
    if(['accepted','automatic'].includes(item.state)){
      controls.append(button('Exporter vers l’agenda (.ics)',()=>{
        const esc=s=>s.replace(/\\/g,'\\\\').replace(/\r?\n/g,'\\n').replace(/[,;]/g,c=>'\\'+c);
        const utc=d=>d.toISOString().replace(/[-:]/g,'').split('.')[0]+'Z';
        const start=item.when.includes('T')?'DTSTART:'+utc(new Date(item.when)):'DTSTART;VALUE=DATE:'+item.when.replaceAll('-','');
        const uid=encodeURIComponent(r.id+'-'+item.kind+'-'+r.address)+'@carbonio-desktop';
        return api.calendar(['BEGIN:VCALENDAR','VERSION:2.0','PRODID:-//Carbonio Desktop//FR','BEGIN:VEVENT','UID:'+uid,'DTSTAMP:'+utc(new Date()),start,'SUMMARY:'+esc(r.subject),'DESCRIPTION:'+esc(item.kind),'END:VEVENT','END:VCALENDAR',''].join('\r\n'));
      }),button('Terminé',()=>decision(r,item,{state:'done'},item.kind+' terminé')),button('Reporter…',()=>{
        const d=new Date();d.setDate(d.getDate()+1);d.setHours(9,0,0,0);
        const suggestion=item.when>localTime(d)?item.when:localTime(d);
        const input=node('input');input.type='datetime-local';input.value=suggestion.length===10?suggestion+'T09:00':suggestion;input.ariaLabel='Revoir le';
        controls.append(input,button('Confirmer le report',()=>{if(!input.value)throw Error('Choisissez une date.');return decision(r,item,{snooze:input.value},'Rappel reporté au '+input.value);}));
        input.focus();return false;
      }));
    }else controls.append(button('Écarter',()=>decision(r,item,{state:'dismissed'},item.kind+' écarté')));
    if(view==='agenda')controls.prepend(button('Retirer de l’agenda',()=>decision(r,item,{calendarHidden:true},'Retiré de l’agenda')));
    const priority=select([['','Automatique'],...api.ranks.map((v,i)=>[v,api.levels[i]])],p.rank||'','Priorité de tous les éléments du mail');
    priority.onchange=async()=>{try{await write(r.id,x=>{x.rank=priority.value;x.source??=r;},'Priorité de tous les éléments liés → '+(priority.value||'automatique'));render();}catch(e){notice=e.message;render();}};
    controls.append(node('span','Priorité du mail'),priority);c.append(controls);
    if(item.snooze)c.append(node('small','Revoir le '+item.snooze.replace('T',' à ')));
    if(item.kind==='Visio'){
      const d=p.detail;
      c.append(node('p','Correspondants du mail · '+(d?.people.join(', ')||r.sender||'À préciser')),node('p','Lien · '+(d?.links.filter(l=>/meet|visio|teams|zoom|webex|jitsi/i.test(l)).join(' · ')||'À vérifier dans le mail')),node('p','Pièces jointes · '+(d?d.parts.map(a=>a.name).join(', ')||'Aucune':'À indexer')));
      if(d?.links.length){const links=node('details');links.append(node('summary','Liens du mail'));for(const href of d.links)links.append(node('p',href),button('Copier le lien',()=>navigator.clipboard.writeText(href)));c.append(links);}
      const notes=node('textarea');notes.placeholder='Compte-rendu de la visio';notes.ariaLabel=notes.placeholder;notes.value=p.minutes||'';
      c.append(notes,button('Enregistrer le compte-rendu',()=>write(r.id,x=>{x.minutes=notes.value;},'Compte-rendu enregistré')));
    }
    const actions=node('div');actions.className='plan-actions';
    actions.append(button('Lire les détails',()=>enrich(r)),button('Résumé IA',()=>generate(r,false)),button('Proposer une réponse',()=>generate(r,true)));
    if(p.summary)c.append(node('p',p.summary));
    if(p.draft){c.append(node('p',p.draft));actions.append(button('Ouvrir en rédaction',()=>api.compose({...r,replyTo:p.detail?.replyTo},p.draft)));}
    c.append(actions);
    if(view==='tasks'){
      const options=node('details');options.className='task-options';
      options.append(node('summary','Afficher les options'));
      const sourceButton=c.querySelector('.plan-heading button');
      if(sourceButton)options.append(sourceButton);
      while(c.children.length>2)options.append(c.children[2]);
      c.append(options);
    }
    return c;
  }
  async function generate(r,draft){
    const g=api.generation(),d=await enrich(r);
    const text=await api.generate(draft?'Propose une réponse courte à relire avant envoi.':'Résume les faits et la prochaine action en deux phrases.',r.subject+'\n'+d.body);
    if(g===api.generation())await write(r.id,p=>{p[draft?'draft':'summary']=text;},draft?'Brouillon proposé par le modèle':'Résumé proposé par le modèle');
  }
  async function indexAll(){
    if(indexing)return;
    const g=api.generation(), list=api.inventory();indexing=true;let failures=0;
    try{for(const [i,r] of list.entries()){
      if(g!==api.generation()||!indexing)break;
      notice='Indexation des mails · '+(i+1)+' / '+list.length;render();
      try{await enrich(r);}catch{failures++;}
    }}finally{if(g===api.generation()){indexing=false;notice='Indexation des mails arrêtée ou terminée · '+failures+' erreur(s).';}}
  }
  let anchor=new Date(), mode='month', selected=null;
  function calendar(area,all){
    const shift=(d,n)=>new Date(d.getFullYear(),d.getMonth(),d.getDate()+n,12);
    const monday=d=>shift(d,-(d.getDay()+6)%7);
    const format=(d,options)=>d.toLocaleDateString('fr-FR',options);
    const month=mode==='month', week=mode==='week';
    const start=month?monday(new Date(anchor.getFullYear(),anchor.getMonth(),1)):week?monday(anchor):anchor;
    const end=month?new Date(anchor.getFullYear(),anchor.getMonth()+1,0):shift(start,week?6:0);
    const count=month?Math.ceil(((new Date(anchor.getFullYear(),anchor.getMonth(),1).getDay()+6)%7+end.getDate())/7)*7:week?7:1;
    const dates=Array.from({length:count},(_,i)=>shift(start,i));
    const today=dayKey(new Date()), byDay=new Map();
    const grouped=groupedEntries(all),hidden=new Map();
    for(const {r,item,key} of grouped){
        if(!['automatic','accepted'].includes(item.state)||!item.when)continue;
        if(item.calendarHidden){hidden.set(key,{r,item});continue;}
        const day=item.when.slice(0,10);
        if(!byDay.has(day))byDay.set(day,[]);
        byDay.get(day).push({r,item});
    }
    for(const items of byDay.values())items.sort((a,b)=>a.item.when.localeCompare(b.item.when)||a.r.subject.localeCompare(b.r.subject,'fr'));
    const tools=node('div');tools.className='cal-toolbar';
    function navigate(step){
      anchor=month?new Date(anchor.getFullYear(),anchor.getMonth()+step,1,12):shift(anchor,step*(week?7:1));
      selected=null;
    }
    const prev=button('‹',()=>navigate(-1)),next=button('›',()=>navigate(1));
    prev.ariaLabel='Période précédente';next.ariaLabel='Période suivante';
    const heading=month?format(anchor,{month:'long',year:'numeric'}):week?format(start,{day:'numeric',month:'short'})+' – '+format(end,{day:'numeric',month:'short',year:'numeric'}):format(anchor,{weekday:'long',day:'numeric',month:'long',year:'numeric'});
    const title=node('strong',heading);title.setAttribute('aria-live','polite');
    tools.append(button('Aujourd’hui',()=>{anchor=new Date();selected=null;}),prev,next,title);
    const picker=select([['month','Mois'],['week','Semaine'],['day','Jour']],mode,'Vue du calendrier');
    picker.onchange=()=>{mode=picker.value;selected=null;render();};tools.append(picker);area.append(tools);
    if(hidden.size){
      const panel=node('details');panel.append(node('summary','Éléments retirés · '+hidden.size));
      for(const {r,item} of hidden.values()){
        const line=node('p',item.when.replace('T',' ')+' · '+r.subject+' ');
        line.append(button('Rétablir',()=>decision(r,item,{calendarHidden:false},'Rétabli dans l’agenda')));panel.append(line);
      }area.append(panel);
    }
    if(selected){
      const hit=grouped.find(x=>x.r.id===selected.id&&x.item.kind===selected.kind),entry=hit?.r,item=hit?.item;
      if(entry&&!item.calendarHidden&&['automatic','accepted'].includes(item.state)){
        const detail=node('section');detail.className='cal-detail';detail.append(button('Fermer la fiche',()=>{selected=null;}),card(entry,item));area.append(detail);
      }else selected=null;
    }
    const scroll=node('div'),grid=node('div');scroll.className='cal-scroll';grid.className='cal-grid '+(month?'cal-month':'cal-time');
    if(!month)grid.style.gridTemplateColumns='4.4rem repeat('+count+', minmax('+(week?'4.8rem':'12rem')+',1fr))';
    const cell=(cls,text)=>{const box=node('div',text);box.className=cls;grid.append(box);return box;};
    function chip({r,item}){
      const label=[item.when.slice(11),item.kind,r.subject].filter(Boolean).join(' · ');
      const el=button(label,()=>{selected={id:r.id,kind:item.kind};anchor=new Date(item.when.slice(0,10)+'T12:00');});
      el.className='cal-chip';el.dataset.rank=String(api.ranks.indexOf(get(r.id).rank||r.priority));el.title=label;return el;
    }
    function dayButton(d){
      const b=button(month?String(d.getDate()):format(d,{weekday:'short',day:'numeric'}),()=>{anchor=d;mode='day';selected=null;});
      b.className='cal-date';b.ariaLabel=format(d,{dateStyle:'full'});if(dayKey(d)===today)b.setAttribute('aria-current','date');return b;
    }
    if(month){
      for(const d of dates.slice(0,7))cell('cal-head',format(d,{weekday:'short'}));
      for(const d of dates){
        const box=cell('cal-cell'+(d.getMonth()!==anchor.getMonth()?' cal-adjacent':''));
        box.append(dayButton(d));
        const items=byDay.get(dayKey(d))||[];
        for(const entry of items.slice(0,3))box.append(chip(entry));
        if(items.length>3)box.append(button('+'+(items.length-3)+' autres',()=>{anchor=d;mode='day';selected=null;}));
      }
    }else{
      cell('cal-head');for(const d of dates)cell('cal-head').append(dayButton(d));
      for(let hour=-1;hour<24;hour++){
        cell('cal-hour',hour<0?'Sans heure':pad(hour)+':00');
        for(const d of dates){
          const box=cell('cal-slot');
          for(const entry of byDay.get(dayKey(d))||[]){
            const when=entry.item.when;
            if((when.length===10?-1:Number(when.slice(11,13)))===hour)box.append(chip(entry));
          }
        }
      }
    }
    scroll.append(grid);area.append(scroll);
    if(!dates.some(d=>byDay.has(dayKey(d))))area.append(node('p','Aucun élément sur cette période. Les rendez-vous et visios datés du scan apparaissent automatiquement.'));
  }
  function render(){
    if(!screens.includes(view))return;
    thumbnailObservers.forEach(observer=>observer.disconnect());thumbnailObservers=[];
    const area=root();area.replaceChildren();const all=storedRows(), today=dayKey(new Date()), now=localTime(new Date());
    const names={tasks:'Tâches',agenda:'Agenda',today:'Aujourd’hui',plan:'Propositions à valider',meets:'Visios',docs:'Documents',search:'Recherche unifiée',log:'Journal des décisions'};
    if(view!=='agenda'||!area.closest('#modulePage'))area.append(node('h3',names[view]));
    if(notice){const info=node('p',notice);info.role='status';area.append(info);}
    if(view==='agenda'){calendar(area,all);return;}
    const filtering=view==='docs'||view==='search';
    if(filtering){
      const form=node('form'), input=node('input');input.type='search';input.value=query;input.placeholder='Objet, contenu, document, lien ou action';input.ariaLabel='Termes à rechercher';
      form.append(input,node('button','Rechercher'),button('Recherche sémantique',async()=>{
        const g=api.generation(),q=input.value.trim(),screen=view;if(!q)return;
        const candidates=[];
        for(const r of all){
          const p=get(r.id),d=p.detail;
          if(screen==='search')candidates.push(['m:'+r.id,r.subject+' '+(d?.body||r.content||'')]);
          for(const a of d?.parts||[])candidates.push([r.id+':'+a.part,a.name+' '+(p.text?.[a.part]||r.subject)]);
          for(const l of d?.links||[])candidates.push([r.id+':'+l,l+' '+r.subject]);
        }
        notice='Comparaison locale des contenus…';render();
        const valid=()=>g===api.generation()&&view===screen;
        const scores=await api.semantic(q,candidates,valid);
        if(valid()){semantic=new Map(scores);query=q;limit=40;notice='Résultats proches par le sens · '+scores.length;}
      }));
      form.onsubmit=e=>{e.preventDefault();query=input.value.trim();semantic.clear();notice='';limit=40;render();};area.append(form);
      area.append(button(indexing?'Suspendre l’indexation':'Indexer les mails du scan',()=>{if(indexing){indexing=false;return;}return indexAll();}));
    }
    const rowsById=new Set(rows().map(r=>r.id));
    const hits=[], matches=t=>!query || fold(t).includes(fold(query));
    const actionGroups=filtering||view==='log'?[]:groupedEntries(all);
    const perMail=new Map();
    for(const {r,item} of actionGroups){if(!perMail.has(r.id))perMail.set(r.id,[]);perMail.get(r.id).push(item);}
    for(const r of all){
      const p=get(r.id),d=p.detail, priority=api.ranks.indexOf(p.rank||r.priority);
      const add=(when,draw,key)=>hits.push({when:when||'9999',priority,draw,score:semantic.get(key)??-2});
      if(view==='log'){for(const log of p.log||[])add(log.time,()=>node('p',new Date(log.time).toLocaleString('fr-FR')+' · '+r.subject+' · '+log.text));continue;}
      if(filtering){
        if(view==='search'&&(semantic.has('m:'+r.id)||matches([r.subject,r.sender,d?.body||r.content,p.summary,p.minutes,...entries(r).map(x=>x.kind+' '+x.when)].join(' '))))add('',()=>{const c=node('article');c.append(mailHeader(r),node('p',p.summary||r.content||r.sender));return c;},'m:'+r.id);
        for(const doc of [...(d?.parts||[]),...(d?.links||[]).map(name=>({name}))]){
          const body=p.text?.[doc.part]||'';
          const key=r.id+':'+(doc.part||doc.name);
          if(!semantic.has(key)&&!matches(doc.name+' '+r.subject+' '+body))continue;
          add('',()=>{const c=node('article');c.className='document-card';
          const thumb=node('div');thumb.className='document-thumb';
          const extension=(doc.name.split('.').pop()||'').toUpperCase();
          const image=doc.part && /\.(png|jpe?g|gif|webp)$/i.test(doc.name);
          thumb.append(node('span',doc.part?(extension.slice(0,5)||'DOC'):'LIEN'));
          if(image && api.thumbnail){
            const load=()=>{thumbnailQueue=thumbnailQueue.then(async()=>{
              if(!thumb.isConnected)return;
              const gen=api.generation(),src=await api.thumbnail(r.id,doc);
              if(src && gen===api.generation() && thumb.isConnected){const img=node('img');img.alt='';img.src=src;thumb.replaceChildren(img);}
            }).catch(()=>{});};
            if('IntersectionObserver' in window){const observer=new IntersectionObserver(entries=>{if(entries.some(e=>e.isIntersecting)){observer.disconnect();load();}});thumbnailObservers.push(observer);observer.observe(thumb);}else load();
          }
          c.append(thumb,node('strong',doc.name),mailHeader(r));if(doc.part && /\.(pdf|png|jpe?g|gif|webp)$/i.test(doc.name))
            c.append(button('Ouvrir l’aperçu',()=>api.preview(r.id,doc)));
          if(doc.part)c.append(button('Télécharger',()=>api.download(r.id,doc)));
          if(doc.part)c.append(button(body?'Réindexer le contenu':'Indexer le texte / OCR',async()=>{
            const gen=api.generation(),txt=await api.indexPart(r.id,doc.part,doc.name);
            if(gen!==api.generation())return;if(!txt.trim())throw Error('Aucun texte extrait.');
            await write(r.id,x=>{(x.text??={})[doc.part]=txt.slice(0,120000);});
          }));if(body)c.append(node('small',body.slice(0,200)));return c;},key);
        }continue;
      }
      for(const item of perMail.get(r.id)||[]){
        if(['done','dismissed'].includes(item.state))continue;
        if(view==='tasks'&&!['Tâche','Échéance','Engagement','Relance','Rappel'].includes(item.kind))continue;
        if(view==='plan'&&!rowsById.has(r.id))continue;
        if(view==='meets'&&item.kind!=='Visio'||view==='plan'&&!['suggested','automatic'].includes(item.state))continue;
        if(view==='today'&&(!['automatic','accepted'].includes(item.state)||item.calendarHidden||item.snooze>now))continue;
        if(view==='today'&&(item.snooze||item.when).slice(0,10)!==today)continue;
        add(item.snooze||item.when,()=>card(r,item));
      }
    }
    if(view==='today'){
      const future=actionGroups.filter(({item:i})=>['accepted','automatic'].includes(i.state)&&!i.calendarHidden&&(i.snooze||i.when).slice(0,10)>today).map(({r,item:i})=>({r,i})).sort((a,b)=>(a.i.snooze||a.i.when).localeCompare(b.i.snooze||b.i.when));
      if(future.length){const upcoming=node('details');upcoming.append(node('summary','À venir · '+future.length));upcoming.ontoggle=()=>{if(upcoming.open&&upcoming.children.length===1)for(const {r,i} of future)upcoming.append(card(r,i));};area.append(upcoming);}
    }
    hits.sort((a,b)=>filtering&&semantic.size?b.score-a.score:view==='log'?b.when.localeCompare(a.when):view==='plan'?a.priority-b.priority||a.when.localeCompare(b.when):a.when.localeCompare(b.when)||a.priority-b.priority);
    area.append(node('small',hits.length+' résultat(s)'));
    const results=node('div');results.className=view==='docs'?'document-grid':view==='tasks'?'task-grid':'plan-results';
    for(const h of hits.slice(0,limit))results.append(h.draw());
    area.append(results);
    if(hits.length>limit)area.append(button('Afficher la suite',()=>{limit+=40;}));
  }
  function upcomingToday(now = new Date(), graceMs = 0) {
    const today = dayKey(now);
    const candidates = groupedEntries(api.calendarRows())
      .filter(({ item }) => ['suggested','accepted','automatic'].includes(item.state) &&
        !item.calendarHidden && item.when?.slice(0,10) === today &&
        (!item.when.includes('T') || new Date(item.when).getTime() >= now.getTime() - graceMs));
    const reminders = new Map();
    for (const {r,item,key,weight} of candidates) {
      // Only merge categories when the conversation, subject and exact time agree.
      // An undated time is insufficient evidence that two actions are the same.
      const thread = JSON.parse(key)[0];
      const identity = item.when.includes('T')
        ? JSON.stringify([thread,cleanSubject(r.subject),item.when,item.snooze || ''])
        : key;
      const previous = reminders.get(identity);
      const legacyKeys = previous ? previous.legacyKeys : [];
      legacyKeys.push(key + ':' + item.when + ':' + (item.snooze || ''));
      if (!previous || weight > previous.weight) {
        reminders.set(identity,{ id:r.id, subject:r.subject, kind:item.kind,
          when:item.when, snooze:item.snooze || '', state:item.state,
          advance:item.reminderAdvance, key, identity, source:r, weight, legacyKeys });
      }
    }
    return [...reminders.values()]
      .sort((a,b) => a.when.localeCompare(b.when) || a.subject.localeCompare(b.subject,'fr'));
  }
  return {upcomingToday,
    async setReminderAdvance(key, minutes) {
      const match = groupedEntries(api.calendarRows()).find(entry => entry.key === key);
      if (!match) throw Error('Ce rappel n’est plus disponible.');
      await decision(match.r,match.item,{reminderAdvance:minutes},'Délai de rappel modifié');
    },
    view(v){thumbnailObservers.forEach(observer=>observer.disconnect());thumbnailObservers=[];view=v;limit=40;notice='';render();},reset(){thumbnailObservers.forEach(observer=>observer.disconnect());thumbnailObservers=[];anchor=new Date();mode='month';selected=null;data=new Map();view='';query='';semantic.clear();notice='';indexing=false;signature='';for(const v of screens)document.getElementById('alert-'+v).replaceChildren();},
    projection,restore(id,p){data.set(id,p);version++;},override:id=>get(id).rank,refresh(){if(screens.includes(view)){const visibleRows=view==='agenda'||view==='today'?api.calendarRows():view==='docs'||view==='search'?api.inventory():rows();const s=JSON.stringify([version,visibleRows.map(r=>[r.id,r.priority,r.subject,r.date,r.folderId,r.conversationId,r.content])]);if(signature!==s){signature=s;render();}}}};
}


