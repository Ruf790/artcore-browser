// The drop-down panels: "…" menu, favorites, history, downloads, site info, add to favorites, address suggestions,
// tab menus. The program shows this page in a pop-up window over the page and gives it the kind and the data.
(function () {
  'use strict';
  const box = document.getElementById('box');
  const send = acb.send, t = acb.t, esc = acb.esc;
  let kind = '', data = {};

  function size() {
    requestAnimationFrame(function () {
      const r = box.getBoundingClientRect();
      send('size', { w: Math.ceil(r.width) + 24, h: Math.ceil(r.height) + 18 });
    });
  }

  function item(icon, text, attrs, kbd) {
    return '<a class="dropdown-item" href="#" ' + (attrs || '') + '><i class="' + icon + '"></i>' + esc(text)
      + (kbd ? '<span class="kbd">' + esc(kbd) + '</span>' : '') + '</a>';
  }
  const hr = '<div class="dropdown-divider"></div>';
  const dis = ' style="opacity:.45;pointer-events:none"';

  // ------------------------------------------------------------------ "…" menu

  function menu() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '340px';
    box.innerHTML =
      item('fas fa-plus', t('menu.newTab'), 'data-c="newTab"', 'Ctrl+T') +
      item('far fa-window-maximize', t('menu.newWindow'), 'data-c="newWindow"', 'Ctrl+N') +
      item('fas fa-user-secret', t('menu.newPrivate'), 'data-c="newPrivate"', 'Ctrl+Shift+N') + hr +
      '<div class="px-3 py-1 d-flex align-items-center gap-2"><i class="fas fa-magnifying-glass-plus muted" style="width:18px"></i>' + esc(t('menu.zoom')) +
      '<div class="btn-group btn-group-sm ms-auto"><button class="btn btn-outline-secondary" data-c="zoom" data-step="-1"><i class="fas fa-minus"></i></button>' +
      '<button class="btn btn-outline-secondary" data-c="zoom" data-step="0" style="width:58px">' + (data.zoom || 100) + '%</button>' +
      '<button class="btn btn-outline-secondary" data-c="zoom" data-step="1"><i class="fas fa-plus"></i></button></div>' +
      '<button class="btn btn-sm btn-outline-secondary" data-c="fullscreen" title="' + esc(t('menu.fullscreen')) + '"><i class="fas fa-expand"></i></button></div>' + hr +
      item('far fa-bookmark', t('menu.favorites'), 'data-c="flyout" data-k="favorites"', 'Ctrl+Shift+O') +
      item('fas fa-clock-rotate-left', t('menu.history'), 'data-c="flyout" data-k="history"', 'Ctrl+H') +
      item('fas fa-download', t('menu.downloads'), 'data-c="flyout" data-k="downloads"', 'Ctrl+J') + hr +
      item('fas fa-print', t('menu.print'), 'data-c="print"', 'Ctrl+P') +
      item('fas fa-camera', t('menu.capture'), 'data-c="flyout" data-k="capture"', 'Ctrl+Shift+S') +
      item('fas fa-book-open', t('menu.reader'), 'data-c="reader"' + (data.canRead ? '' : dis), 'F9') +
      item('fas fa-language', t('menu.translate'), 'data-c="flyout" data-k="translate"' + (data.web ? '' : dis)) +
      item('fas fa-circle-play', t('menu.media'), 'data-c="flyout" data-k="media"' + (data.web ? '' : dis)) +
      item('fas fa-magnifying-glass', t('menu.find'), 'data-c="find"', 'Ctrl+F') +
      item('fas fa-code', t('menu.devtools'), 'data-c="devtools"', 'F12') + hr +
      item('fas fa-key', t('menu.passwords'), 'data-c="settings" data-s="passwords"') +
      item('fas fa-gear', t('menu.settings'), 'data-c="settings"') +
      item('fas fa-circle-info', t('menu.about'), 'data-c="about"') + hr +
      item('fas fa-power-off', t('menu.exit'), 'data-c="exit"');
  }

  // ------------------------------------------------------------------ tab menus

  let tabQuery = '';
  function tabactions() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '360px';
    const d = data;
    box.innerHTML =
      '<div class="px-3 pb-2"><div class="input-group input-group-sm"><span class="input-group-text"><i class="fas fa-magnifying-glass"></i></span>' +
      '<input class="form-control" id="tq" spellcheck="false" placeholder="' + esc(t('tabs.search', (d.tabs || []).length)) + '" value="' + esc(tabQuery) + '"></div></div>' +
      '<div id="tabRest"></div>';
    const q = document.getElementById('tq');
    q.oninput = function () { tabQuery = q.value; tabRest(); size(); };
    q.onkeydown = function (e) {
      if (e.key === 'Enter') { const first = document.querySelector('#tabRest [data-cmd="go"]'); if (first) first.click(); }
    };
    setTimeout(function () { q.focus(); }, 30);
    tabRest();
  }

  function tabRest() {
    const d = data;
    const rest = document.getElementById('tabRest');
    const ql = tabQuery.trim().toLowerCase();
    if (ql) {
      const found = (d.tabs || []).filter(function (x) { return x.title.toLowerCase().indexOf(ql) >= 0 || x.url.toLowerCase().indexOf(ql) >= 0; });
      rest.innerHTML = '<div class="scroll" style="max-height:420px">' + (found.length ? found.map(function (x) {
        return '<a class="dropdown-item' + (x.active ? ' active' : '') + '" href="#" data-c="tabs" data-cmd="go" data-id="' + x.id + '" title="' + esc(x.url) + '">' +
          acb.icon(x.favicon, x.title, x.url, 16) + '<span class="text-truncate"' + (x.asleep ? ' style="opacity:.6"' : '') + '>' + esc(x.title) + '</span>' +
          (x.asleep ? '<i class="fas fa-moon ms-auto" title="' + esc(t('sleep.asleep')) + '"></i>' : '') + '</a>';
      }).join('') : '<div class="px-3 py-2 small muted">' + esc(t('fav.nothing')) + '</div>') + '</div>';
      return;
    }
    const closed = d.closed || [];
    const sets = d.sets || [];
    rest.innerHTML =
      item('fas fa-table-columns', t(d.vertical ? 'tabs.horizontal' : 'tabs.vertical'), 'data-c="toggleVertical"', 'Ctrl+Shift+,') +
      item('fas fa-rotate-left', t('tabs.reopen'), 'data-c="reopen"', 'Ctrl+Shift+T') +
      item('far fa-star', t('tabs.addAllFav'), 'data-c="addAllFav"') + hr +
      item('fas fa-moon', t('sleep.others'), 'data-c="tabs" data-cmd="sleepOthers"' + (d.awake ? '' : dis), d.asleep ? t('sleep.count', d.asleep) : '') +
      item('far fa-clone', t('tabs.closeDupes'), 'data-c="tabs" data-cmd="closeDuplicates"' + (d.dupes ? '' : dis), d.dupes ? String(d.dupes) : '') +
      item('fas fa-layer-group', t('sets.save'), 'data-c="tabs" data-cmd="saveSet"') +
      (sets.length ? '<div class="px-3 pt-2 pb-1 small muted">' + esc(t('sets.title')) + '</div>' + sets.map(function (x) {
        return '<div class="dropdown-item" data-c="tabs" data-cmd="openSet" data-set="' + esc(x.id) + '" title="' + esc(t('sets.open')) + '"><i class="fas fa-folder-tree"></i>' +
          '<span class="text-truncate flex-grow-1">' + esc(x.name) + '</span><span class="kbd">' + esc(t('grp.count', x.count)) + '</span>' +
          '<button class="tb-btn" data-c="tabs" data-cmd="removeSet" data-set="' + esc(x.id) + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></div>';
      }).join('') : '') + hr +
      '<div class="px-3 pb-1 small muted">' + esc(t('tabs.recentlyClosed')) + '</div>' +
      (closed.length ? closed.map(function (c, i) {
        return '<a class="dropdown-item" href="#" data-c="reopen" data-i="' + i + '" title="' + esc(c.url) + '">' + acb.icon(c.favicon, c.title, c.url, 16)
          + '<span class="text-truncate">' + esc(c.title || c.url) + '</span></a>';
      }).join('') : '<div class="px-3 pb-2 small muted">' + esc(t('tabs.noneClosed')) + '</div>');
  }

  function tabmenu() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '290px';
    const d = data;
    function c(cmd, icon, key, enabled, kbd) {
      return item(icon, t(key), 'data-c="tabCmd" data-cmd="' + cmd + '"' + (enabled === false ? ' style="opacity:.45;pointer-events:none"' : ''), kbd);
    }
    box.innerHTML =
      c('newRight', 'fas fa-plus', 'tabm.newRight') +
      c('reload', 'fas fa-rotate-right', 'nav.refresh') +
      c('duplicate', 'far fa-copy', 'tabm.duplicate') +
      c('pin', d.pinned ? 'fas fa-thumbtack-slash' : 'fas fa-thumbtack', d.pinned ? 'tabm.unpin' : 'tabm.pin') +
      c('mute', d.muted ? 'fas fa-volume-high' : 'fas fa-volume-xmark', d.muted ? 'tabm.unmute' : 'tabm.mute') +
      c('sleep', 'fas fa-moon', 'sleep.tab', d.canSleep) + hr +
      (d.pinned ? '' : c('newGroup', 'fas fa-layer-group', 'grp.newGroup') +
        (d.groups || []).map(function (g) {
          return '<a class="dropdown-item" href="#" data-c="tabCmd" data-cmd="toGroup" data-gid="' + esc(g.id) + '"><span class="gsw-dot" style="background:' + g.color + '"></span>' +
            esc(t('grp.addTo', g.title || t('grp.unnamed'))) + '</a>';
        }).join('') +
        (d.group ? c('ungroupTab', 'fas fa-right-from-bracket', 'grp.remove') : '') + hr) +
      c('close', 'fas fa-xmark', 'tab.close', true, 'Ctrl+W') +
      c('closeOthers', 'fas fa-xmarks-lines', 'tabm.closeOthers', d.count > 1) +
      c('closeRight', 'fas fa-arrow-right-to-bracket', 'tabm.closeRight', d.index < d.count - 1) + hr +
      item('fas fa-rotate-left', t('tabs.reopen'), 'data-c="reopen"' + (d.closedCount ? '' : ' style="opacity:.45;pointer-events:none"'), 'Ctrl+Shift+T') +
      c('addFav', 'far fa-star', 'tabm.addFav', !d.internal) + hr +
      item('fas fa-table-columns', t(d.vertical ? 'tabs.horizontal' : 'tabs.vertical'), 'data-c="toggleVertical"');
  }

  // ------------------------------------------------------------------ favorites

  let favQuery = '';
  function favorites() {
    box.className = 'dropdown-menu show flyout p-0';
    box.style.width = '380px';
    box.innerHTML =
      '<div class="head"><span class="ttl">' + esc(t('fav.title')) + '</span>' +
      '<button class="tb-btn" data-c="favAddCurrent" title="' + esc(t('fav.addCurrent')) + '"' + (data.canAdd ? '' : ' disabled') + '><i class="far fa-star"></i></button>' +
      '<button class="tb-btn" data-c="favAddFolder" title="' + esc(t('fav.addFolder')) + '"><i class="fas fa-folder-plus"></i></button>' +
      '<button class="tb-btn" data-c="settings" data-s="browser" title="' + esc(t('fav.importExport')) + '"><i class="fas fa-file-import"></i></button></div>' +
      '<div class="px-3 pb-2"><div class="input-group input-group-sm"><span class="input-group-text"><i class="fas fa-magnifying-glass"></i></span>' +
      '<input class="form-control" id="q" placeholder="' + esc(t('fav.search')) + '" value="' + esc(favQuery) + '"></div></div>' +
      '<div class="scroll tree pb-2" id="tree"></div>';
    renderTree();
    const q = document.getElementById('q');
    q.oninput = function () { favQuery = q.value; renderTree(); };
  }

  const openFolders = {};
  function renderTree() {
    const tree = document.getElementById('tree');
    const q = favQuery.trim().toLowerCase();
    if (q) {
      const found = [];
      (function walk(n) {
        if (n.url && (n.title.toLowerCase().indexOf(q) >= 0 || n.url.toLowerCase().indexOf(q) >= 0)) found.push(n);
        (n.children || []).forEach(walk);
      })({ children: [data.bar, data.other] });
      tree.innerHTML = found.length ? found.map(function (n) { return favRow(n, 0); }).join('')
        : '<div class="px-3 py-2 small muted">' + esc(t('fav.nothing')) + '</div>';
    } else {
      if (openFolders[data.bar.id] === undefined) openFolders[data.bar.id] = true;
      tree.innerHTML = favRow(data.bar, 0) + favRow(data.other, 0);
    }
    size();
  }

  function favRow(n, depth) {
    if (n.url) {
      return '<div class="row-item" data-c="open" data-url="' + esc(n.url) + '" data-fid="' + esc(n.id) + '" title="' + esc(n.title + '\n' + n.url) + '">' +
        '<span class="caret"></span>' + acb.icon(n.favicon, n.title, n.url, 16) + '<span class="t">' + esc(n.title) + '</span>' +
        '<span class="acts"><button class="tb-btn" data-c="favEdit" data-id="' + esc(n.id) + '" title="' + esc(t('favm.edit')) + '"><i class="fas fa-pen"></i></button>' +
        '<button class="tb-btn" data-c="favRemove" data-id="' + esc(n.id) + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></span></div>';
    }
    const open = !!openFolders[n.id];
    let h = '<div class="row-item" data-c="toggleFolder" data-id="' + esc(n.id) + '" data-fid="' + esc(n.id) + '">' +
      '<i class="caret fas ' + (open ? 'fa-chevron-down' : 'fa-chevron-right') + '"></i><i class="fas ' + (open ? 'fa-folder-open' : 'fa-folder') + ' text-warning"></i>' +
      '<span class="t">' + esc(n.title) + '</span>' +
      (n.root ? '' : '<span class="acts"><button class="tb-btn" data-c="favEdit" data-id="' + esc(n.id) + '" title="' + esc(t('favm.edit')) + '"><i class="fas fa-pen"></i></button>' +
        '<button class="tb-btn" data-c="favRemove" data-id="' + esc(n.id) + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></span>') + '</div>';
    if (open) h += '<div class="kids">' + ((n.children || []).length ? n.children.map(function (c) { return favRow(c, depth + 1); }).join('')
      : '<div class="px-3 py-1 small muted">' + esc(t('fav.folderEmpty')) + '</div>') + '</div>';
    return h;
  }

  // a folder of the favorites bar opened as a menu
  function folder() {
    box.className = 'dropdown-menu show flyout p-0 py-1';
    box.style.width = '300px';
    openFolders[data.node.id] = true;
    box.innerHTML = '<div class="scroll tree">' + ((data.node.children || []).length
      ? data.node.children.map(function (c) { return favRow(c, 0); }).join('')
      : '<div class="px-3 py-2 small muted">' + esc(t('fav.folderEmpty')) + '</div>') + '</div>';
  }

  // right click on the favorites bar
  function favmenu() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '280px';
    const d = data;
    box.innerHTML = d.folder
      ? item('fas fa-up-right-from-square', t('favm.openAll'), 'data-c="favOpenAll" data-id="' + esc(d.id) + '"') +
        item('fas fa-folder-plus', t('fav.addFolder'), 'data-c="favAddFolder" data-id="' + esc(d.id) + '"') + hr +
        item('fas fa-pen', t('favm.edit'), 'data-c="favEdit" data-id="' + esc(d.id) + '"') +
        item('far fa-trash-can', t('btn.remove'), 'data-c="favRemove" data-id="' + esc(d.id) + '"')
      : item('fas fa-arrow-up-right-from-square', t('favm.openTab'), 'data-c="open" data-url="' + esc(d.url) + '" data-new="1"') +
        item('far fa-window-maximize', t('favm.openWindow'), 'data-c="open" data-url="' + esc(d.url) + '" data-win="1"') +
        item('fas fa-user-secret', t('favm.openPrivate'), 'data-c="open" data-url="' + esc(d.url) + '" data-priv="1"') + hr +
        item('far fa-copy', t('favm.copy'), 'data-c="copy" data-text="' + esc(d.url) + '"') +
        item('fas fa-pen', t('favm.edit'), 'data-c="favEdit" data-id="' + esc(d.id) + '"') +
        item('far fa-trash-can', t('btn.remove'), 'data-c="favRemove" data-id="' + esc(d.id) + '"');
  }

  // ------------------------------------------------------------------ add / edit favorite (the star)

  function star() {
    box.className = 'dropdown-menu show flyout p-3';
    box.style.width = '360px';
    box.innerHTML =
      '<div class="fw-semibold fs-6 mb-3">' + esc(t(data.isNew ? 'fav.added' : 'fav.edit')) + '</div>' +
      '<label class="form-label small muted mb-1">' + esc(t('fav.name')) + '</label><input class="form-control mb-3" id="name" value="' + esc(data.title) + '">' +
      '<label class="form-label small muted mb-1">' + esc(t('fav.folder')) + '</label><select class="form-select mb-3" id="folder">' +
      (data.folders || []).map(function (f) {
        return '<option value="' + esc(f.id) + '"' + (f.id === data.folderId ? ' selected' : '') + '>' + esc(f.title) + '</option>';
      }).join('') + '</select>' +
      '<div class="d-flex justify-content-end gap-2"><button class="btn btn-outline-secondary" data-c="starRemove">' + esc(t('btn.remove')) + '</button>' +
      '<button class="btn btn-primary" data-c="starSave">' + esc(t('btn.done')) + '</button></div>';
    const name = document.getElementById('name');
    setTimeout(function () { name.focus(); name.select(); }, 30);
    name.addEventListener('keydown', function (e) { if (e.key === 'Enter') saveStar(); });
  }
  function saveStar() {
    send('starSave', { title: document.getElementById('name').value, folder: document.getElementById('folder').value });
  }

  // ------------------------------------------------------------------ history

  let histQuery = '';
  function history() {
    box.className = 'dropdown-menu show flyout p-0';
    box.style.width = '410px';
    box.innerHTML =
      '<div class="head"><span class="ttl">' + esc(t('hist.title')) + '</span>' +
      '<button class="tb-btn" data-c="settings" data-s="privacy" title="' + esc(t('hist.clear')) + '"><i class="far fa-trash-can"></i></button></div>' +
      '<div class="px-3 pb-2"><div class="input-group input-group-sm"><span class="input-group-text"><i class="fas fa-magnifying-glass"></i></span>' +
      '<input class="form-control" id="q" placeholder="' + esc(t('hist.search')) + '" value="' + esc(histQuery) + '"></div></div>' +
      '<div class="scroll pb-2" id="list"></div>';
    renderHistory();
    const q = document.getElementById('q');
    q.oninput = function () { histQuery = q.value; renderHistory(); };
  }
  function renderHistory() {
    const list = document.getElementById('list');
    if (data.priv) { list.innerHTML = '<div class="px-3 py-3 small muted">' + esc(t('hist.private')) + '</div>'; size(); return; }
    const q = histQuery.trim().toLowerCase();
    const items = (data.items || []).filter(function (h) {
      return !q || h.title.toLowerCase().indexOf(q) >= 0 || h.url.toLowerCase().indexOf(q) >= 0;
    }).slice(0, 300);
    let day = '', html = '';
    items.forEach(function (h) {
      if (h.day !== day) { day = h.day; html += '<div class="day">' + esc(day) + '</div>'; }
      html += '<div class="row-item" data-c="open" data-url="' + esc(h.url) + '" title="' + esc(h.url) + '">' + acb.icon(h.favicon, h.title, h.url, 16) +
        '<div class="t"><div class="text-truncate">' + esc(h.title) + '</div><div class="sub">' + esc(h.host) + '</div></div>' +
        '<span class="sub">' + esc(h.time) + '</span>' +
        '<span class="acts"><button class="tb-btn" data-c="histRemove" data-url="' + esc(h.url) + '" title="' + esc(t('btn.remove')) + '"><i class="fas fa-xmark"></i></button></span></div>';
    });
    list.innerHTML = html || '<div class="px-3 py-3 small muted">' + esc(t(q ? 'hist.nothing' : 'hist.empty')) + '</div>';
    size();
  }

  // ------------------------------------------------------------------ downloads

  function downloads() {
    box.className = 'dropdown-menu show flyout p-0';
    box.style.width = '400px';
    const items = data.items || [];
    box.innerHTML =
      '<div class="head border-bottom"><span class="ttl">' + esc(t('dl.title')) + '</span>' +
      '<button class="tb-btn" data-c="dlFolder" title="' + esc(t('dl.openFolder')) + '"><i class="far fa-folder-open"></i></button>' +
      '<button class="tb-btn" data-c="dlClear" title="' + esc(t('dl.clear')) + '"><i class="far fa-trash-can"></i></button></div>' +
      (items.length ? '<div class="scroll list-group list-group-flush">' + items.map(dlRow).join('') + '</div>'
        : '<div class="px-3 py-4 small muted">' + esc(t('dl.empty')) + '</div>');
  }
  function dlIcon(name) {
    const ext = (name.split('.').pop() || '').toLowerCase();
    if (ext === 'torrent') return 'fas fa-magnet';
    if (/^(zip|rar|7z|gz|tar|xz)$/.test(ext)) return 'fas fa-file-zipper';
    if (/^(exe|msi)$/.test(ext)) return 'fas fa-gear';
    if (ext === 'pdf') return 'fas fa-file-pdf';
    if (/^(mp3|flac|wav|ogg|m4a|aac|opus)$/.test(ext)) return 'fas fa-file-audio';
    if (/^(mp4|mkv|avi|mov|webm)$/.test(ext)) return 'fas fa-file-video';
    if (/^(jpg|jpeg|png|gif|webp|svg|bmp)$/.test(ext)) return 'fas fa-file-image';
    return 'far fa-file';
  }
  function dlRow(d) {
    const st = d.state;
    let acts = '';
    function b(cmd, icon, tip) { return '<button class="tb-btn" data-c="dl" data-cmd="' + cmd + '" data-id="' + d.id + '" title="' + esc(t(tip)) + '"><i class="' + icon + '"></i></button>'; }
    if (st === 'InProgress') acts = b('pause', 'fas fa-pause', 'dl.pause') + b('cancel', 'fas fa-xmark', 'dl.cancel');
    else if (st === 'Paused') acts = b('resume', 'fas fa-play', 'dl.resume') + b('cancel', 'fas fa-xmark', 'dl.cancel');
    else if (st === 'Completed') acts = b('show', 'far fa-folder', 'dl.showInFolder') + b('remove', 'fas fa-xmark', 'dl.removeFromList');
    else acts = b('retry', 'fas fa-rotate-right', 'dl.retry') + b('remove', 'fas fa-xmark', 'dl.removeFromList');
    const statusCls = st === 'Failed' ? 'text-danger' : d.sent ? 'text-success' : 'muted';
    const statusIcon = st === 'Failed' ? '<i class="fas fa-triangle-exclamation me-1"></i>' : d.sent ? '<i class="fas fa-check me-1"></i>' : '';
    return '<div class="list-group-item d-flex gap-3 py-2 align-items-center"' + (st === 'Completed' ? ' data-c="dl" data-cmd="open" data-id="' + d.id + '"' : '') + '>' +
      '<i class="' + dlIcon(d.name) + ' fa-lg ' + (st === 'InProgress' ? 'text-primary' : 'muted') + '" style="width:22px;text-align:center"></i>' +
      '<div class="flex-grow-1 overflow-hidden"><div class="text-truncate" title="' + esc(d.name) + '">' + esc(d.name) + '</div>' +
      (st === 'InProgress' || st === 'Paused' ? '<div class="progress my-1" style="height:4px"><div class="progress-bar" style="width:' + Math.round(d.progress * 100) + '%"></div></div>' : '') +
      '<div class="small ' + statusCls + ' text-truncate">' + statusIcon + esc(d.status) + '</div></div>' +
      '<div class="d-flex align-items-center">' + acts + '</div></div>';
  }

  // ------------------------------------------------------------------ site information

  function site() {
    box.className = 'dropdown-menu show flyout p-3';
    box.style.width = '370px';
    const d = data;
    box.innerHTML =
      '<div class="fw-semibold fs-6 mb-2 text-truncate">' + esc(d.host) + '</div>' +
      '<div class="d-flex gap-2 align-items-start mb-3"><i class="fas ' + (d.secure ? 'fa-lock text-success' : d.file ? 'fa-file muted' : 'fa-triangle-exclamation text-danger') + ' mt-1"></i>' +
      '<span>' + esc(t(d.secure ? 'site.secure' : d.file ? 'site.file' : 'site.notSecure')) + '</span></div>' +
      '<div class="border-top pt-3"><div class="form-check form-switch d-flex align-items-center ps-0 gap-2">' +
      '<label class="form-check-label flex-grow-1" for="ad"><i class="fas fa-shield-halved text-primary me-2"></i>' + esc(t('shield.blockHere')) + '</label>' +
      '<input class="form-check-input ms-0" type="checkbox" id="ad"' + (d.adHere ? ' checked' : '') + (d.adOn ? '' : ' disabled') + '></div>' +
      '<div class="small muted mt-1">' + esc(d.adOn ? t('shield.count', d.blocked) + (d.popups ? ' · ' + t('shield.popups', d.popups) : '') : t('shield.offEverywhere')) + '</div></div>' +
      '<div class="border-top mt-3 pt-2">' +
      item('fas fa-cookie-bite', t('site.clearCookies'), 'data-c="siteCookies"') +
      item('fas fa-key', t('site.passwords', d.logins || 0), 'data-c="settings" data-s="passwords"') + '</div>';
    document.getElementById('ad').onchange = function (e) { send('siteAd', { on: e.target.checked }); };
  }

  // ------------------------------------------------------------------ address bar suggestions

  function suggest() {
    box.className = 'dropdown-menu show flyout p-0 py-2 sugg';
    box.style.width = (data.width || 600) + 'px';
    box.innerHTML = (data.items || []).map(function (s, i) {
      const ic = s.kind === 'search' ? '<i class="fas fa-magnifying-glass muted" style="width:16px"></i>'
        : s.kind === 'go' ? '<i class="fas fa-globe muted" style="width:16px"></i>'
        : s.kind === 'fav' ? '<i class="fas fa-star text-warning" style="width:16px"></i>'
        : acb.icon(s.icon, s.text, s.url, 16);
      return '<div class="row-item' + (i === data.sel ? ' sel' : '') + '" data-c="open" data-url="' + esc(s.url) + '">' + ic +
        '<span class="text-truncate">' + esc(s.text) + '</span>' + (s.detail ? '<span class="d">— ' + esc(s.detail) + '</span>' : '') + '</div>';
    }).join('');
  }


  // ------------------------------------------------------------------ right click in the address bar: edit menu

  function edit() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '250px';
    const d = data;
    function e(cmd, key, on, kbd) {
      return '<a class="dropdown-item" href="#" data-c="edit" data-cmd="' + cmd + '"' + (on === false ? dis : '') + '>' + esc(t(key)) +
        (kbd ? '<span class="kbd">' + esc(kbd) + '</span>' : '') + '</a>';
    }
    box.innerHTML =
      e('undo', 'edit.undo', true, 'Ctrl+Z') + e('redo', 'edit.redo', true, 'Ctrl+Y') + hr +
      e('cut', 'edit.cut', d.sel, 'Ctrl+X') + e('copy', 'edit.copy', d.sel, 'Ctrl+C') + e('paste', 'edit.paste', d.paste, 'Ctrl+V') +
      (d.addr ? e('pasteGo', d.pasteSearch ? 'edit.pasteSearch' : 'edit.pasteGo', d.paste) : '') +
      e('delete', 'edit.delete', d.sel) + hr +
      e('selectAll', 'edit.selectAll', d.text, 'Ctrl+A');
  }

  // ------------------------------------------------------------------ tab group: name, color, actions

  function groupmenu() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '300px';
    const d = data;
    box.innerHTML =
      '<div class="px-3 pt-1 pb-2"><input class="form-control form-control-sm" id="gname" spellcheck="false" placeholder="' + esc(t('grp.name')) + '" value="' + esc(d.title || '') + '"></div>' +
      '<div class="px-3 pb-2 d-flex gap-2 flex-wrap">' + (d.colors || []).map(function (c) {
        return '<button class="gsw' + (c.name === d.color ? ' on' : '') + '" data-c="groupCmd" data-cmd="color" data-color="' + esc(c.name) + '" title="' + esc(c.title) +
          '" style="background:' + c.hex + '"></button>';
      }).join('') + '</div>' + hr +
      item('fas fa-plus', t('grp.newTab'), 'data-c="groupCmd" data-cmd="newTab"') +
      item(d.collapsed ? 'fas fa-angles-down' : 'fas fa-angles-up', t(d.collapsed ? 'grp.expand' : 'grp.collapse'), 'data-c="groupCmd" data-cmd="collapse"') +
      item('far fa-star', t('grp.toFav'), 'data-c="groupCmd" data-cmd="fav"') + hr +
      item('fas fa-object-ungroup', t('grp.ungroup'), 'data-c="groupCmd" data-cmd="ungroup"') +
      item('fas fa-xmark', t('grp.close'), 'data-c="groupCmd" data-cmd="close"');
    const n = document.getElementById('gname');
    setTimeout(function () { n.focus(); n.select(); }, 30);
    n.addEventListener('input', function () { send('groupCmd', { gid: d.id, cmd: 'rename', title: n.value }); });
    n.addEventListener('keydown', function (e) { if (e.key === 'Enter') send('closeFlyout'); });
  }

  // ------------------------------------------------------------------ video: ArtCore Player, Music, Convert

  function media() {
    box.className = 'dropdown-menu show flyout p-0 menu';
    box.style.width = '370px';
    const d = data;
    function app(cmd, icon, key, hint, a) {
      const missing = a && !a.found;
      return '<a class="dropdown-item py-2" href="#" data-c="media" data-cmd="' + cmd + '"' + (d.web ? '' : dis) + '><i class="' + icon + '"></i>' +
        '<div class="flex-grow-1 overflow-hidden"><div>' + esc(t(key)) + '</div>' +
        (missing ? '<div class="small muted">' + esc(t('media.notInstalled', a.name)) + '</div>' : hint ? '<div class="small muted">' + esc(hint) + '</div>' : '') +
        '</div></a>';
    }
    const q = (d.qualities || []).map(function (v) {
      return '<option value="' + v + '"' + (v === d.quality ? ' selected' : '') + '>' + (v ? v + 'p' : esc(t('media.best'))) + '</option>';
    }).join('');
    box.innerHTML =
      '<div class="head border-bottom"><i class="fas fa-circle-play fa-lg" style="color:#7a3cf0"></i><span class="ttl text-truncate">' + esc(d.title || t('media.title')) + '</span></div>' +
      '<div class="py-1">' +
      app('player', 'fas fa-circle-play', 'media.player', t('media.playerHint'), d.player) +
      '<div class="d-flex align-items-center gap-2 px-3 pb-2" style="padding-left:46px!important"><span class="small muted">' + esc(t('media.quality')) + '</span>' +
      '<select class="form-select form-select-sm" style="width:auto" id="mq">' + q + '</select></div>' +
      app('pip', 'far fa-window-restore', 'media.pip', t('media.pipHint'), null) + hr +
      app('music', 'fas fa-music', 'media.music', '', d.music) +
      app('convert', 'fas fa-film', 'media.convert', '', d.convert) +
      app('video', 'fas fa-download', 'media.video', '', null) +
      ['player', 'music', 'convert'].filter(function (k) { return d[k] && !d[k].found; }).map(function (k) {
        return '<a class="dropdown-item small" href="#" data-c="getApp" data-app="' + k + '"><i class="fas fa-arrow-up-right-from-square"></i>' + esc(t('media.get', d[k].name)) + '</a>';
      }).join('') + '</div>';
    document.getElementById('mq').onchange = function (e) { send('mediaQuality', { q: +e.target.value }); };
  }

  // ------------------------------------------------------------------ translate

  function translate() {
    box.className = 'dropdown-menu show flyout p-3';
    box.style.width = '360px';
    const d = data;
    if (d.translated) {
      box.innerHTML = '<div class="d-flex gap-2 align-items-center mb-3"><i class="fas fa-language fa-lg text-primary"></i><span>' + esc(t('tr.done', d.toName)) + '</span></div>' +
        '<div class="d-flex justify-content-end"><button class="btn btn-outline-secondary" data-c="translate">' + esc(t('tr.original')) + '</button></div>';
      return;
    }
    box.innerHTML =
      '<div class="fw-semibold fs-6 mb-3"><i class="fas fa-language text-primary me-2"></i>' + esc(t('tr.tip')) + '</div>' +
      '<label class="form-label small muted mb-1">' + esc(t('tr.to')) + '</label>' +
      '<select class="form-select mb-3" id="trTo">' + (d.langs || []).map(function (l) {
        return '<option value="' + esc(l.code) + '"' + (l.code === d.to ? ' selected' : '') + '>' + esc(l.name) + '</option>';
      }).join('') + '</select>' +
      '<div class="form-check form-switch mb-2"><input class="form-check-input" type="checkbox" id="trOffer"' + (d.offer ? ' checked' : '') + '>' +
      '<label class="form-check-label small" for="trOffer">' + esc(t('tr.offer')) + '</label></div>' +
      '<div class="small muted mb-3">' + esc(t('tr.hint')) + '</div>' +
      '<div class="d-flex justify-content-end"><button class="btn btn-primary" data-c="translate"' + (d.can ? '' : ' disabled') + '>' + esc(t('tr.go')) + '</button></div>';
    document.getElementById('trOffer').onchange = function (e) { send('translateOffer', { on: e.target.checked }); };
  }

  // ------------------------------------------------------------------ screenshot

  function capture() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '300px';
    const off = data.web ? '' : dis;
    box.innerHTML =
      item('far fa-square', t('cap.area'), 'data-c="capture" data-mode="area"' + off) +
      item('fas fa-desktop', t('cap.visible'), 'data-c="capture" data-mode="visible"' + off) +
      item('fas fa-arrows-up-down', t('cap.full'), 'data-c="capture" data-mode="full"' + off);
  }

  // ------------------------------------------------------------------ clicks

  box.addEventListener('mousedown', function (e) {
    // keep the address bar's focus when a suggestion is clicked
    if (kind === 'suggest' || kind === 'edit') e.preventDefault();
  });
  box.addEventListener('click', function (e) {
    const el = e.target.closest('[data-c]');
    if (!el) return;
    e.preventDefault();
    const c = el.dataset.c;
    const ds = el.dataset;
    switch (c) {
      case 'toggleFolder':
        openFolders[ds.id] = !openFolders[ds.id];
        renderTree();
        return;
      case 'open':
        send('open', { url: ds.url, newTab: !!ds.new || e.ctrlKey, background: e.ctrlKey, window: !!ds.win, priv: !!ds.priv });
        return;
      case 'zoom': send('zoom', { step: +ds.step }); return;
      case 'flyout': send('flyout', { kind: ds.k }); return;
      case 'settings': send('settings', { section: ds.s || '' }); return;
      case 'reopen': send('reopen', { i: ds.i === undefined ? -1 : +ds.i }); return;
      case 'tabCmd': send('tabCmd', { id: data.id, cmd: ds.cmd, gid: ds.gid || '' }); return;
      case 'groupCmd': send('groupCmd', { gid: data.id, cmd: ds.cmd, color: ds.color || '' }); return;
      case 'edit': send('edit', { cmd: ds.cmd }); return;
      case 'media': send('media', { cmd: ds.cmd }); return;
      case 'tabs':
        if (ds.cmd === 'removeSet') e.stopPropagation();
        send('tabs', { cmd: ds.cmd, id: ds.id ? +ds.id : -1, set: ds.set || '' });
        return;
      case 'getApp': send('getApp', { app: ds.app }); return;
      case 'capture': send('capture', { mode: ds.mode }); return;
      case 'translate': send('translate', { to: (document.getElementById('trTo') || {}).value || '' }); return;
      case 'favEdit': case 'favRemove': case 'favOpenAll': send(c, { id: ds.id }); return;
      case 'favAddFolder': send(c, { id: ds.id || '' }); return;
      case 'copy': send('copy', { text: ds.text }); return;
      case 'histRemove':
        data.items = (data.items || []).filter(function (h) { return h.url !== ds.url; });
        renderHistory();
        send('histRemove', { url: ds.url });
        return;
      case 'dl': send('dl', { id: ds.id, cmd: ds.cmd }); return;
      case 'starSave': saveStar(); return;
      default: send(c); return;
    }
  });
  box.addEventListener('auxclick', function (e) {
    const el = e.target.closest('[data-c="open"]');
    if (el && e.button === 1) { e.preventDefault(); send('open', { url: el.dataset.url, newTab: true, background: true }); }
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') send('closeFlyout'); });

  const kinds = { menu: menu, tabactions: tabactions, tabmenu: tabmenu, favorites: favorites, folder: folder, favmenu: favmenu,
                  star: star, history: history, downloads: downloads, site: site, suggest: suggest,
                  edit: edit, groupmenu: groupmenu, media: media, translate: translate, capture: capture };
  acb.on('show', function (m) {
    if (m.kind !== kind) { favQuery = ''; histQuery = ''; }
    if (m.kind === 'tabactions' && kind !== 'tabactions') tabQuery = '';
    kind = m.kind;
    data = m.data || {};
    box.scrollTop = 0;
    (kinds[kind] || menu)();
    size();
  });
  // live updates while open (downloads progress, suggestions, favorites changed)
  acb.on('update', function (m) {
    if (m.kind !== kind) return;
    data = m.data || {};
    if (kind === 'favorites') renderTree();
    else if (kind === 'history') renderHistory();
    else if (kind === 'tabactions') { tabRest(); size(); }
    else { kinds[kind](); size(); }
  });
})();
