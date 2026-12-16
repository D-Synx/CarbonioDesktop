(() => {
  const dialog = by('mailTemplates');
  const search = by('mailTemplateSearch');
  const category = by('mailTemplateCategory');
  const results = by('mailTemplateResults');
  const count = by('mailTemplateCount');
  const preview = by('mailTemplatePreview');
  const insert = by('insertMailTemplate');
  let catalog;
  let selected;
  const favoriteKey = 'carbonio.mail-template-favorites.v1';
  let favorites;
  try { favorites = new Set(JSON.parse(localStorage.getItem(favoriteKey) || '[]').map(String)); }
  catch { favorites = new Set(); }

  const synonyms = [
    ['conge', 'vacance', 'repos'],
    ['devis', 'chiffrage', 'tarif', 'prix'],
    ['livraison', 'colis', 'expedition'],
    ['materiel', 'equipement', 'appareil'],
    ['reunion', 'visio', 'visioconference'],
    ['document', 'fichier', 'piece'],
    ['maladie', 'malade', 'arret'],
    ['collaborateur', 'collegue'],
    ['superieur', 'hierarchie', 'responsable']
  ];
  const normalize = value => value.toLocaleLowerCase('fr').normalize('NFD')
    .replace(/\p{M}/gu, '').replace(/n\s*\+\s*([1-4])/g, 'niveau$1');
  const words = value => normalize(value).split(/[^a-z0-9]+/).filter(Boolean);
  function score(item, query) {
    const title = words(item.cas + ' ' + item.objet);
    const rest = words(item.rubrique + ' ' + item.destinataire + ' ' + item.message);
    let total = 0;
    for (const word of query) {
      const group = synonyms.find(group => group.some(alias => alias.startsWith(word) || word.startsWith(alias)));
      const candidates = group || [word];
      const matches = text => text.some(token => candidates.some(candidate =>
        token.startsWith(candidate) || (candidate.length >= 4 && token.length >= 4 && candidate.startsWith(token))));
      if (matches(title)) total += 4;
      else if (matches(rest)) total += 1;
    }
    return total;
  }
  function showSelection() {
    selected = catalog?.find(item => String(item.id) === results.value);
    preview.hidden = !selected;
    insert.disabled = !selected;
    by('toggleMailTemplateFavorite').textContent = selected && favorites.has(String(selected.id))
      ? 'Retirer des favoris' : 'Ajouter aux favoris';
    by('mailTemplateSubject').textContent = selected ? 'Objet proposé · ' + selected.objet : '';
    by('mailTemplateText').textContent = selected?.message || '';
  }
  function render() {
    const query = words(search.value);
    const matches = catalog
      .filter(item => (!category.value || item.rubrique === category.value) && (!by('mailTemplateFavoritesOnly').checked || favorites.has(String(item.id))))
      .map(item => ({ item, score: score(item, query) }))
      .filter(entry => !query.length || entry.score > 0)
      .sort((a, b) => b.score - a.score || a.item.cas.localeCompare(b.item.cas, 'fr'));
    results.replaceChildren();
    for (const { item } of matches)
      results.add(new Option((favorites.has(String(item.id)) ? '★ ' : '') + item.cas + ' · ' + item.rubrique, item.id));
    if (matches.length) results.selectedIndex = 0;
    count.textContent = matches.length + (matches.length > 1 ? ' modèles proposés' : ' modèle proposé');
    showSelection();
  }
  by('openMailTemplates').onclick = async () => {
    dialog.showModal();
    search.focus();
    if (catalog) { render(); return; }
    count.textContent = 'Chargement des modèles…';
    try {
      const response = await fetch('/ai/mail-types.fr.json');
      if (!response.ok) throw new Error('Impossible de charger les modèles.');
      catalog = await response.json();
      for (const name of new Set(catalog.map(item => item.rubrique)))
        category.add(new Option(name, name));
      render();
    } catch (error) {
      count.textContent = 'Impossible de charger les modèles. Réessaie.';
    }
  };
  by('closeMailTemplates').onclick = () => dialog.close();
  search.oninput = () => { if (catalog) render(); };
  category.onchange = () => { if (catalog) render(); };
  results.onchange = showSelection;
  by('mailTemplateFavoritesOnly').onchange = () => { if (catalog) render(); };
  by('toggleMailTemplateFavorite').onclick = () => {
    if (!selected) return;
    const id = String(selected.id);
    if (favorites.has(id)) favorites.delete(id); else favorites.add(id);
    try { localStorage.setItem(favoriteKey, JSON.stringify([...favorites])); } catch {}
    render();
  };
  insert.onclick = () => {
    if (!selected || !draft) return;
    const body = by('draftBody');
    const subject = by('draftSubject');
    const text = body.innerText.trim() ? '\n\n' + selected.message : selected.message;
    if (!subject.value.trim()) subject.value = selected.objet;
    dialog.close();
    body.focus();
    const range = document.createRange();
    range.selectNodeContents(body);
    range.collapse(false);
    const selection = getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
    document.execCommand('insertText', false, text);
  };
})();
