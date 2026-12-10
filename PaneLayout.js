// Store divider positions relative to the available space so resizing the window
// does not overwrite the layout chosen on a larger screen.
(() => {
  const app = document.getElementById('app');
  const columns = app.querySelector('.columns');
  const folderSplit = document.getElementById('folderSplit');
  const listSplit = document.getElementById('listSplit');
  const key = 'carbonio.panes.v1';
  const sizes = {};
  let drag = null;

  try {
    const saved = JSON.parse(localStorage.getItem(key));
    for (const field of ['folder','listEnd','composeFolder']) {
      const n = saved?.[field];
      if (Number.isFinite(n) && n > 0 && n < 1) sizes[field] = n;
    }
  } catch { /* Defaults also work when storage is unavailable. */ }

  function save() {
    try {localStorage.setItem(key,JSON.stringify(sizes));} catch { /* Keep the in-memory layout. */ }
  }
  const clamp = (value,min,max) => Math.min(Math.max(value,min),max);
  function range(bar,current,min,max) {
    bar.setAttribute('aria-valuenow',Math.round(current));
    bar.setAttribute('aria-valuemin',Math.round(min));
    bar.setAttribute('aria-valuemax',Math.round(max));
    bar.setAttribute('aria-valuetext',Math.round(current)+' pixels');
  }

  function layout() {
    const width = columns.clientWidth;
    if (!width) return;
    const composing = app.classList.contains('composing');
    const space = width - folderSplit.offsetWidth * (composing ? 1 : 2);
    if (space <= 0) return;
    const field = composing ? 'composeFolder' : 'folder';
    const scale = Math.min(1,space/(composing ? 440 : 614));
    const minFolder = Math.floor(128*scale);
    const minList = composing ? 0 : Math.floor(226*scale);
    const minRight = Math.floor((composing ? 312 : 260)*scale);
    const defaultFolder = composing ? clamp(width*.18,150,265) : width<=950 ? 155 : clamp(width*.19,206,314);
    const defaultList = width<=950 ? Math.max(218,width*.34) : Math.max(255,width*.35);
    const end = composing ? space : clamp(sizes.listEnd == null ? defaultFolder+defaultList : sizes.listEnd*space,
      minFolder+minList,space-minRight);
    const maxFolder = composing ? space-minRight : end-minList;
    const folder = clamp(sizes[field] == null ? defaultFolder : sizes[field]*space,minFolder,maxFolder);
    columns.style.setProperty('--folder-width',folder+'px');
    range(folderSplit,folder,minFolder,maxFolder);
    if (!composing) {
      columns.style.setProperty('--list-width',(end-folder)+'px');
      range(listSplit,end-folder,minList,space-minRight-folder);
    }
    return {space,field,folder,end,minFolder,maxFolder,minEnd:folder+minList,maxEnd:space-minRight};
  }

  function move(bar,position) {
    const box = layout();
    if (!box) return;
    if (bar === folderSplit) sizes[box.field] = clamp(position,box.minFolder,box.maxFolder)/box.space;
    else {
      // Keep the first divider still, including when a narrow window had clamped it.
      sizes.folder = box.folder/box.space;
      sizes.listEnd = clamp(position,box.minEnd,box.maxEnd)/box.space;
    }
    layout();
  }

  for (const bar of [folderSplit,listSplit]) {
    bar.title = 'Glisser pour ajuster · Double-cliquer pour rétablir les largeurs';
    bar.addEventListener('pointerdown', e => {
      if (!e.isPrimary || e.button !== 0 || drag) return;
      const box = layout();
      if (!box) return;
      e.preventDefault();
      bar.focus({preventScroll:true});
      drag = {id:e.pointerId,x:e.clientX,start:bar===folderSplit ? box.folder : box.end};
      bar.setPointerCapture(e.pointerId);
      bar.classList.add('moving');columns.classList.add('dragging');
    });
    function update(e) {
      if (drag?.id === e.pointerId && bar.hasPointerCapture(e.pointerId) && (e.clientX !== drag.x || drag.moved)) {
        drag.moved = true;
        move(bar,drag.start+e.clientX-drag.x);
      }
    }
    bar.addEventListener('pointermove',update);
    bar.addEventListener('pointerup',update);
    bar.addEventListener('lostpointercapture', e => {
      if (drag?.id !== e.pointerId) return;
      if (drag.moved) save();
      drag = null;bar.classList.remove('moving');columns.classList.remove('dragging');
    });
    bar.addEventListener('dblclick', () => {
      if (app.classList.contains('composing')) delete sizes.composeFolder;
      else {delete sizes.folder;delete sizes.listEnd;}
      layout();save();
    });
    bar.addEventListener('keydown', e => {
      if (!['ArrowLeft','ArrowRight','Home','End'].includes(e.key)) return;
      const box = layout();
      if (!box) return;
      e.preventDefault();
      const position = bar===folderSplit ? box.folder : box.end;
      const step = e.shiftKey ? 40 : 10;
      const targets = {ArrowLeft:position-step,ArrowRight:position+step,Home:0,End:box.space};
      move(bar,targets[e.key]);save();
    });
  }
  new ResizeObserver(layout).observe(columns);
  new MutationObserver(layout).observe(app,{attributes:true,attributeFilter:['class','hidden']});
  layout();
})();
