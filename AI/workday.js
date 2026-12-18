const dateKey = (date = new Date()) => date.toLocaleDateString('sv-SE');
const cut = (value, size) => String(value ?? '').replace(/\s+/g, ' ').trim().slice(0, size);
const words = value => new Set((value.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().match(/[\p{L}\p{N}]{4,}/gu) || [])
  .filter(word => !['avec','dans','pour','travail','rappel','bonjour','merci','votre','objet','suite','cette'].includes(word)));

export function createWorkday(api) {
  const panel = document.getElementById('workdayPanel');
  const popup = document.getElementById('workdayPopup');
  const form = panel.querySelector('form');
  let state = {}, accountVersion = 0, running = false, configVersion = 0;
  let nextPoll = 0, inboxCursor = 0, signature = '', error = '';
  const checked = new Set();

  function save() { return api.save('workday', state); }
  function button(label, handler) {
    const node = document.createElement('button');
    node.type = 'button';
    node.textContent = label;
    node.onclick = async () => {
      try { await handler(); }
      catch (err) { error = err.message; render(); }
    };
    return node;
  }
  function paragraph(target, value) {
    const node = document.createElement('p');
    node.textContent = value;
    target.append(node);
  }
  const bubble = document.getElementById('workdayBubble');
  const countdown = popup.querySelector('progress');
  const pending = new Map();
  const presented = new Set();
  const idleDelay = 45000, recentActivity = 8000, displayDuration = 15000, expiry = 5 * 60000;
  let lastActivity = performance.now(), activityObserved = false, visibleSince = 0, lastPresentation = -Infinity;

  function closePopup() {
    bubble.hidden = true;
    popup.hidden = true;
  }
  function canPresent() {
    return !document.hidden && document.hasFocus() && api.canPresent();
  }
  function showNextAlert(now = performance.now()) {
    if (!canPresent() || !state.attentionAlerts) {
      closePopup();
      lastActivity = now;
      return;
    }
    const age = now - visibleSince;
    if (!popup.hidden) {
      countdown.value = Math.max(0, displayDuration - age);
      if (age >= displayDuration) closePopup();
      return;
    }
    if (!bubble.hidden) {
      if (age >= 8000 || now - lastActivity >= idleDelay) closePopup();
      return;
    }
    for (const [id, item] of pending) {
      if (now >= item.expires || (item.entry.messageId && !api.eligible(item.entry)) ||
          item.entry.reminders?.every(api.reminderHidden)) pending.delete(id);
    }
    if (now - lastPresentation < 60000) return;
    const inactiveFor = now - lastActivity;
    const idle = inactiveFor >= idleDelay;
    if (!idle && (!activityObserved || inactiveFor > recentActivity)) return;
    const item = [...pending.values()].filter(item => !idle || item.urgent)
      .sort((a,b) => Number(b.urgent) - Number(a.urgent))[0];
    if (!item) return;
    pending.delete(item.entry.id);
    presented.add(item.entry.id);
    if (presented.size > 200) presented.delete(presented.values().next().value);
    visibleSince = lastPresentation = now;
    if (idle) {
      countdown.value = displayDuration;
      popup.hidden = false;
    } else bubble.hidden = false;
  }
  function queueAlert(entry, urgent, lifetime = expiry) {
    if (lifetime <= 0 || !state.attentionAlerts || presented.has(entry.id) || pending.has(entry.id)) return;
    if (pending.size >= 30) pending.delete(pending.keys().next().value);
    pending.set(entry.id, { entry, urgent, expires:performance.now() + Math.min(expiry,lifetime) });
    showNextAlert();
  }
  function onActivity() {
    const now = performance.now();
    const wasCenter = !popup.hidden;
    activityObserved = true;
    lastActivity = now;
    if (wasCenter) closePopup();
    else showNextAlert(now);
  }
  let previousPointer;
  document.addEventListener('pointermove', event => {
    if (previousPointer && previousPointer.x === event.clientX && previousPointer.y === event.clientY) return;
    previousPointer = { x:event.clientX, y:event.clientY };
    onActivity();
  }, { passive:true });
  document.addEventListener('pointerdown', event => {
    if (!popup.contains(event.target)) onActivity();
  }, true);
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && (!popup.hidden || !bubble.hidden)) closePopup();
    else onActivity();
  });
  document.addEventListener('visibilitychange', () => { lastActivity = performance.now(); activityObserved = false; closePopup(); });
  for (const event of ['blur','focus']) window.addEventListener(event, () => {
    lastActivity = performance.now();
    activityObserved = false;
    closePopup();
  });
  for (const control of [bubble, popup.querySelector('button')])
    control.onclick = () => { closePopup(); pending.clear(); api.navigate(); };
  setInterval(() => {
    if (pending.size || !popup.hidden || !bubble.hidden) showNextAlert();
  }, 200);

  function journalRow(target, entry) {
    paragraph(target, entry.subject || entry.message);
    if (entry.reason) paragraph(target, entry.reason);
    if (entry.messageId) target.append(
      button('Ouvrir le mail', () => api.open(entry)),
      button('Préparer une réponse', () => api.discuss(entry))
    );
    target.append(button('Écouter', () => api.speak(entry.message)));
    const vote = state.feedback?.[entry.id]?.vote;
    for (const [label, value] of [['M’intéresse', 'yes'], ['Pas pertinent', 'no'], ['Annuler le retour', '']]) {
      if (!value && !vote) continue;
      const control = button(label, async () => {
        state.feedback ??= {};
        if (value) state.feedback[entry.id] = { vote:value, subject:entry.subject || entry.message };
        else delete state.feedback[entry.id];
        const ids = Object.keys(state.feedback);
        for (const id of ids.slice(0, Math.max(0, ids.length - 60))) delete state.feedback[id];
        signature = '';
        await save();
        closePopup();
        render();
      });
      if (value) control.setAttribute('aria-pressed', String(vote === value));
      target.append(control);
    }
  }
  function render() {
    if (!panel.isConnected) return;
    const digest = panel.querySelector('#workdayDigest');
    digest.textContent = error || (running ? 'Analyse locale en cours…' : state.digest || 'Aucune synthèse pour le moment.');
    const log = panel.querySelector('#workdayJournal');
    log.replaceChildren();
    const learning = panel.querySelector('#workdayLearning');
    learning.textContent = Object.values(state.feedback || {}).length
      ? 'Les retours du journal orientent les prochaines alertes. Tu peux les modifier ou les annuler.'
      : 'Les retours « M’intéresse » et « Pas pertinent » orienteront les prochaines alertes.';
    for (const entry of (state.journal || []).filter(e => !e.messageId || api.eligible(e)).slice(0, 20)) {
      const row = document.createElement('article');
      log.append(row);
      journalRow(row, entry);
    }
  }
  function loadForm() {
    form.elements.attentionAlerts.checked = !!state.attentionAlerts;
    form.elements.enabled.checked = !!state.enabled;
    form.elements.context.value = state.context || '';
    form.elements.model.value = state.model || 'local';
  }
  function reset(saved, version) {
    accountVersion = version;
    state = saved || {};
    nextPoll = 0;
    inboxCursor = 0;
    signature = '';
    error = '';
    checked.clear();
    pending.clear();
    presented.clear();
    lastActivity = performance.now();
    lastPresentation = -Infinity;
    activityObserved = false;
    closePopup();
    loadForm();
    render();
  }
  form.onsubmit = async event => {
    event.preventDefault();
    state.enabled = form.elements.enabled.checked;
    state.attentionAlerts = form.elements.attentionAlerts.checked;
    pending.clear();
    closePopup();
    state.context = form.elements.context.value.trim();
    state.model = form.elements.model.value;
    configVersion++;
    nextPoll = 0;
    signature = '';
    if (!state.enabled) closePopup();
    try { await save(); }
    catch (err) { error = err.message; }
    render();
    void refresh();
  };
  panel.querySelector('#workdayRefresh').onclick = () => { signature = ''; nextPoll = 0; void refresh(); };
  async function remember(entry) {
    state.journal = [entry, ...(state.journal || []).filter(row => row.id !== entry.id)].slice(0, 60);
    render();
    await save();
  }
  function reminder(message, reminders) {
    const entry = { id:JSON.stringify(['reminder',dateKey(),...reminders.map(row=>row.identity)]), message, reminders:reminders.map(({identity,legacyKeys,when})=>({identity,legacyKeys,when})) };
    const end = Math.max(...reminders.map(row=>new Date(row.when).getTime()));
    const urgent = reminders.some(row => api.urgentReminder(row) || new Date(row.when).getTime() - Date.now() <= 15 * 60000);
    queueAlert(entry, urgent, Math.max(0, end - Date.now() + 30000));
    if (api.ready()) void remember(entry).catch(err => { error = err.message; render(); });
  }
  async function refresh() {
    if (!state.enabled || running || !api.ready() || api.busy() || Date.now() < nextPoll) return;
    const version = accountVersion, config = configVersion;
    const current = () => version === accountVersion && config === configVersion && state.enabled;
    nextPoll = Date.now() + 120000;
    running = true;
    error = '';
    render();
    try {
      const today = dateKey();
      const folders = api.folders();
      const foldersToCheck = folders.slice(inboxCursor, inboxCursor + 3);
      inboxCursor = inboxCursor + 3 >= folders.length ? 0 : inboxCursor + 3;
      let remaining = 8;
      for (const folder of foldersToCheck) {
        if (!current()) return;
        let page;
        try { page = await api.page(folder.id); }
        catch (err) {
          if (current()) error = 'Lecture de certains dossiers impossible. ' + err.message;
          continue;
        }
        for (const mail of page.messages) {
          if (!current()) return;
          const row = { ...mail, folderId:mail.folderId || folder.id, messageId:mail.id };
          if (!row.id || !api.eligible(row) || dateKey(new Date(row.date)) !== today || checked.has(row.id)) continue;
          if (!api.known(row.id)) {
            if (!remaining) break;
            remaining--;
            await api.classify(row, current);
          }
          if (!current()) return;
          checked.add(row.id);
          if (checked.size > 2000) checked.delete(checked.values().next().value);
        }
      }

      const feedback = Object.values(state.feedback || {});
      const interests = words((state.context || '') + ' ' + feedback.filter(row => row.vote === 'yes').map(row => row.subject).join(' '));
      const muted = new Set(feedback.filter(row => row.vote === 'no').map(row => row.subject.toLocaleLowerCase('fr')));
      const highs = api.high().filter(api.eligible);
      const reminders = api.reminders().filter(api.eligible).slice(0, 8);
      const notified = new Set(state.notified?.day === today ? state.notified.ids : []);
      const candidates = highs.filter(row => dateKey(new Date(row.date)) === today && !notified.has(row.id) &&
        !muted.has((row.subject || '').toLocaleLowerCase('fr')) &&
        [...words((row.subject || '') + ' ' + (row.content || ''))].some(word => interests.has(word))).slice(0, 5);
      const compact = state.model !== 'chocolatine';
      const context = cut(state.context, compact ? 450 : 2400);
      const inputs = {
        date:today, contexte:context,
        priorites:highs.slice(0, compact ? 4 : 10).map(row => cut(row.subject, compact ? 65 : 140)),
        rappels:reminders.slice(0, compact ? 3 : 8).map(row => ({heure:row.when, sujet:cut(row.subject, compact ? 65 : 120)})),
        nouveaux:candidates.slice(0, compact ? 3 : 5).map((row, i) => ({numero:i+1,sujet:cut(row.subject,compact ? 65 : 140),extrait:cut(row.content,compact ? 45 : 100)})),
        retours:feedback.slice(compact ? -2 : -8).map(row=>({avis:row.vote,sujet:cut(row.subject,compact ? 50 : 90)}))
      };
      const key = JSON.stringify([state.model, inputs]);
      if (key === signature) return;
      if (!inputs.priorites.length && !inputs.rappels.length) {
        state.digest = 'Aucun rappel ni mail de priorité haute à signaler.';
        await save();
        signature = key;
        return;
      }
      const result = await api.analyze(state.model, inputs);
      if (!current()) return;
      const lines = result.trim().split(/\r?\n/);
      const chosen = Number(lines[0].match(/^ALERTE\s*[:=]\s*([0-5])\s*$/i)?.[1]);
      const row = inputs.nouveaux.some(item=>item.numero===chosen) ? candidates[chosen - 1] : null;
      state.digest = cut(lines.filter(line => !/^ALERTE\s*[:=]/i.test(line)).join(' '), 1200) || 'Synthèse indisponible.';
      signature = key;
      if (row && api.eligible(row)) {
        const subject = row.subject || 'Mail sans objet';
        const entry = { id:'mail:'+row.id, messageId:row.id, folderId:row.folderId, address:row.address,
          subject, message:'Mail prioritaire. '+subject, reason:state.digest };
        notified.add(row.id);
        state.notified = { day:today, ids:[...notified].slice(-150) };
        await remember(entry);
        if (!current() || !api.eligible(row)) return;
        queueAlert(entry, true);
        reactMascot('urgent', 'suggestion:' + row.id);
        if (!state.attentionAlerts && api.audio()) void api.speak(entry.message).catch(err => { error = err.message; render(); });
      } else await save();
    } catch (err) {
      if (current()) error = err.message;
    } finally {
      running = false;
      render();
    }
  }
  return {reset, render, refresh, reminder, closePopup,
    opened() { closePopup(); pending.clear(); },
    attentionEnabled:()=>!!state.attentionAlerts};
}
