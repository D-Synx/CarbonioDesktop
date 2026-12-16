let catalog;
const stop = new Set('bonjour merci pour avec dans nous vous votre notre mail ecrire rediger demande demander souhaite besoin faire sujet message concernant personne service repondre envoyer salut cordialement'.split(' '));
function words(text) {
  return new Set(text.toLowerCase().normalize('NFD').replace(/\p{M}/gu,'')
    .replace(/n\s*\+\s*([1-4])/g,'niveau$1').split(/[^a-z0-9]+/)
    .filter(word => word.length > 2 && !stop.has(word)).map(word => word.length > 4 ? word.replace(/s$/,'') : word));
}
export function selectExample(items, instruction, draft) {
  const keys = words(instruction + ' ' + draft);
  const hits = text => [...words(text)].filter(word => keys.has(word)).length;
  let best, highest = 0, tied = false;
  for (const item of items) {
    const title = hits(item.cas+' '+item.objet);
    const score = title ? title * 4 + hits(item.destinataire) * 2 + hits(item.message) : 0;
    if (score > highest) { highest = score; best = item; tied = false; }
    else if (score === highest) tied = true;
  }
  return !tied && highest >= 6 ? best : undefined;
}
export async function writingExample(instruction, draft) {
  try {
    catalog ??= fetch('/ai/mail-types.fr.json').then(response => {
      if (!response.ok) throw Error();
      return response.json();
    });
    return selectExample(await catalog, instruction, draft);
  } catch { catalog = undefined; }
}
