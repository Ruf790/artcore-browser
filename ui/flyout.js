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
      item('fas fa-magnifying-glass', t('menu.find'), 'data-c="find"', 'Ctrl+F') +
      item('fas fa-code', t('menu.devtools'), 'data-c="devtools"', 'F12') + hr +
      item('fas fa-key', t('menu.passwords'), 'data-c="settings" data-s="passwords"') +
      item('fas fa-gear', t('menu.settings'), 'data-c="settings"') +
      item('fas fa-circle-info', t('menu.about'), 'data-c="about"') + hr +
      item('fas fa-power-off', t('menu.exit'), 'data-c="exit"');
  }

  // ------------------------------------------------------------------ tab menus

  function tabactions() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '320px';
    const closed = data.closed || [];
    box.innerHTML =
      item('fas fa-table-columns', t(data.vertical ? 'tabs.horizontal' : 'tabs.vertical'), 'data-c="toggleVertical"', 'Ctrl+Shift+,') +
      item('fas fa-rotate-left', t('tabs.reopen'), 'data-c="reopen"', 'Ctrl+Shift+T') +
      item('far fa-star', t('tabs.addAllFav'), 'data-c="addAllFav"') + hr +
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
      c('mute', d.muted ? 'fas fa-volume-high' : 'fas fa-volume-xmark', d.muted ? 'tabm.unmute' : 'tabm.mute') + hr +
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

  // ------------------------------------------------------------------ clicks

  box.addEventListener('mousedown', function (e) {
    // keep the address bar's focus when a suggestion is clicked
    if (kind === 'suggest') e.preventDefault();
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
      case 'tabCmd': send('tabCmd', { id: data.id, cmd: ds.cmd }); return;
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
                  star: star, history: history, downloads: downloads, site: site, suggest: suggest };
  acb.on('show', function (m) {
    if (m.kind !== kind) { favQuery = ''; histQuery = ''; }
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
    else { kinds[kind](); size(); }
  });
})();
