// The native host owns the authenticated connection. Each read has its own reply ID.
const advancedComposer = (() => {
  const pending = new Map();
  let serial = 0;
  function rpc(action, data = {}) {
    const id = ++serial;
    return new Promise((resolve,reject) => {
      pending.set(id,{resolve,reject});
      channel.postMessage({action,...data,rpc:id});
    });
  }
  channel.addEventListener('message', ({data}) => {
    if (data.type !== 'rpc') return;
    const {rpc:id,value,error} = data.data;
    const request = pending.get(id);
    if (!request) return;
    pending.delete(id);
    if (error) request.reject(new Error(error)); else request.resolve(value);
  });

  // Imported HTML is rebuilt in an inert template. URLs and styles are filtered
  // before anything is mounted in the composer or included in outgoing HTML.
  const allowed = new Set('a b blockquote br center code div em font h1 h2 h3 h4 hr i img li ol p pre s small span strong sub sup table tbody td th thead tr u ul'.split(' '));
  const drop = new Set('script style iframe form svg math object template noscript head'.split(' '));
  function safeMarkup(html, mode = 'draft') {
    const source = document.createElement('template');
    source.innerHTML = html || '';
    const target = document.createElement('template');
    function copy(from,to,depth) {
      if (depth > 100) return;
      for (const n of from.childNodes) {
        if (n.nodeType === Node.TEXT_NODE) {to.append(n.textContent);continue;}
        if (n.nodeType !== Node.ELEMENT_NODE || drop.has(n.localName) || n.namespaceURI !== 'http://www.w3.org/1999/xhtml') continue;
        if (!allowed.has(n.localName)) {copy(n,to,depth+1);continue;}
        const el = target.content.ownerDocument.createElement(n.localName);
        const style = messageReader.cssText(n.style);
        if (style) el.style.cssText = style;
        for (const key of ['align','valign','bgcolor','color','face','size','width','height','colspan','rowspan','cellpadding','cellspacing','border','start','alt'])
          if (n.hasAttribute(key) && n.getAttribute(key).length < 256) el.setAttribute(key,n.getAttribute(key));
        if (n.localName === 'a') {
          const href = n.getAttribute('href') || '';
          if (/^(https?:\/\/|mailto:)/i.test(href)) el.setAttribute('href',href);
        }
        if (n.localName === 'img') {
          const sources = new Map();
          let cid;
          for (const raw of messageReader.imageReferences(n,true)) {
            if (messageReader.isRasterData(raw)) sources.set(raw,raw);
            else if (/^cid:/i.test(raw)) cid ??= raw;
            else {
              const url = messageReader.imageUrl(raw);
              if (url) sources.set(messageReader.previewUrl(url),url.href);
            }
          }
          const original = sources.values().next().value || cid;
          if (!original) continue;
          if (mode === 'outgoing') el.setAttribute('src',original);
          else if (mode === 'signature' && sources.size) {
            el.referrerPolicy = 'no-referrer';
            messageReader.tryImages(el,sources.keys(),src => {
              el.dataset.mailSrc = sources.get(src);
            });
          } else {
            el.dataset.mailSrc = original;
            if (messageReader.isRasterData(original)) el.setAttribute('src',original);
            else el.alt ||= '[Image]';
          }
        }
        to.append(el);
        copy(n,el,depth+1);
      }
    }
    copy(source.content,target.content,0);
    return mode === 'signature' ? target.content : target.innerHTML;
  }
  function plainHtml(value) {
    const box = document.createElement('div');
    value.split(/\r?\n/).forEach((line,i) => {if (i) box.append(document.createElement('br'));box.append(line);});
    return box.innerHTML;
  }

  let lookupVersion = 0, timer, popup, field, selected = -1, choices = [];
  function hideMatches() {
    lookupVersion++; clearTimeout(timer);
    field?.setAttribute('aria-expanded','false');
    field?.removeAttribute('aria-activedescendant');
    popup?.remove(); popup = null; field = null; choices = []; selected = -1;
  }
  function tokenAt(input) {
    const pos = input.selectionStart ?? input.value.length;
    const prefix = input.value.slice(0,pos);
    const start = Math.max(prefix.lastIndexOf(';'),prefix.lastIndexOf(','))+1;
    const next = input.value.slice(pos).search(/[;,]/);
    return {start,end:next < 0 ? input.value.length : pos+next,query:prefix.slice(start).trim()};
  }
  function choose(index) {
    const item = choices[index], input = field;
    if (!item || !input) return;
    const {start,end} = tokenAt(input);
    const left = input.value.slice(0,start);
    const rest = input.value.slice(end).replace(/^[;,]\s*/,'');
    const before = left + (left ? ' ' : '') + item.email + '; ';
    input.value = before + rest;
    input.setSelectionRange(before.length,before.length);
    hideMatches();input.focus();
  }
  function selection(index) {
    selected = index;
    [...popup.children].forEach((row,i) => row.setAttribute('aria-selected',String(index === i)));
    field.setAttribute('aria-activedescendant',popup.children[index].id);
    popup.children[index].scrollIntoView({block:'nearest'});
  }
  function lookup(input) {
    hideMatches();
    const {query} = tokenAt(input);
    if (query.length < 2 || query.length > 256 || !draft) return;
    field = input;
    const version = lookupVersion;
    timer = setTimeout(async () => {
      let items = [], status = '';
      try {items = await rpc('lookup',{query});}
      catch {status = 'Annuaire indisponible. Tu peux saisir une adresse complète.';}
      if (version !== lookupVersion || document.activeElement !== input || !draft) return;
      choices = items;
      popup = document.createElement('div');popup.className = 'suggestions';
      popup.id = 'suggest-' + input.id;popup.setAttribute('role','listbox');
      input.setAttribute('aria-expanded','true');
      if (!items.length) {
        const msg = document.createElement('div');msg.className = 'lookup-status';msg.setAttribute('role','status');
        msg.textContent = status || 'Aucun résultat';popup.append(msg);
      }
      items.forEach((item,i) => {
        const row = document.createElement('div');row.id = popup.id+'-'+i;row.setAttribute('role','option');
        row.textContent = [item.group ? 'Liste' : '',item.name && item.name !== item.email ? item.name : '',item.email].filter(Boolean).join(' · ');
        row.onmousedown = e => e.preventDefault();
        row.onclick = e => {e.preventDefault();choose(i);};
        popup.append(row);
      });
      input.parentNode.append(popup);
    },230);
  }
  for (const id of ['to','cc','bcc']) {
    const input = by(id);
    input.setAttribute('role','combobox');input.setAttribute('aria-autocomplete','list');
    input.setAttribute('aria-controls','suggest-'+id);input.setAttribute('aria-expanded','false');
    input.oninput = () => lookup(input);
    input.onclick = () => lookup(input);
    input.onblur = hideMatches;
    input.onkeydown = e => {
      if (e.key === 'Escape') {hideMatches(); return;}
      if (!choices.length) {if (e.key === 'Enter') {e.preventDefault();hideMatches();} return;}
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
        e.preventDefault();
        selection(e.key === 'ArrowDown' ? (selected+1)%choices.length : (selected<=0 ? choices.length-1 : selected-1));return;
      }
      if (e.key === 'Enter' || (e.key === 'Tab' && selected >= 0)) {e.preventDefault();choose(Math.max(0,selected));}
    };
  }
  function command(name,value) {
    writing.focus();
    if (inWriting(savedRange)) {const s = getSelection();s.removeAllRanges();s.addRange(savedRange);}
    document.execCommand(name,false,value);syncFormats();
  }
  by('blockFormat').onchange = e => command('formatBlock',e.target.value);
  by('textColor').onchange = e => command('foreColor',e.target.value);
  by('insertLink').onmousedown = e => e.preventDefault();
  by('insertLink').onclick = () => {
    const url = prompt('Adresse du lien (https://… ou mailto:…)');
    if (!url) return;
    if (!/^(https?:\/\/|mailto:)/i.test(url.trim())) {notice('Saisis un lien HTTP, HTTPS ou mailto.',true);return;}
    if (inWriting(savedRange) && !savedRange.collapsed) command('createLink',url.trim());
    else {const link = document.createElement('a');link.href = url.trim();link.textContent = url.trim();command('insertHTML',link.outerHTML);}
  };
  writing.addEventListener('click', e => {if (e.target.closest('a')) e.preventDefault();});

  let signatures = [], defaults = {}, sigVersion = 0, applied = null, files = [], fileBusy = false;
  function signatureHtml(item) {return item?.html || plainHtml(item?.plain || '');}
  function fillSelect(id,blank,value) {
    const select = by(id);select.replaceChildren(new Option(blank,''));
    for (const item of signatures) select.add(new Option(item.name || item.id,item.id));
    select.value = value || '';if (select.selectedIndex < 0) select.selectedIndex = 0;
  }
  function showSignature(item) {
    applied = item || null;
    by('signaturePreview').replaceChildren(safeMarkup(signatureHtml(applied),'signature'));
    by('signaturePreview').hidden = !applied;
  }
  function composeChoices() {
    fillSelect('composeSignature','Aucune signature',applied?.id);
    if (applied && !by('composeSignature').value) {
      by('composeSignature').add(new Option(applied.name || 'Signature du brouillon',applied.id));by('composeSignature').value = applied.id;
    }
  }
  by('composeSignature').onchange = e => showSignature(signatures.find(x => x.id === e.target.value));
  async function fetchSignatures() {
    const version = ++sigVersion;
    const data = await rpc('signatures');
    if (sigVersion !== version) return false;
    signatures = data.signatures; messageReader.setSignatures(signatures); defaults = data;composeChoices();return true;
  }
  function renderFiles() {
    const list = by('attachmentList');list.replaceChildren();
    for (const item of files) {
      const row = document.createElement('li'), remove = document.createElement('button');
      row.append(item.name);remove.type = 'button';remove.textContent = 'Retirer';remove.setAttribute('aria-label','Retirer '+item.name);
      remove.onclick = () => {
        files = files.filter(f => f !== item);renderFiles();
        if (item.key) rpc('forgetFiles',{keys:[item.key]}).catch(()=>{});
      };
      row.append(remove);list.append(row);
    }
  }
  by('attach').onclick = async () => {
    if (fileBusy) return;
    const opened = draft;fileBusy = true;by('attach').disabled = true;
    try {
      const items = await rpc('files');
      if (draft === opened) {files.push(...items);renderFiles();}
    } catch (e) {notice(e.message,true);}
    finally {fileBusy = false;by('attach').disabled = false;}
  };
  async function start(existing) {
    const opened = draft;
    savedRange = null;
    files = [...(existing?.attachments || [])];renderFiles();showSignature(null);
    if (existing) {
      by('composeTitle').textContent = 'Modifier le brouillon';
      for (const [id,kind] of [['to','t'],['cc','c'],['bcc','b']]) by(id).value = existing.recipients.filter(r=>r.kind===kind).map(r=>r.address).join('; ');
      by('draftSubject').value = existing.draftSubject;
      const template = document.createElement('template');
      template.innerHTML = existing.html || plainHtml(existing.content || '');
      const tail = template.content.lastElementChild;
      if (tail?.matches('div[data-carbonio-signature]')) {
        showSignature({id:tail.dataset.carbonioSignature,name:'Signature du brouillon',html:tail.innerHTML});tail.remove();
      }
      writing.innerHTML = safeMarkup(template.innerHTML);
    }
    composeChoices();by('composeSignature').disabled = true;
    try {
      if (await fetchSignatures() && draft === opened && !existing) {
        showSignature(signatures.find(s => s.id === (draft.replyTo ? defaults.replyId : defaults.newId)));composeChoices();
      }
    } catch (e) {if (draft === opened) notice('Chargement des signatures impossible. '+e.message,true);}
    finally {if (draft === opened) by('composeSignature').disabled = false;}
  }
  const interventionDialog = by('interventionDialog');
  const interventionForm = by('interventionForm');
  by('openIntervention').onclick = () => {
    if (!draft || busy) return;
    interventionForm.reset();
    interventionDialog.showModal();
  };
  by('cancelIntervention').onclick = () => interventionDialog.close();
  interventionForm.onsubmit = event => {
    event.preventDefault();
    if (!draft || busy || !interventionDialog.open) return;
    const location = by('interventionLocation').value.trim();
    const issue = by('interventionIssue').value.trim();
    const outcome = by('interventionOutcome').value.trim();
    const separator = writing.innerText.trim() || writing.querySelector('img') ? '\n\n' : '';
    const report = `Salle ou équipement : ${location}\nIncident constaté : ${issue}\nAction effectuée et résultat : ${outcome}`;

    interventionDialog.close();
    writing.focus();
    const range = document.createRange();
    range.selectNodeContents(writing);
    range.collapse(false);
    const selection = getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
    if (!document.execCommand('insertText', false, separator + report)) {
      notice('Le compte rendu n’a pas pu être ajouté au message.', true);
      return;
    }
    const subject = by('draftSubject');
    if (!subject.value.trim()) subject.value = `Intervention informatique – ${location}`;
  };

  const review = by('sendReview');
  function reviewBeforeSend() {
    const subject = by('draftSubject').value.trim();
    const text = subject + '\n' + writing.innerText;
    const items = by('reviewItems');
    items.replaceChildren();
    function warn(message,field) {
      const row = document.createElement('li');
      row.textContent = message;
      row.dataset.field = field;
      items.append(row);
    }
    const addresses = ['to','cc','bcc'].flatMap(field =>
      by(field).value.split(/[,;]/).map(value => value.trim()).filter(Boolean));
    const domain = by('account').textContent.split('@')[1]?.trim().toLowerCase();
    const outside = addresses.filter(address => {
      const recipient = address.match(/@([^<>\s@]+)>?$/)?.[1].toLowerCase();
      return domain && recipient && recipient !== domain && !recipient.endsWith('.' + domain);
    });
    if (outside.length) warn('Hors du domaine ' + domain + ' — ' + outside.join(', '),'to');
    if (!files.length && /\b(?:pi[eè]ces?\s+jointes?|ci[- ]?joint(?:e?s?)|en annexe|pj|p\.j|attached|attachment)\b/i.test(text))
      warn('Tu mentionnes une pièce jointe, mais aucun fichier n’est joint.','attach');
    if (!subject) warn('L’objet est vide.','draftSubject');
    const placeholders = [...new Set(text.match(/\{\{[^{}\n]{1,80}\}\}|\[(?:nom|prénom|date|salle|à compléter|objet)\]/gi) || [])];
    if (placeholders.length) warn('Champs à compléter — ' + placeholders.join(', '),'draftBody');
    if (!items.childElementCount) return false;
    review.showModal();
    return true;
  }
  by('reviewBack').onclick = () => {
    review.close();
    by(by('reviewItems').firstElementChild.dataset.field).focus();
  };
  by('reviewSend').onclick = () => {
    if (!review.open) return;
    review.close();
    submit(false,true);
  };
  function submit(save,reviewed = false) {
    if (!draft || busy || fileBusy) return;
    if (by('composeSignature').disabled) {notice('Chargement de la signature en cours.');return;}
    hideMatches();
    let html = safeMarkup(writing.innerHTML,'outgoing'), body = writing.innerText;
    if (applied) {
      const signature = document.createElement('template');
      signature.innerHTML = '<div></div>';
      const block = signature.content.firstChild;block.dataset.carbonioSignature = applied.id;block.className = 'signature-div';
      block.innerHTML = safeMarkup(by('signaturePreview').innerHTML,'outgoing');
      html += signature.innerHTML;body += '\n\n' + (applied.plain || by('signaturePreview').innerText);
    }
    const inlineImages = [];
    if (!save) {
      const template = document.createElement('template');
      template.innerHTML = html;
      const ids = new Map();
      for (const img of template.content.querySelectorAll('img[src]')) {
        const source = img.getAttribute('src');
        if (/^cid:/i.test(source)) {
          notice('Cette image intégrée a perdu son fichier. Remplace-la dans la signature ou le message avant l’envoi.',true);
          return;
        }
        const url = messageReader.imageUrl(source);
        if (!messageReader.isRasterData(source) && !(url && messageReader.previewUrl(url).startsWith('/'))) continue;
        if (!ids.has(source)) {
          const cid = 'image-' + (ids.size + 1) + '.' + draft.requestId + '@carbonio-desktop';
          ids.set(source,cid);
          inlineImages.push({cid,source});
        }
        img.setAttribute('src','cid:' + ids.get(source));
      }
      html = template.innerHTML;
    }
    if (body.length > 300000 || html.length > 600000) {notice('Ce message dépasse la taille maximale.',true);return;}
    if (!save && !reviewed && reviewBeforeSend()) return;
    call(save ? 'saveDraft' : 'send',{...draft,body,html,inlineImages,subject:by('draftSubject').value,to:by('to').value,
      cc:by('cc').value,bcc:by('bcc').value,keys:files.filter(f=>f.key).map(f=>f.key),parts:files.filter(f=>f.part).map(f=>f.part)});
  }
  by('editor').onsubmit = e => {e.preventDefault();submit(false);};
  by('saveDraft').onclick = () => submit(true);
  function close() {
    interventionDialog.close();
    review.close();
    by('reviewItems').replaceChildren();
    hideMatches();savedRange = null;
    const keys = files.filter(f=>f.key).map(f=>f.key);
    if (keys.length && !by('app').hidden) rpc('forgetFiles',{keys}).catch(()=>{});
    files = [];renderFiles();showSignature(null);
  }

  const dialog = by('settings');
  let pane = '', editId = '', dirty = false, settingsBusy = false, signatureMode = 'plain', bodyChanged = false;
  function status(msg) {by('optionStatus').textContent = msg;}
  function discard() {return !dirty || confirm('Quitter ces modifications de signature sans les enregistrer ?');}
  function closeOptions() {if (settingsBusy || !discard()) return;dirty = false;dialog.close();}
  by('closeOptions').onclick = closeOptions;
  dialog.oncancel = e => {e.preventDefault();closeOptions();};
  function signatureSource() {
    if (signatureMode === 'visual') return safeMarkup(by('sigRich').innerHTML,'outgoing');
    return signatureMode === 'plain' ? plainHtml(by('sigValue').value) : by('sigValue').value;
  }
  function previewSignature() {
    by('sigPreview').replaceChildren(signatureMode === 'visual' ? '' : safeMarkup(signatureSource(),'signature'));
  }
  function setSignatureMode(mode,html,plain) {
    signatureMode = mode;
    by('sigFormat').value = mode;
    by('sigRich').replaceChildren(mode === 'visual' ? safeMarkup(html,'signature') : '');
    by('sigValue').value = mode === 'plain' ? plain : html;
    by('sigVisual').hidden = mode !== 'visual';
    by('sigSource').hidden = mode === 'visual';
    by('sigPreview').hidden = mode === 'visual';
    previewSignature();
  }
  by('sigFormat').onchange = e => {
    const next = e.target.value, html = signatureSource();
    const plain = signatureMode === 'plain' ? by('sigValue').value :
      (signatureMode === 'visual' ? by('sigRich').innerText : by('sigPreview').innerText);
    setSignatureMode(next,html,plain);bodyChanged = dirty = true;
  };
  by('sigRich').onpaste = writing.onpaste;
  by('sigRich').ondrop = writing.ondrop;
  by('sigRich').onclick = e => {if (e.target.closest('a')) e.preventDefault();};
  for (const button of document.querySelectorAll('[data-sig-command]')) {
    button.onmousedown = e => e.preventDefault();
    button.onclick = () => {by('sigRich').focus();document.execCommand(button.dataset.sigCommand);};
  }
  by('sigPreview').onclick = by('signaturePreview').onclick = e => e.preventDefault();
  function edit(id) {
    editId = id || '';dirty = false;
    const item = signatures.find(s=>s.id === editId);
    by('sigName').value = item?.name || '';
    const useHtml = item?.html && item.html !== plainHtml(item.plain || '');
    setSignatureMode(useHtml ? 'visual' : 'plain',signatureHtml(item),item?.plain || '');
    bodyChanged = false;
    by('deleteSig').disabled = !item;
    previewSignature();
  }
  function fillSettings(id) {
    fillSelect('sigList','Créer une signature…',id);edit(by('sigList').value);
    fillSelect('newDefault','Aucune signature',defaults.newId);
    fillSelect('replyDefault','Aucune signature',defaults.replyId);
  }
  async function runSettings(fn) {
    if (settingsBusy) return;
    settingsBusy = true;by('sigRich').inert = true;dialog.setAttribute('aria-busy','true');
    const old = [...dialog.querySelectorAll('button,input,textarea,select')].filter(e => !e.disabled);
    old.forEach(e=>e.disabled=true);
    try {await fn();}
    catch(e) {status(e.message);}
    finally {
      settingsBusy = false;by('sigRich').inert = false;dialog.removeAttribute('aria-busy');old.forEach(e=>e.disabled=false);
      by('deleteSig').disabled = !editId;
    }
  }
  async function loadSettings(selected) {
    if (await fetchSignatures()) fillSettings(selected ?? signatures[0]?.id);
  }
  function listGroups(items) {
    const list = by('groups');list.replaceChildren();
    if (!items.length) list.textContent = 'Aucune liste de diffusion associée à ce compte.';
    for (const item of items) {
      const button = document.createElement('button');
      button.textContent = (item.name ? item.name+' · ' : '')+item.email;button.title = 'Ajouter aux destinataires';
      button.onclick = () => {
        dialog.close();if (!draft) startDraft();
        const to = by('to'); const addresses = to.value.split(/[,;]/).map(v=>v.trim()).filter(Boolean);
        if (!addresses.some(a=>a.toLowerCase()===item.email.toLowerCase())) addresses.push(item.email);
        to.value = addresses.join('; ')+'; ';to.focus();
      };
      list.append(button);
    }
  }
  function openPane(name) {
    if (settingsBusy || (dialog.open && !discard())) return;
    if (!dialog.open) dialog.showModal();
    dirty = false;pane = name;status('');
    for (const p of ['sig','group','mail','ai']) {
      by(p+'Pane').hidden = p !== pane;by(p+'Tab').setAttribute('aria-pressed',String(p===pane));
    }
    if (name === 'sig') {
      fillSettings('');runSettings(async()=>{status('Chargement…');await loadSettings();status('');});
    }
    if (name === 'group') {
      by('groups').replaceChildren();runSettings(async()=>{status('Chargement…');listGroups(await rpc('groups'));status('');});
    }
  }
  by('options').onclick = by('manageSig').onclick = () => openPane('sig');
  for (const name of ['sig','group','mail','ai']) by(name+'Tab').onclick = ()=>openPane(name);
  by('reloadGroups').onclick = ()=>openPane('group');
  by('reloadMail').onclick = () => {dialog.close();call('folders');};
  by('sigList').onchange = e => {if (discard()) edit(e.target.value);else e.target.value = editId;};
  by('sigName').oninput = () => {dirty = true;};
  for (const id of ['sigRich','sigValue']) by(id).oninput = () => {bodyChanged = dirty = true;previewSignature();};
  by('reloadSig').onclick = () => {if (discard()) runSettings(async()=>{await loadSettings(editId);status('Signatures rechargées.');});};
  by('saveSig').onclick = () => runSettings(async()=>{
    const name = by('sigName').value.trim(), source = signatureSource();
    if (!name || !source.trim()) {status('Renseigne un nom et le contenu de la signature.');return;}
    const original = signatures.find(s=>s.id === editId);
    const html = !bodyChanged && original?.html ? original.html : safeMarkup(source,'outgoing');
    const plain = !bodyChanged && original?.plain != null ? original.plain : signatureMode === 'plain' ? by('sigValue').value :
      (signatureMode === 'visual' ? by('sigRich').innerText : by('sigPreview').innerText);
    const id = await rpc('saveSignature',{id:editId || null,name,html,plain});
    editId = id;dirty = false;
    try {await loadSettings(id);status('Signature enregistrée sur Carbonio.');}
    catch {status('Signature enregistrée. Recharge la liste pour la mettre à jour.');}
  });
  by('deleteSig').onclick = () => {
    if (!editId || !confirm('Supprimer cette signature du compte Carbonio ?')) return;
    runSettings(async()=>{await rpc('deleteSignature',{id:editId});edit('');await loadSettings('');status('Signature supprimée.');});
  };
  by('saveDefaults').onclick = () => runSettings(async()=>{
    const newId = by('newDefault').value, replyId = by('replyDefault').value;
    await rpc('defaults',{newId,replyId});defaults.newId=newId;defaults.replyId=replyId;
    status('Signatures par défaut enregistrées.');
  });
  function reset() {
    sigVersion++;signatures=[];messageReader.setSignatures([]);defaults={};if (dialog.open) dialog.close();dirty=false;
    for (const r of pending.values()) r.reject(new Error('Session fermée.'));
    pending.clear();
    fillSettings('');by('groups').replaceChildren();
  }
  return {start,close,reset,fetchSignatures,alertPage:(folder,offset)=>rpc('alertPage',{folder,offset})};
})();
