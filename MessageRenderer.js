// Display email markup in its own style tree. Only rebuilt elements enter the live document.
const messageReader = (() => {
  const host = document.getElementById('body');
  const root = host.attachShadow({mode:'open'});
  const names = new Set(('a abbr address article b big blockquote br caption center cite code col colgroup ' +
    'dd del div dl dt em figcaption figure font footer h1 h2 h3 h4 h5 h6 header hr i img ins kbd li ' +
    'main mark ol p pre s section small span strike strong sub sup table tbody td tfoot th thead tr u ul wbr').split(' '));
  const drop = new Set('script style title meta link base object embed iframe svg math form input button textarea select audio video template noscript'.split(' '));
  const properties = new Set(('color background-color font-family font-size font-weight font-style line-height ' +
    'text-align text-decoration text-decoration-line text-decoration-color text-transform text-indent letter-spacing ' +
    'word-spacing white-space overflow-wrap word-break vertical-align border-collapse border-spacing table-layout ' +
    'width max-width height max-height display list-style-type direction').split(' '));
  const baseline = `
    :host {display:block;min-width:0;max-width:100%;isolation:isolate;contain:layout paint;container-type:inline-size}
    .viewport {overflow:auto;max-width:100%;font:400 1rem/1.5 Roboto,Arial,sans-serif;color:#333}
    .plain {white-space:pre-wrap;overflow-wrap:anywhere}
    .letter {overflow-wrap:break-word;line-height:normal}
    .letter :where(img,table,div) {max-width:100%}
    .letter :where(img) {height:auto}
    .letter :where(table img) {max-width:none;height:revert}
    .letter :where(p) {margin:0 0 .75em}
    .letter :where(a) {color:#225ca8;text-decoration:underline}
    .letter :where(blockquote) {border-inline-start:3px solid #cfd5dc;margin:.8em 0;padding-inline-start:1em;color:#555}
    .letter :where(pre) {white-space:pre-wrap}
    .quoted-recipients { margin: .25em 0; overflow-wrap: anywhere; }
    .quoted-recipients summary { color: #225ca8; cursor: pointer; font-family: Arial, sans-serif; font-size: .9rem; }
    .letter :where(th) {text-align:start}
    .letter :where(table) {font-size:inherit}
  `;
  let displayed = null;
  const external = new Map();
  const signatureUrls = new Set();
  let externalAllowed = false;
  const regionalImages = new Map([
    ['/static/custom/mail_trait24v3.png','/theme/mail_trait24v3.png'],
    ['/static/custom/mail_logo24v3.jpg','/theme/mail_logo24v3.jpg'],
    ['/static/custom/logo_clair_2.png','/region-logo.png']
  ]);
  function cssText(style) {
    const safe = document.createElement('span').style;
    for (const key of style) {
      if (!properties.has(key) && !/^(?:margin|padding)(?:-(?:left|right|top|bottom))?$|^border(?:-(?:top|right|bottom|left))?(?:-(?:width|style|color|radius))?$/.test(key))
        continue;
      const value = style.getPropertyValue(key);
      // Support plain CSS values and explicit color functions. Exclude references, escapes and resource functions.
      if (value.length > 240 || /[^\w\s.,#%'"()+/-]/.test(value) ||
          /[()]/.test(value.replace(/(?:rgba?|hsla?)\([\d.,%\s/+\-deg]*\)/gi,''))) continue;
      if (key === 'display' && !/^(?:none|block|inline|inline-block|table|table-cell|table-row)$/.test(value)) continue;
      safe.setProperty(key,value,style.getPropertyPriority(key));
    }
    if (!safe.backgroundColor && style.backgroundColor && !style.backgroundImage.match(/url|image/i))
      safe.backgroundColor = CSS.supports('color',style.backgroundColor) && !/[\\]|var\(/i.test(style.backgroundColor) ? style.backgroundColor : '';
    return safe.cssText;
  }
  function sheetRules(nodes) {
    const rules = [];
    function read(list, nested = false) {
      const result = [];
      for (const rule of list) {
        if (rule.type === CSSRule.MEDIA_RULE && !nested &&
            /^(?:(?:only )?screen and )?\((min|max)-width:\s*\d+(?:\.\d+)?(?:px|em|rem)\)$/i.test(rule.conditionText)) {
          const condition = rule.conditionText.slice(rule.conditionText.indexOf('('));
          result.push('@container ' + condition + '{' + read(rule.cssRules,true) + '}');
        } else if (rule.type === CSSRule.STYLE_RULE && rule.selectorText.length < 500) {
          const selectors = rule.selectorText.split(',').map(s => s.trim()).filter(s => /^[a-z\d_.#* >+-]+$/i.test(s));
          const declarations = cssText(rule.style);
          if (selectors.length && declarations) result.push(selectors.map(s => '.letter ' + s.replace(/\bbody\b/gi,'.mail-body')).join(',') + '{' + declarations + '}');
        }
      }
      return result.join('\n');
    }
    for (const node of nodes) {
      const sheet = new CSSStyleSheet();
      sheet.replaceSync(node.textContent);
      rules.push(read(sheet.cssRules));
    }
    return rules.join('\n');
  }
  function webUrl(raw) {
    try {
      const url = new URL(raw);
      return ['https:','http:'].includes(url.protocol) && !url.username && !url.password && url.hostname !== location.hostname ? url : null;
    } catch {return null;}
  }
  function regionalAsset(url) {
    return url?.origin === 'https://carbonio.cr-reunion.fr' && !url.username && !url.password
      ? regionalImages.get(url.pathname) : undefined;
  }
  function imageReferences(node, editing = false) {
    const keys = ['pnsrc','data-pnsrc','dfsrc','data-src','data-mce-src'];
    if (editing) keys.unshift('data-mail-src');
    const refs = keys.map(key => node.getAttribute(key)?.trim()).filter(Boolean);
    const variants = node.parentElement?.localName === 'picture'
      ? [...node.parentElement.children].filter(child => child.localName === 'source' &&
          (!child.media || window.matchMedia(child.media).matches)) : [];
    for (const element of [...variants,node]) {
      const set = element.getAttribute('srcset') || element.getAttribute('data-srcset') || '';
      // A URL token may contain commas. A trailing comma separates entries without descriptors.
      let pos = 0;
      while (pos < set.length) {
        while (pos < set.length && /[\s,]/.test(set[pos])) pos++;
        const start = pos;
        while (pos < set.length && !/\s/.test(set[pos])) pos++;
        const token = set.slice(start,pos);
        if (!token) break;
        if (token.endsWith(',')) {
          refs.push(token.replace(/,+$/,''));
          continue;
        }
        const comma = set.indexOf(',',pos);
        const end = comma < 0 ? set.length : comma;
        const descriptor = set.slice(pos,end).trim();
        if (!descriptor || /^(?:[1-9]\d*w|(?:\d+|\d*\.\d+)x)$/.test(descriptor)) refs.push(token);
        pos = end + 1;
      }
    }
    refs.push(node.getAttribute('src')?.trim());
    return [...new Set(refs.filter(Boolean))];
  }
  function imageUrl(raw) {
    try {
      const url = new URL(raw,mailOrigin + '/');
      return url.protocol === 'https:' && !url.username && !url.password && url.origin !== location.origin ? url : null;
    } catch {return null;}
  }
  function isRasterData(raw) {
    return /^data:image\/(?:png|jpeg|gif|webp|bmp|avif);base64,[A-Za-z0-9+/=\s]+$/i.test(raw);
  }
  function previewUrl(url) {
    const asset = regional && regionalAsset(url);
    if (asset) return asset;
    if (url.origin === mailOrigin && /^(?:\/(?:service\/)?home\/|\/static\/custom\/|\/service\/preview\/image\/)/.test(url.pathname))
      return '/signature-image?url=' + encodeURIComponent(url.href);
    return url.href;
  }
  function contentId(raw) {
    let value = (raw || '').trim().replace(/^cid:/i,'');
    try {value = decodeURIComponent(value);} catch { /* Literal percent in an ID */ }
    return value.replace(/^<|>$/g,'').trim();
  }
  // Try each sanitized source once, only advancing when the browser cannot decode or load it.
  function tryImages(img, sources, select = () => {}, exhausted = () => {}) {
    const choices = [...new Set(sources)];
    let index = 0;
    function next() {
      if (index === choices.length) {
        img.removeEventListener('error',next);
        exhausted();
        return;
      }
      const src = choices[index++];
      select(src);
      img.src = src;
    }
    img.addEventListener('error',next);
    next();
  }
  function setSignatures(items) {
    signatureUrls.clear();
    for (const item of items) {
      const template = document.createElement('template');
      template.innerHTML = item.html || '';
      for (const img of template.content.querySelectorAll('img')) {
        for (const raw of imageReferences(img)) {
          const url = imageUrl(raw);
          if (url) signatureUrls.add(previewUrl(url));
        }
      }
    }
    for (const [img,entry] of [...external]) offerSources(img,entry.sources,entry.mail);
  }
  function failedImage(img,sources,mail) {
    if (displayed !== mail) return;
    img.hidden = false;
    const host = sources.map(src => {
      try { return new URL(src).hostname; } catch { return ''; }
    }).find(Boolean);
    const reason = host ? 'Image inaccessible sur ' + host :
      sources.some(src => src.startsWith('/signature-image?')) ? 'Image inaccessible sur le serveur Carbonio' :
      'Image intégrée inaccessible';
    img.alt = img.alt ? img.alt + ' · ' + reason : reason;
    by('imageFailure').textContent = reason + '.';
    by('imageFailure').hidden = false;
  }
  function offerSources(img,sources,mail) {
    if (displayed !== mail) return;
    external.delete(img);
    const allowed = sources.filter(src => externalAllowed || signatureUrls.has(src));
    const remaining = sources.filter(src => !allowed.includes(src));
    if (allowed.length) {
      img.hidden = false;
      img.referrerPolicy = 'no-referrer';
      tryImages(img,allowed,undefined,() => remaining.length
        ? offerSources(img,remaining,mail) : failedImage(img,allowed,mail));
    } else if (remaining.length) {
      img.hidden = !img.alt;
      external.set(img,{sources:remaining,mail});
    }
    by('showImages').hidden = external.size === 0;
  }
  function imageSource(from,to,mail) {
    to.alt = from.getAttribute('alt') || '';
    const parts = mail.images || [], local = [], remote = [];
    for (const raw of imageReferences(from)) {
      let part;
      if (/^cid:/i.test(raw)) {
        const id = contentId(raw);
        if (id) part = parts.find(p => contentId(p.cid) === id);
      } else {
        part = parts.find(p => p.location && p.location === raw);
      }
      if (isRasterData(raw)) {local.push(raw); continue;}
      const url = imageUrl(raw);
      if (url?.origin === mailOrigin && /^\/(?:service\/)?home\/~\/?$/.test(url.pathname) &&
          url.searchParams.get('id') === mail.id) {
        part ??= parts.find(p => p.part === url.searchParams.get('part'));
      }
      if (part) {
        to.dataset.mailPart = part.part;
        local.push('/inline/' + encodeURIComponent(mail.id) + '/' + part.part);
        continue;
      }
      if (!url) continue;
      const src = previewUrl(url);
      if (regional && regionalAsset(url)) local.push(src);
      else remote.push(src);
    }
    if (local.length) {
      if (remote.length) {
        to.addEventListener('load',() => {
          if (local.includes(to.getAttribute('src')) && to.naturalWidth === 1 && to.naturalHeight === 1)
            offerSources(to,remote,mail);
        },{once:true});
      }
      tryImages(to,local,undefined,() => remote.length
        ? offerSources(to,remote,mail) : failedImage(to,local,mail));
    } else if (remote.length) offerSources(to,remote,mail);
    else if (imageReferences(from).length) failedImage(to,[],mail);
    return Boolean(local.length || remote.length || to.alt);
  }
  function attributes(from,to) {
    for (const name of ['class','id','title','lang','dir','align','valign','bgcolor','color','face','size','width','height',
        'colspan','rowspan','span','cellpadding','cellspacing','border','scope','start','type','role']) {
      const value = from.getAttribute(name);
      if (value && value.length < 256) to.setAttribute(name,value);
    }
    to.style.cssText = cssText(from.style);
  }
  function copy(parent,source,mail,depth=0) {
    if (depth > 100) return;
    for (const node of source.childNodes) {
      if (node.nodeType === Node.TEXT_NODE) {parent.append(node.textContent);continue;}
      if (node.nodeType !== Node.ELEMENT_NODE || node.namespaceURI !== 'http://www.w3.org/1999/xhtml' || drop.has(node.localName)) continue;
      if (!names.has(node.localName)) {copy(parent,node,mail,depth+1);continue;}
      const el = document.createElement(node.localName);
      attributes(node,el);
      if (el.localName === 'img' && !imageSource(node,el,mail)) {
        if (el.alt) parent.append(el.alt);
        continue;
      }
      if (el.localName === 'a') {
        const url = webUrl(node.getAttribute('href'));
        if (url) {el.href = url.href;el.title = url.href;}
      }
      parent.append(el);
      copy(el,node,mail,depth+1);
    }
  }
  // Quoted mail headers are part of the sender's HTML, not the current message metadata.
  function foldQuotedRecipients(container) {
    const blocks = new Set(['div','p','td','th','blockquote','li']);
    const candidates = [];
    function visit(block) {
      let line = [];
      function flush() {
        if (!line.length) return;
        const text = line.map(entry => entry.text).join('');
        if (/^\s*(?:à|a|to|cc|cci|bcc)\s*:/iu.test(text) &&
            (text.match(/[\w.+%-]+@[\w.-]+\.[\p{L}]{2,}/gu) || []).length >= 2) {
          candidates.push({ first: line[0], last: line.at(-1) });
        }
        line = [];
      }
      function scan(node) {
        if (node.nodeType === Node.TEXT_NODE) {
          const text = node.data;
          let start = 0;
          for (let i = 0; i < text.length; i++) {
            if (text[i] !== '\n') continue;
            if (i > start) line.push({node, start, end:i, text:text.slice(start,i)});
            flush();
            start = i + 1;
          }
          if (start < text.length) line.push({node, start, end:text.length, text:text.slice(start)});
        } else if (node.nodeType === Node.ELEMENT_NODE) {
          if (node.localName === 'br') { flush(); return; }
          if (node !== block && blocks.has(node.localName)) {
            flush();
            visit(node);
            return;
          }
          for (const child of [...node.childNodes]) scan(child);
        }
      }
      scan(block);
      flush();
    }
    visit(container);
    for (const { first, last } of candidates.reverse()) {
      const range = document.createRange();
      range.setStart(first.node, first.start);
      range.setEnd(last.node, last.end);
      const details = document.createElement('details');
      details.className = 'quoted-recipients';
      const summary = document.createElement('summary');
      summary.textContent = 'Afficher les destinataires de ce message';
      const content = document.createElement('span');
      content.append(range.extractContents());
      details.append(summary, content);
      range.insertNode(details);
      details.addEventListener('toggle', () => {
        summary.textContent = details.open ? 'Masquer les destinataires de ce message' : 'Afficher les destinataires de ce message';
      });
    }
  }
  root.addEventListener('click',event => {
    const link = event.target.closest?.('a[href]');
    if (!link) return;
    event.preventDefault();
    if (event.isTrusted && displayed) call('openLink',{url:link.href});
  });
  root.addEventListener('auxclick',event => event.preventDefault());
  function clear() {root.replaceChildren();external.clear();externalAllowed = false;displayed = null;by('showImages').hidden = by('imageFailure').hidden = true;}
  function show(mail) {
    clear();
    displayed = mail;
    const style = document.createElement('style'); style.textContent = baseline;
    const viewport = document.createElement('div');viewport.className = 'viewport';
    const letter = document.createElement('div');
    if (mail.html) {
      const detached = document.implementation.createHTMLDocument('');
      detached.documentElement.innerHTML = mail.html;
      style.textContent += sheetRules(detached.querySelectorAll('style'));
      letter.className = 'letter';
      const inner = document.createElement('div');
      attributes(detached.body,inner);
      inner.classList.add('mail-body');
      copy(inner,detached.body,mail);
      letter.append(inner);
    }
    if (!mail.html || (!letter.textContent.trim() && !letter.querySelector('img'))) {
      letter.className = 'plain';letter.textContent = mail.content || '';
    }
    foldQuotedRecipients(letter);
    const rendered = new Set([...letter.querySelectorAll('img[data-mail-part]')].map(img => img.dataset.mailPart));
    for (const part of mail.images || []) {
      if (!part.standalone || rendered.has(part.part)) continue;
      const img = document.createElement('img');
      img.alt = 'Image du message';
      img.src = '/inline/' + encodeURIComponent(mail.id) + '/' + part.part;
      letter.append(document.createElement('br'),img);
    }
    viewport.append(letter);root.append(style,viewport);
    by('showImages').hidden = external.size === 0;
  }
  function loadImages() {
    externalAllowed = true;
    for (const [img,entry] of [...external]) offerSources(img,entry.sources,entry.mail);
  }
  return {show,clear,setSignatures,loadImages,cssText,tryImages,imageReferences,imageUrl,isRasterData,previewUrl};
})();
