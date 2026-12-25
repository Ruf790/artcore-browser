// The drop-down panels: "…" menu, favorites, history, downloads, site info, add to favorites, address suggestions,
// tab menus. The program shows this page in a pop-up window over the page and gives it the kind and the data.
(function () {
  'use strict';
  const box = document.getElementById('box');
  const send = acb.send, t = acb.t, esc = acb.esc;
  let kind = '', data = {};

  function size() {
    requestAnimationFrame(function () {
      // not getBoundingClientRect: the menu opens with a zoom animation and would be measured a little too small (3.2)
      send('size', { w: box.offsetWidth + 24, h: box.offsetHeight + 18 });
    });
  }

  // 3.2: a menu is as wide as its longest line (the keys at the right were cut), within reason
  function wide(min) { box.style.width = 'max-content'; box.style.minWidth = min + 'px'; box.style.maxWidth = '460px'; }
  function narrow() { box.style.minWidth = box.style.maxWidth = ''; }

  // the keys of a command: the user's own ones from Settings; arrows as arrows
  function key(cmd, def) {
    const k = data.keys || {};
    return String(k[cmd] === undefined ? def || '' : k[cmd]).replace(/\bLeft$/, '←').replace(/\bRight$/, '→');
  }

  // a line with a switch: dark colours for this site
  function darkRow(on, enabled) {
    return '<a class="dropdown-item" href="#" data-c="darkSite"' + (enabled ? '' : dis) + '><i class="fas fa-moon"></i><span class="lb">' + esc(t('dark.site')) + '</span>' +
      '<span class="form-switch p-0 m-0 ms-2 d-flex align-items-center" style="min-height:0"><input class="form-check-input m-0" type="checkbox" tabindex="-1" style="pointer-events:none"' + (on ? ' checked' : '') + '></span></a>';
  }
  function more(cmd) {
    return '<a class="dropdown-item" href="#" data-c="' + cmd + '"><i class="fas fa-toolbox"></i><span class="lb">' + esc(t('pm.moreTools')) + '</span><i class="fas fa-chevron-right ms-auto small"></i></a>';
  }

  function item(icon, text, attrs, kbd) {
    return '<a class="dropdown-item" href="#" ' + (attrs || '') + '><i class="' + icon + '"></i><span class="lb">' + esc(text) + '</span>'
      + (kbd ? '<span class="kbd">' + esc(kbd) + '</span>' : '') + '</a>';
  }
  const hr = '<div class="dropdown-divider"></div>';
  const dis = ' style="opacity:.45;pointer-events:none"';

  // ------------------------------------------------------------------ "…" menu

  let menuSub = false;
  function menu() {
    box.className = 'dropdown-menu show flyout menu py-2';
    wide(320);
    function run(cmd, icon, text, on, def) { return item(icon, t(text), 'data-c="run" data-cmd="' + cmd + '"' + (on === false ? dis : ''), key(cmd, def)); }
    function panel(k, cmd, icon, text, on, def) { return item(icon, t(text), 'data-c="flyout" data-k="' + k + '"' + (on === false ? dis : ''), key(cmd, def)); }
    if (menuSub) {
      box.innerHTML =
        '<a class="dropdown-item fw-semibold" href="#" data-c="menuBack"><i class="fas fa-chevron-left"></i><span class="lb">' + esc(t('pm.moreTools')) + '</span></a>' + hr +
        run('savePage', 'far fa-floppy-disk', 'cmd.savePage', !!data.canRead, 'Ctrl+S') +
        item('fas fa-book-open', t('menu.reader'), 'data-c="reader"' + (data.canRead ? '' : dis), key('reader', 'F9')) +
        run('readAloud', 'fas fa-volume-high', 'cmd.readAloud', !!data.canRead, 'Ctrl+Shift+U') +
        panel('translate', '', 'fas fa-language', 'menu.translate', !!data.web) +
        panel('media', '', 'fas fa-circle-play', 'menu.media', !!data.web) + hr +
        run('split', 'fas fa-table-columns', 'cmd.split', true, 'Ctrl+Shift+2') +
        '<a class="dropdown-item" href="#" data-c="onTop"><i class="fas fa-thumbtack' + (data.onTop ? ' text-primary' : '') + '"></i><span class="lb">' + esc(t('cmd.alwaysOnTop')) + '</span>' +
          (data.onTop ? '<i class="fas fa-check ms-auto text-primary"></i>' : '<span class="kbd">' + esc(key('alwaysOnTop', 'Ctrl+Alt+T')) + '</span>') + '</a>' +
        panel('palette', 'palette', 'fas fa-terminal', 'cmd.palette', true, 'Ctrl+Q') +
        panel('profiles', '', 'fas fa-user-group', 'cmd.profiles') + hr +
        run('taskManager', 'fas fa-gauge-high', 'cmd.taskManager', true, 'Shift+Esc') +
        item('fas fa-code', t('menu.devtools'), 'data-c="devtools"', key('devtools', 'F12')) +
        item('fas fa-circle-info', t('menu.about'), 'data-c="about"');
      return;
    }
    box.innerHTML =
      (data.update ? '<a class="dropdown-item text-success fw-semibold" href="#" data-c="restartUpdate"><i class="fas fa-circle-arrow-up text-success"></i>' +
        esc(t('upd.menu', data.update)) + '</a>' + hr : '') +
      item('fas fa-plus', t('menu.newTab'), 'data-c="newTab"', key('newTab', 'Ctrl+T')) +
      item('far fa-window-maximize', t('menu.newWindow'), 'data-c="newWindow"', key('newWindow', 'Ctrl+N')) +
      item('fas fa-user-secret', t('menu.newPrivate'), 'data-c="newPrivate"', key('newPrivate', 'Ctrl+Shift+N')) + hr +
      '<div class="px-3 py-1 d-flex align-items-center gap-2"><i class="fas fa-magnifying-glass-plus muted" style="width:18px"></i>' + esc(t('menu.zoom')) +
      '<div class="btn-group btn-group-sm ms-auto"><button class="btn btn-outline-secondary" data-c="zoom" data-step="-1"><i class="fas fa-minus"></i></button>' +
      '<button class="btn btn-outline-secondary" data-c="zoom" data-step="0" style="width:58px">' + (data.zoom || 100) + '%</button>' +
      '<button class="btn btn-outline-secondary" data-c="zoom" data-step="1"><i class="fas fa-plus"></i></button></div>' +
      '<button class="btn btn-sm btn-outline-secondary" data-c="fullscreen" title="' + esc(t('menu.fullscreen')) + '"><i class="fas fa-expand"></i></button></div>' + hr +
      panel('favorites', 'favorites', 'far fa-bookmark', 'menu.favorites', true, 'Ctrl+Shift+O') +
      panel('history', 'history', 'fas fa-clock-rotate-left', 'menu.history', true, 'Ctrl+H') +
      panel('downloads', 'downloads', 'fas fa-download', 'menu.downloads', true, 'Ctrl+J') +
      panel('reading', 'readingList', 'fas fa-glasses', 'cmd.readingList', true, 'Ctrl+Shift+R') +
      item('fas fa-key', t('menu.passwords'), 'data-c="settings" data-s="passwords"') + hr +
      item('fas fa-print', t('menu.print'), 'data-c="print"', key('print', 'Ctrl+P')) +
      panel('capture', 'capture', 'fas fa-camera', 'menu.capture', true, 'Ctrl+Shift+S') +
      item('fas fa-magnifying-glass', t('menu.find'), 'data-c="find"', key('find', 'Ctrl+F')) +
      darkRow(data.dark, !!data.web) + more('menuMore') + hr +
      item('fas fa-gear', t('menu.settings'), 'data-c="settings"') +
      item('fas fa-power-off', t('menu.exit'), 'data-c="exit"');
  }

  // ------------------------------------------------------------------ tab menus

  let tabQuery = '', remoteOpen = '';
  function remoteTab(x, pc) {
    return '<a class="dropdown-item" href="#" data-c="open" data-url="' + esc(x.url) + '" data-new="1" title="' + esc(x.url) + '">' + acb.icon(x.favicon, x.title, x.url, 16) +
      '<span class="text-truncate">' + esc(x.title) + '</span>' + (pc ? '<span class="kbd ms-auto ps-2">' + esc(pc) + '</span>' : '') + '</a>';
  }
  // the tabs open on the other PCs (sync): a row for each PC, its tabs unfold under it
  function remotePcs(list) {
    if (!list || !list.length) return '';
    return hr + '<div class="px-3 pb-1 small muted">' + esc(t('rt.title')) + '</div>' + list.map(function (p) {
      const on = remoteOpen === p.name;
      return '<div class="dropdown-item" data-c="remotePc" data-pc="' + esc(p.name) + '" title="' + esc(p.date) + '"><i class="fas fa-desktop"></i>' +
        '<span class="text-truncate flex-grow-1">' + esc(p.name) + '</span><span class="kbd">' + esc(t('grp.count', p.tabs.length)) + '</span>' +
        '<i class="fas ' + (on ? 'fa-chevron-up' : 'fa-chevron-down') + ' ms-2"></i></div>' +
        (on ? '<div class="scroll" id="remoteTabs" style="max-height:260px"><div class="px-3 py-1 small muted">' + esc(p.date) + '</div>' +
          p.tabs.map(function (x) { return remoteTab(x); }).join('') + '</div>' +
          item('fas fa-arrow-up-right-from-square', t('rt.openAll'), 'data-c="tabs" data-cmd="openRemote" data-set="' + esc(p.name) + '"') : '');
    }).join('');
  }
  function tabactions() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '390px';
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
      const far = [];
      (d.remote || []).forEach(function (p) {
        p.tabs.forEach(function (x) { if (x.title.toLowerCase().indexOf(ql) >= 0 || x.url.toLowerCase().indexOf(ql) >= 0) far.push(remoteTab(x, p.name)); });
      });
      rest.innerHTML = '<div class="scroll" style="max-height:420px">' + (found.length ? found.map(function (x) {
        return '<a class="dropdown-item' + (x.active ? ' active' : '') + '" href="#" data-c="tabs" data-cmd="go" data-id="' + x.id + '" title="' + esc(x.url) + '">' +
          acb.icon(x.favicon, x.title, x.url, 16) + '<span class="text-truncate"' + (x.asleep ? ' style="opacity:.6"' : '') + '>' + esc(x.title) + '</span>' +
          (x.asleep ? '<i class="fas fa-moon ms-auto" title="' + esc(t('sleep.asleep')) + '"></i>' : '') + '</a>';
      }).join('') : far.length ? '' : '<div class="px-3 py-2 small muted">' + esc(t('fav.nothing')) + '</div>') + far.join('') + '</div>';
      return;
    }
    const closed = d.closed || [];
    const sets = d.sets || [];
    rest.innerHTML =
      item('fas fa-table-columns', t(d.vertical ? 'tabs.horizontal' : 'tabs.vertical'), 'data-c="toggleVertical"', key('toggleVertical', 'Ctrl+Shift+,')) +
      item('fas fa-rotate-left', t('tabs.reopen'), 'data-c="reopen"', 'Ctrl+Shift+T') +
      item('far fa-star', t('tabs.addAllFav'), 'data-c="addAllFav"') + hr +
      item('fas fa-moon', t('sleep.others'), 'data-c="tabs" data-cmd="sleepOthers"' + (d.awake ? '' : dis), d.asleep ? t('sleep.count', d.asleep) : '') +
      item('far fa-clone', t('tabs.closeDupes'), 'data-c="tabs" data-cmd="closeDuplicates"' + (d.dupes ? '' : dis), d.dupes ? String(d.dupes) : '') +
      item('fas fa-layer-group', t('grp.bySite'), 'data-c="tabs" data-cmd="groupBySite"') +
      item('fas fa-layer-group', t('sets.save'), 'data-c="tabs" data-cmd="saveSet"') +
      (sets.length ? '<div class="px-3 pt-2 pb-1 small muted">' + esc(t('sets.title')) + '</div>' + sets.map(function (x) {
        return '<div class="dropdown-item" data-c="tabs" data-cmd="openSet" data-set="' + esc(x.id) + '" title="' + esc(t('sets.open')) + '"><i class="fas fa-folder-tree"></i>' +
          '<span class="text-truncate flex-grow-1">' + esc(x.name) + '</span><span class="kbd">' + esc(t('grp.count', x.count)) + '</span>' +
          '<button class="tb-btn" data-c="tabs" data-cmd="removeSet" data-set="' + esc(x.id) + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></div>';
      }).join('') : '') + remotePcs(d.remote) + hr +
      '<div class="px-3 pb-1 small muted">' + esc(t('tabs.recentlyClosed')) + '</div>' +
      (closed.length ? closed.map(function (c, i) {
        return '<a class="dropdown-item" href="#" data-c="reopen" data-i="' + i + '" title="' + esc(c.url) + '">' + acb.icon(c.favicon, c.title, c.url, 16)
          + '<span class="text-truncate">' + esc(c.title || c.url) + '</span></a>';
      }).join('') : '<div class="px-3 pb-2 small muted">' + esc(t('tabs.noneClosed')) + '</div>');
  }

  function tabmenu() {
    box.className = 'dropdown-menu show flyout menu py-2';
    wide(280);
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
      c('closeOthers', 'far fa-window-restore', 'tabm.closeOthers', d.count > 1) +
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
      '<i class="caret fas fa-chevron-right' + (open ? ' open' : '') + '"></i><i class="ficon fas ' + (open ? 'fa-folder-open' : 'fa-folder') + ' text-warning"></i>' +
      '<span class="t">' + esc(n.title) + '</span>' +
      (n.root ? '' : '<span class="acts"><button class="tb-btn" data-c="favEdit" data-id="' + esc(n.id) + '" title="' + esc(t('favm.edit')) + '"><i class="fas fa-pen"></i></button>' +
        '<button class="tb-btn" data-c="favRemove" data-id="' + esc(n.id) + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></span>') + '</div>';
    if (open) h += '<div class="kids">' + kidsHtml(n, depth) + '</div>';
    return h;
  }

  function kidsHtml(n, depth) {
    return (n.children || []).length ? n.children.map(function (c) { return favRow(c, depth + 1); }).join('')
      : '<div class="px-3 py-1 small muted">' + esc(t('fav.folderEmpty')) + '</div>';
  }

  function findNode(id) {
    let hit = null;
    (function walk(n) {
      if (!n || hit) return;
      if (n.id === id) { hit = n; return; }
      (n.children || []).forEach(walk);
    })({ children: [data.node, data.bar, data.other] });
    return hit;
  }

  // a folder opens and closes in place: the arrow turns, the contents slide in or fold away
  function toggleFolderRow(row, id) {
    const n = findNode(id);
    const open = openFolders[id] = !openFolders[id];
    if (!n) { if (kind === 'folder') folder(); else renderTree(); size(); return; }
    const caret = row.querySelector('.caret'), icon = row.querySelector('.ficon');
    if (caret) caret.classList.toggle('open', open);
    if (icon) { icon.classList.toggle('fa-folder-open', open); icon.classList.toggle('fa-folder', !open); }
    let kids = row.nextElementSibling;
    if (kids && !kids.classList.contains('kids')) kids = null;
    if (open) {
      if (kids) kids.remove();
      kids = document.createElement('div');
      kids.className = 'kids kids-in';
      kids.innerHTML = kidsHtml(n, 0);
      Array.prototype.forEach.call(kids.children, function (c, i) { c.style.animationDelay = Math.min(i * 16, 180) + 'ms'; });
      row.after(kids);
      size();
      setTimeout(function () { kids.classList.remove('kids-in'); }, 500);
    } else if (kids) {
      const k = kids;
      k.style.height = k.offsetHeight + 'px';
      k.offsetHeight;
      k.classList.add('kids-out');
      k.style.height = '0px';
      let done = false;
      const end = function () { if (done) return; done = true; k.remove(); size(); };
      k.addEventListener('transitionend', end);
      setTimeout(end, 320);
    }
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
    wide(260);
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
    if (st === 'InProgress') acts = (d.canPause === false ? '' : b('pause', 'fas fa-pause', 'dl.pause')) + b('cancel', 'fas fa-xmark', 'dl.cancel');   // 3.1: a server without parts can't pause
    else if (st === 'Paused') acts = b('resume', 'fas fa-play', 'dl.resume') + b('cancel', 'fas fa-xmark', 'dl.cancel');
    else if (st === 'Completed') {
      const ext = (d.name.split('.').pop() || '').toLowerCase();
      const video = /^(mp4|mkv|avi|mov|webm|m4v|ts|wmv|flv|mpg|mpeg)$/.test(ext), audio = /^(mp3|flac|wav|ogg|m4a|aac|opus|wma|ape)$/.test(ext);
      if (video) acts += b('player', 'fas fa-circle-play', 'dl.toPlayer');
      if (audio) acts += b('music', 'fas fa-music', 'dl.toMusic');
      if (video || audio) acts += b('convert', 'fas fa-arrows-rotate', 'dl.toConvert');
      if (d.torrent) acts += b('client', 'fas fa-magnet', 'dl.toClient');
      acts += b('show', 'far fa-folder', 'dl.showInFolder') + b('remove', 'fas fa-xmark', 'dl.removeFromList');
    }
    else acts = b('retry', 'fas fa-rotate-right', 'dl.retry') + b('remove', 'fas fa-xmark', 'dl.removeFromList');
    const statusCls = st === 'Failed' ? 'text-danger' : d.sent ? 'text-success' : 'muted';
    const statusIcon = st === 'Failed' ? '<i class="fas fa-triangle-exclamation me-1"></i>' : d.sent ? '<i class="fas fa-check me-1"></i>' : '';
    const done = st === 'Completed';
    return '<div class="list-group-item d-flex gap-3 py-2 align-items-start dl-row">' +
      '<i class="' + dlIcon(d.name) + ' fa-lg ' + (st === 'InProgress' ? 'text-primary' : 'muted') + ' mt-1" style="width:22px;text-align:center"></i>' +
      '<div class="flex-grow-1 overflow-hidden"><div class="dl-name" title="' + esc(d.name) + '">' + esc(d.name) + '</div>' +
      (done ? '<a href="#" class="dl-open small" data-c="dl" data-cmd="open" data-id="' + d.id + '">' + esc(t('dl.openFile')) + '</a>' : '') +
      (st === 'InProgress' || st === 'Paused' ? '<div class="progress my-1" style="height:4px"><div class="progress-bar" style="width:' + Math.round(d.progress * 100) + '%"></div></div>' : '') +
      (done && !d.sent ? '' : '<div class="small ' + statusCls + ' text-truncate">' + statusIcon + esc(d.status) + '</div>') + '</div>' +
      '<div class="d-flex align-items-center dl-acts">' + acts + '</div></div>';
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
      '<div class="small muted mt-1">' + esc(d.adOn ? t('shield.count', d.blocked) + (d.popups ? ' · ' + t('shield.popups', d.popups) : '') : t('shield.offEverywhere')) + '</div>' +
      (d.adOn && d.blockedSite ? '<div class="small muted">' + esc(t('stats.site', d.blockedSite)) + '</div>' : '') +
      (d.adOn && d.web ? '<a href="#" class="small d-inline-block mt-1" data-c="run" data-cmd="pickElement"><i class="fas fa-eye-slash me-1"></i>' + esc(t('cmd.pickElement')) + '</a>' : '') + '</div>' +
      (d.web ? '<div class="border-top mt-3 pt-3"><div class="form-check form-switch d-flex align-items-center ps-0 gap-2"><label class="form-check-label flex-grow-1" for="dk"><i class="fas fa-moon text-primary me-2"></i>' +
        esc(t('dark.site')) + '</label><input class="form-check-input ms-0" type="checkbox" id="dk"' + (d.dark ? ' checked' : '') + '></div></div>' : '') +
      '<div class="border-top mt-3 pt-2 mx-n2">' +
      item('fas fa-cookie-bite', t('site.clearCookies'), 'data-c="siteCookies"') +
      item('fas fa-key', t('site.passwords', d.logins || 0), 'data-c="settings" data-s="passwords"') + '</div>' +
      (d.web ? '<div class="border-top mt-2 pt-2"><div class="small fw-semibold mb-2">' + esc(t('site.perms')) + '</div>' +
        (d.perms || []).map(function (p) {
          return '<div class="d-flex align-items-center gap-2 mb-1"><span class="flex-grow-1 small">' + esc(p.name) + '</span>' +
            '<select class="form-select form-select-sm" style="width:130px" data-perm="' + esc(p.key) + '">' +
            ['', 'allow', 'block'].map(function (v) { return '<option value="' + v + '"' + (p.value === v ? ' selected' : '') + '>' + esc(t('perm.v.' + (v || 'ask'))) + '</option>'; }).join('') +
            '</select></div>';
        }).join('') +
        (d.zoom ? '<div class="small muted mt-1">' + esc(t('site.zoom', d.zoom)) + '</div>' : '') +
        '<a href="#" class="small" data-c="sitePermReset">' + esc(t('site.reset')) + '</a></div>' : '');
    document.getElementById('ad').onchange = function (e) { send('siteAd', { on: e.target.checked }); };
    box.querySelectorAll('[data-perm]').forEach(function (el) { el.onchange = function () { send('sitePerm', { perm: el.dataset.perm, value: el.value }); }; });
    const dk = document.getElementById('dk');
    if (dk) dk.onchange = function () { send('sitePerm', { perm: 'DarkMode' }); };
  }

  // ------------------------------------------------------------------ address bar suggestions

  function suggest() {
    box.className = 'dropdown-menu show flyout p-0 py-2 sugg';
    box.style.width = (data.width || 600) + 'px';
    box.innerHTML = (data.items || []).map(function (s, i) {
      const ic = s.kind === 'search' ? '<i class="fas fa-magnifying-glass muted" style="width:16px"></i>'
        : s.kind === 'go' ? '<i class="fas fa-globe muted" style="width:16px"></i>'
        : s.kind === 'fav' ? '<i class="fas fa-star text-warning" style="width:16px"></i>'
        : s.kind === 'scope' ? '<i class="fas fa-at muted" style="width:16px"></i>'
        : s.kind === 'none' ? '<i class="fas fa-circle-info muted" style="width:16px"></i>'
        : s.kind === 'tab' ? (s.icon ? acb.icon(s.icon, s.text, '', 16) : '<i class="fas fa-table-columns muted" style="width:16px"></i>')
        : acb.icon(s.icon, s.text, s.url, 16);
      return '<div class="row-item' + (i === data.sel ? ' sel' : '') + '" data-c="open" data-url="' + esc(s.url) + '">' + ic +
        '<span class="text-truncate">' + esc(s.text) + '</span>' + (s.detail ? '<span class="d">— ' + esc(s.detail) + '</span>' : '') +
        (s.kind === 'tab' ? '<span class="badge rounded-pill text-bg-light ms-auto"><i class="fas fa-arrow-right-to-bracket"></i></span>' : '') + '</div>';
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
      item('far fa-star', t('grp.toFav'), 'data-c="groupCmd" data-cmd="fav"') +
      item('far fa-snowflake', t('grp.freeze'), 'data-c="groupCmd" data-cmd="freeze"') + hr +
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


  // ------------------------------------------------------------------ the page's right-click menu (like Edge's)

  let pmSub = false;
  function pagemenu() {
    box.className = 'dropdown-menu show flyout menu py-2';
    wide(310);
    const d = data;
    function p(cmd, icon, text, on, kbd, arg) {
      return '<a class="dropdown-item" href="#" data-c="pm" data-cmd="' + cmd + '"' + (arg !== undefined ? ' data-arg="' + esc(arg) + '"' : '') +
        (on === false ? dis : '') + '><i class="' + (icon || '') + '"></i><span class="lb">' + esc(text) + '</span>' + (kbd ? '<span class="kbd">' + esc(kbd) + '</span>' : '') + '</a>';
    }
    if (pmSub) {
      box.innerHTML =
        '<a class="dropdown-item fw-semibold" href="#" data-c="pmBack"><i class="fas fa-chevron-left"></i>' + esc(t('pm.moreTools')) + '</a>' + hr +
        p('siteSettings', 'fas fa-sliders', t('pm.siteSettings'), d.web) +
        p('split', 'fas fa-table-columns', t('cmd.split')) +
        p('printPreview', 'fas fa-file-pdf', t('cmd.printPreview'), d.page) +
        p('tasks', 'fas fa-gauge-high', t('cmd.taskManager'), true, 'Shift+Esc') +
        p('devtools', 'fas fa-code', t('menu.devtools'), true, 'F12');
      return;
    }
    let h = '';
    if (d.link) {
      if (d.torrent) h += p('linkClient', 'fas fa-magnet', t('ctx.toClient'));
      else {
        h += p('linkTab', 'fas fa-plus', t('ctx.linkTab')) + p('linkWindow', 'far fa-window-maximize', t('ctx.linkWindow')) +
             p('linkPrivate', 'fas fa-user-secret', t('ctx.linkPrivate')) + p('linkSplit', 'fas fa-table-columns', t('pm.linkSplit'));
        if (d.videoLink) h += p('linkPlayer', 'fas fa-circle-play', t('media.player')) + p('linkMusic', 'fas fa-music', t('media.music')) +
                             p('linkVideoDl', 'fas fa-file-arrow-down', t('pm.videoDownload'));
        h += hr + p('linkSave', 'fas fa-download', t('ctx.linkSave'));
      }
      h += p('linkCopy', 'fas fa-link', t('ctx.linkCopy')) + p('linkReading', 'fas fa-glasses', t('pm.linkReading')) + hr;
    }
    if (d.media === 'image' && d.src) {
      h += p('imageTab', 'far fa-image', t('ctx.imageTab')) + p('imageSave', 'fas fa-download', t('ctx.imageSave')) +
           p('imageCopy', 'far fa-copy', t('pm.imageCopy')) + p('imageCopyLink', 'fas fa-link', t('ctx.imageCopy')) + hr;
    }
    if (d.media === 'video' || d.media === 'audio') {
      if (d.media === 'video') h += p('videoPlayer', 'fas fa-circle-play', t('media.player')) + p('pip', 'far fa-window-restore', t('media.pip'));
      if (d.src && d.src.indexOf('blob:') !== 0) h += p('videoSave', 'fas fa-download', t('pm.videoSave')) + p('videoCopyLink', 'fas fa-link', t('pm.videoCopyLink'));
      h += hr;
    }
    if (d.editable) {
      if (d.misspelled) {
        h += (d.suggestions || []).map(function (sg) { return '<a class="dropdown-item fw-semibold" href="#" data-c="pm" data-cmd="spell" data-arg="' + esc(sg) + '"><i></i>' + esc(sg) + '</a>'; }).join('') +
             (d.suggestions && d.suggestions.length ? '' : '<div class="px-3 py-1 small muted">' + esc(t('pm.noSpell')) + '</div>') +
             p('addWord', 'fas fa-book', t('pm.addWord')) + hr;
      }
      h += p('undo', 'fas fa-rotate-left', t('edit.undo'), d.undo, 'Ctrl+Z') + p('redo', 'fas fa-rotate-right', t('edit.redo'), d.redo, 'Ctrl+Y') + hr +
           p('cut', 'fas fa-scissors', t('edit.cut'), d.cut, 'Ctrl+X') + p('copy', 'far fa-copy', t('edit.copy'), d.copy, 'Ctrl+C') +
           p('paste', 'far fa-paste', t('edit.paste'), d.paste, 'Ctrl+V') + p('pastePlain', 'far fa-clipboard', t('pm.pastePlain'), d.paste, 'Ctrl+Shift+V') +
           p('selectAll', 'fas fa-i-cursor', t('edit.selectAll'), d.selectAll, 'Ctrl+A');
      if (d.password) h += hr + p('genPassword', 'fas fa-key', t('pm.genPassword'));
      if (d.autofill) h += hr + (d.autofill.length ? d.autofill.map(function (a) { return p('autofill', 'far fa-address-card', t('pm.fill', a.title), true, '', a.id); }).join('')
                                                     : p('autofill', 'far fa-address-card', t('pm.addAddress'), true, '', ''));
      h += hr;
    } else if (d.hasSel) {
      h += p('copy', 'far fa-copy', t('edit.copy'), true, 'Ctrl+C') + p('searchSel', 'fas fa-magnifying-glass', t('ctx.search', d.engine, d.sel)) +
           p('translateSel', 'fas fa-language', t('pm.translateSel')) + p('readSel', 'fas fa-volume-high', t('pm.readSel')) + hr;
    }
    if (!d.link && !d.editable && !d.hasSel && d.media === 'none') {
      h += p('back', 'fas fa-arrow-left', t('pm.back'), d.canBack, key('back')) + p('forward', 'fas fa-arrow-right', t('pm.forward'), d.canFwd, key('forward')) +
           p('reload', 'fas fa-rotate-right', t('nav.refresh'), true, key('reload')) + hr +
           p('savePage', 'far fa-floppy-disk', t('cmd.savePage'), d.page, key('savePage')) + p('print', 'fas fa-print', t('menu.print'), d.page, key('print')) + hr +
           p('qr', 'fas fa-qrcode', t('cmd.qr'), d.web) + hr +
           p('readAloud', 'fas fa-volume-high', t(d.speaking ? 'ra.stop' : 'cmd.readAloud'), d.page, key('readAloud')) +
           p('translate', 'fas fa-language', d.translated ? t('tr.original') : t('ctx.translate', d.lang), d.web) +
           (d.readerable ? p('reader', 'fas fa-book-open', t('menu.reader'), true, key('reader')) : '') + darkRow(d.dark, d.web) + hr +
           p('capture', 'fas fa-camera', t('menu.capture'), d.page, key('capture')) +
           p('addReading', 'fas fa-glasses', t(d.reading ? 'pm.inReading' : 'cmd.addReading'), d.page && !d.reading) +
           (d.videoPage ? p('pageVideoDl', 'fas fa-file-arrow-down', t('pm.videoDownload')) +
                          p('pagePlayer', 'fas fa-circle-play', t('media.player')) + p('pageMusic', 'fas fa-music', t('media.music')) +
                          p('pageConvert', 'fas fa-film', t('media.convert')) : '') +
           more('pmMore') + hr;
    }
    h += p('viewSource', 'fas fa-code', t('ctx.viewSource'), d.page, key('viewSource')) + p('inspect', 'fas fa-magnifying-glass-plus', t('ctx.inspect'), true, 'Ctrl+Shift+I');
    box.innerHTML = h.replace(/(<div class="dropdown-divider"><\/div>)+/g, hr).replace(/^<div class="dropdown-divider"><\/div>/, '');
  }

  // ------------------------------------------------------------------ QR code of the page

  function qr() {
    box.className = 'dropdown-menu show flyout p-3 text-center';
    box.style.width = '320px';
    let img = '';
    try {
      const q = qrcode(0, 'M');
      q.addData(data.url || '');
      q.make();
      img = q.createDataURL(6, 2);
    } catch (e) { img = ''; }
    box.innerHTML = '<div class="fw-semibold mb-2"><i class="fas fa-qrcode me-2"></i>' + esc(t('cmd.qr')) + '</div>' +
      (img ? '<img src="' + img + '" style="width:250px;height:250px;image-rendering:pixelated;background:#fff;border-radius:8px">' : '<div class="muted">—</div>') +
      '<div class="small muted text-truncate my-2" title="' + esc(data.url) + '">' + esc(data.url) + '</div>' +
      '<div class="small muted mb-2">' + esc(t('qr.hint')) + '</div>' +
      '<a class="btn btn-sm btn-outline-primary" download="qr.png" href="' + img + '"><i class="fas fa-download me-1"></i>' + esc(t('qr.save')) + '</a>';
  }

  // ------------------------------------------------------------------ reading list and collections

  let rlFilter = 'unread', rlCol = '';
  function reading() {
    box.className = 'dropdown-menu show flyout p-0 menu';
    box.style.width = '400px';
    const d = data;
    const cols = d.collections || [];
    const items = (d.items || []).filter(function (i) {
      return (rlFilter === 'all' || (rlFilter === 'unread') === !i.read) && (!rlCol || i.collection === rlCol);
    });
    box.innerHTML =
      '<div class="head border-bottom"><i class="fas fa-glasses"></i><span class="ttl">' + esc(t('rl.title')) + '</span>' +
      (d.canAdd ? '<button class="btn btn-sm btn-primary ms-auto" data-c="rlAdd"><i class="fas fa-plus me-1"></i>' + esc(t('rl.addThis')) + '</button>' : '') + '</div>' +
      '<div class="d-flex gap-2 px-3 py-2 border-bottom align-items-center">' +
      '<select class="form-select form-select-sm" id="rlFilter" style="width:auto">' +
      ['unread', 'read', 'all'].map(function (f) { return '<option value="' + f + '"' + (rlFilter === f ? ' selected' : '') + '>' + esc(t('rl.' + f)) + '</option>'; }).join('') + '</select>' +
      '<select class="form-select form-select-sm" id="rlCol"><option value="">' + esc(t('rl.allCollections')) + '</option>' +
      cols.map(function (c) { return '<option' + (rlCol === c ? ' selected' : '') + '>' + esc(c) + '</option>'; }).join('') + '</select>' +
      '<button class="tb-btn" data-c="reading" data-cmd="newCollection" title="' + esc(t('rl.newCollection')) + '"><i class="fas fa-folder-plus"></i></button>' +
      (rlCol ? '<button class="tb-btn" data-c="reading" data-cmd="removeCollection" data-col="' + esc(rlCol) + '" title="' + esc(t('rl.removeCollection')) + '"><i class="far fa-trash-can"></i></button>' : '') +
      '</div><div class="scroll py-1" style="max-height:420px">' +
      (items.length ? items.map(function (i) {
        return '<div class="dropdown-item" data-c="reading" data-cmd="open" data-id="' + i.id + '" title="' + esc(i.url) + '">' + acb.icon(i.favicon, i.title, i.url, 16) +
          '<div class="flex-grow-1 overflow-hidden"><div class="text-truncate' + (i.read ? ' muted' : '') + '">' + esc(i.title || i.url) + '</div>' +
          '<div class="small muted text-truncate">' + esc((i.collection ? i.collection + ' · ' : '') + i.date) + '</div></div>' +
          '<button class="tb-btn" data-c="reading" data-cmd="read" data-id="' + i.id + '" data-on="' + (!i.read) + '" title="' + esc(t(i.read ? 'rl.markUnread' : 'rl.markRead')) + '"><i class="' + (i.read ? 'fas fa-rotate-left' : 'fas fa-check') + '"></i></button>' +
          (cols.length ? '<span class="tb-btn rl-mv" title="' + esc(t('rl.move')) + '"><i class="far fa-folder"></i><select class="rl-move" data-id="' + i.id + '"><option value="">—</option>' +
            cols.map(function (c) { return '<option' + (i.collection === c ? ' selected' : '') + '>' + esc(c) + '</option>'; }).join('') + '</select></span>' : '') +
          '<button class="tb-btn" data-c="reading" data-cmd="remove" data-id="' + i.id + '" title="' + esc(t('btn.remove')) + '"><i class="fas fa-xmark"></i></button></div>';
      }).join('') : '<div class="px-3 py-4 text-center small muted">' + esc(t('rl.empty')) + '</div>') + '</div>';
    document.getElementById('rlFilter').onchange = function (e) { rlFilter = e.target.value; reading(); size(); };
    document.getElementById('rlCol').onchange = function (e) { rlCol = e.target.value; reading(); size(); };
    box.querySelectorAll('.rl-move').forEach(function (el) {
      el.onclick = function (e) { e.stopPropagation(); };
      el.onchange = function () { send('reading', { cmd: 'move', id: el.dataset.id, collection: el.value }); };
    });
  }

  // ------------------------------------------------------------------ Ctrl+Q: everything in one search

  let palQ = '', palSel = 0, palRes = [];
  function palette() {
    box.className = 'dropdown-menu show flyout p-0 menu';
    box.style.width = '560px';
    box.innerHTML = '<div class="p-2 border-bottom"><input class="form-control" id="pq" spellcheck="false" placeholder="' + esc(t('pal.placeholder')) + '" value="' + esc(palQ) + '"></div>' +
      '<div class="scroll py-1" id="pr" style="max-height:440px"></div>';
    const q = document.getElementById('pq');
    q.oninput = function () { palQ = q.value; palSel = 0; palRender(); size(); };
    q.onkeydown = function (e) {
      if (e.key === 'ArrowDown') { palSel = Math.min(palRes.length - 1, palSel + 1); palRender(); e.preventDefault(); }
      else if (e.key === 'ArrowUp') { palSel = Math.max(0, palSel - 1); palRender(); e.preventDefault(); }
      else if (e.key === 'Enter') { palGo(palRes[palSel]); e.preventDefault(); }
      else if (e.key === 'Escape') send('closeFlyout');
    };
    setTimeout(function () { q.focus(); q.select(); }, 30);
    palRender();
  }

  function palGo(r) {
    if (!r) { if (palQ.trim()) send('run', { kind: 'search', text: palQ }); return; }
    send('run', r.run);
    palQ = '';
  }

  function palRender() {
    const d = data, ql = palQ.trim().toLowerCase();
    function hit(s) { return !ql || (s || '').toLowerCase().indexOf(ql) >= 0; }
    const res = [];
    (d.commands || []).filter(function (c) { return hit(c.name); }).slice(0, ql ? 8 : 12).forEach(function (c) {
      res.push({ icon: '<i class="fas fa-terminal muted" style="width:16px"></i>', text: c.name, detail: c.key, group: t('pal.commands'), run: { kind: 'cmd', cmd: c.cmd } });
    });
    if (ql) {
      (d.tabs || []).filter(function (x) { return hit(x.title) || hit(x.url); }).slice(0, 6).forEach(function (x) {
        res.push({ icon: acb.icon(x.favicon, x.title, x.url, 16), text: x.title, detail: x.url, group: t('pal.tabs'), run: { kind: 'tab', win: x.win, id: x.id } });
      });
      (d.favs || []).filter(function (x) { return hit(x.title) || hit(x.url); }).slice(0, 6).forEach(function (x) {
        res.push({ icon: '<i class="fas fa-star text-warning" style="width:16px"></i>', text: x.title, detail: x.url, group: t('pal.favs'), run: { kind: 'url', url: x.url } });
      });
      (d.hist || []).filter(function (x) { return hit(x.title) || hit(x.url); }).slice(0, 6).forEach(function (x) {
        res.push({ icon: '<i class="fas fa-clock-rotate-left muted" style="width:16px"></i>', text: x.title || x.url, detail: x.url, group: t('pal.history'), run: { kind: 'url', url: x.url } });
      });
      res.push({ icon: '<i class="fas fa-magnifying-glass muted" style="width:16px"></i>', text: palQ, detail: '', group: t('pal.search'), run: { kind: 'search', text: palQ } });
    }
    palRes = res;
    let last = '';
    document.getElementById('pr').innerHTML = res.map(function (r, i) {
      const g = r.group !== last ? '<div class="px-3 pt-2 pb-1 small muted">' + esc(r.group) + '</div>' : '';
      last = r.group;
      return g + '<div class="dropdown-item' + (i === palSel ? ' active' : '') + '" data-c="palGo" data-i="' + i + '">' + r.icon +
        '<span class="text-truncate">' + esc(r.text) + '</span>' + (r.detail ? '<span class="kbd text-truncate" style="max-width:220px">' + esc(r.detail) + '</span>' : '') + '</div>';
    }).join('');
  }

  // ------------------------------------------------------------------ profiles

  function profiles() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '300px';
    const d = data;
    box.innerHTML = '<div class="px-3 pb-1 small muted">' + esc(t('prof.title')) + '</div>' +
      (d.profiles || []).map(function (p) {
        const me = p.folder === d.current;
        return '<div class="dropdown-item" data-c="profile" data-cmd="open" data-folder="' + esc(p.folder) + '">' +
          '<span class="gsw-dot" style="background:' + p.color + '"></span><span class="flex-grow-1' + (me ? ' fw-semibold' : '') + '">' + esc(p.name) + '</span>' +
          (me ? '<i class="fas fa-check text-primary"></i>' : p.folder ? '<button class="tb-btn" data-c="profile" data-cmd="remove" data-folder="' + esc(p.folder) + '" title="' + esc(t('prof.remove')) + '"><i class="far fa-trash-can"></i></button>' : '') + '</div>';
      }).join('') + hr +
      item('fas fa-user-plus', t('prof.add'), 'data-c="profile" data-cmd="add"') +
      '<div class="px-3 pt-1 small muted">' + esc(t('prof.hint')) + '</div>';
  }

  // the list under a page's field: logins, a strong password, addresses, cards, what was typed before
  function autofill() {
    box.className = 'dropdown-menu show flyout py-1 autofill';
    box.style.width = Math.min(440, Math.max(260, (data.anchorW || 0))) + 'px';
    const items = data.items || [];
    box.innerHTML = items.map(function (x, i) {
      const manage = x.type === 'manage' || x.type === 'manageCards';
      return (manage ? hr : '') + '<div class="af-row dropdown-item' + (x.sel ? ' active' : '') + '" data-c="af" data-i="' + i + '">' +
        '<i class="fas ' + esc(x.icon || 'fa-pen') + (manage ? ' muted' : '') + '" style="width:16px;text-align:center"></i>' +
        '<div class="flex-grow-1 overflow-hidden"><div class="text-truncate' + (x.type === 'genpw' ? ' fw-semibold' : '') + '">' + esc(x.title) + '</div>' +
        (x.detail ? '<div class="small muted text-truncate' + (x.type === 'genpw' ? ' mono' : '') + '">' + esc(x.detail) + '</div>' : '') + '</div>' +
        (x.del ? '<span class="af-del" data-c="afDel" data-i="' + i + '" title="' + esc(t('af.delete')) + '"><i class="fas fa-xmark"></i></span>' : '') + '</div>';
    }).join('');
  }

  // workspaces: each opens in a window of its own
  function workspaces() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '300px';
    const list = data.list || [];
    box.innerHTML = '<div class="px-3 pb-1 d-flex align-items-center"><span class="small muted flex-grow-1">' + esc(t('ws.title')) + '</span></div>' +
      list.map(function (w) {
        return '<div class="dropdown-item ws-row' + (w.id === data.current ? ' active' : '') + '" data-c="ws" data-cmd="open" data-id="' + w.id + '">' +
          '<span class="ws-sq" style="background:' + esc(w.color) + '"></span><span class="flex-grow-1 text-truncate">' + esc(w.name) + '</span>' +
          '<span class="small muted">' + esc(t('ws.tabs', w.tabs)) + '</span>' +
          '<button class="tb-btn" data-c="wsRename" data-id="' + w.id + '" title="' + esc(t('btn.edit')) + '"><i class="fas fa-pen"></i></button>' +
          '<button class="tb-btn" data-c="ws" data-cmd="delete" data-id="' + w.id + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></div>';
      }).join('') + (list.length ? hr : '<div class="px-3 pb-2 small muted">' + esc(t('ws.hint')) + '</div>') +
      '<div class="px-3 py-1"><input class="form-control form-control-sm" id="wsNewName" placeholder="' + esc(t('ws.namePh')) + '"></div>' +
      item('fas fa-plus', t('ws.new'), 'data-c="wsNew"') +
      (data.current ? '' : item('fas fa-arrow-right-to-bracket', t('ws.fromWindow'), 'data-c="wsNew" data-move="1"'));
  }

  // the preview of a tab under the mouse
  function preview() {
    box.className = 'dropdown-menu show flyout p-0 overflow-hidden tab-preview';
    box.style.width = '280px';
    box.innerHTML = '<div class="px-3 pt-2 pb-2"><div class="fw-semibold text-truncate">' + esc(data.title || '') + '</div>' +
      '<div class="small muted text-truncate">' + esc(data.url || '') + '</div>' +
      (data.asleep ? '<div class="small mt-1" style="color:var(--bs-primary)"><i class="fas fa-moon me-1"></i>' + esc(t('pv.asleep')) + '</div>' : '') + '</div>' +
      (data.img ? '<img src="' + data.img + '" style="display:block;width:100%;border-top:1px solid var(--bs-border-color)">' : '');
  }

  // "Now playing": media of all tabs
  function nowplaying() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '360px';
    const list = data.list || [];
    function b(cmd, icon, tip, x) {
      return '<button class="tb-btn" data-c="np" data-cmd="' + cmd + '" data-win="' + x.win + '" data-id="' + x.id + '" title="' + esc(t(tip)) + '"><i class="' + icon + '"></i></button>';
    }
    box.innerHTML = '<div class="px-3 pb-1 small muted">' + esc(t('np.title')) + '</div>' +
      (list.length ? list.map(function (x) {
        return '<div class="d-flex align-items-center gap-2 px-3 py-1">' + acb.icon(x.favicon, x.title, '', 18) +
          '<div class="flex-grow-1 overflow-hidden" data-c="np" data-cmd="go" data-win="' + x.win + '" data-id="' + x.id + '" style="cursor:default">' +
          '<div class="text-truncate">' + esc(x.title) + '</div><div class="small muted text-truncate">' +
          (x.playing ? '<i class="fas fa-volume-high me-1" style="color:var(--bs-primary)"></i>' : '<i class="fas fa-pause me-1"></i>') + esc(x.site) + '</div></div>' +
          b('prev', 'fas fa-backward-step', 'np.prev', x) + b('toggle', x.playing ? 'fas fa-pause' : 'fas fa-play', x.playing ? 'np.pause' : 'np.play', x) +
          b('next', 'fas fa-forward-step', 'np.next', x) + b('mute', x.muted ? 'fas fa-volume-xmark' : 'fas fa-volume-low', 'tab.mute', x) +
          b('pip', 'fas fa-up-right-from-square', 'np.pip', x) + '</div>';
      }).join('') : '<div class="px-3 py-2 small muted">' + esc(t('np.none')) + '</div>') +
      '<div class="px-3 pt-1 small muted">' + esc(t(data.keys ? 'np.keysSystem' : 'np.keys')) + '</div>';
  }

  // the extensions button
  function extensions() {
    box.className = 'dropdown-menu show flyout menu py-2';
    box.style.width = '320px';
    const list = (data.list || []).filter(function (e) { return e.enabled; });
    box.innerHTML = '<div class="px-3 pb-1 small muted">' + esc(t('settings.extensions')) + '</div>' +
      (list.length ? list.map(function (e) {
        return '<div class="dropdown-item" data-c="ext" data-cmd="popup" data-id="' + e.id + '">' +
          (e.icon ? '<img src="' + e.icon + '" width="18" height="18" style="border-radius:4px">' : '<i class="fas fa-puzzle-piece"></i>') +
          '<span class="flex-grow-1 text-truncate">' + esc(e.name) + '</span>' +
          (e.options ? '<button class="tb-btn" data-c="ext" data-cmd="options" data-id="' + e.id + '" title="' + esc(t('ext.options')) + '"><i class="fas fa-gear"></i></button>' : '') + '</div>';
      }).join('') : '<div class="px-3 py-2 small muted">' + esc(t('ext.none')) + '</div>') + hr +
      item('fas fa-sliders', t('ext.manage'), 'data-c="settings" data-s="extensions"') +
      item('fab fa-chrome', t('ext.openStore'), 'data-c="open" data-url="https://chromewebstore.google.com/" data-new="1"');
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
        if (favQuery && favQuery.trim() && kind !== 'folder') { openFolders[ds.id] = !openFolders[ds.id]; renderTree(); return; }
        toggleFolderRow(el, ds.id);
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
      case 'run': send('run', { kind: 'cmd', cmd: ds.cmd }); return;
      case 'pm': send('pm', { cmd: ds.cmd, arg: ds.arg || '' }); return;
      case 'ext': e.stopPropagation(); send('ext', { cmd: ds.cmd, id: ds.id }); return;
      case 'np': e.stopPropagation(); send('np', { cmd: ds.cmd, win: +ds.win, id: +ds.id }); return;
      case 'af': send('af', { i: +ds.i }); return;
      case 'ws': e.stopPropagation(); send('ws', { cmd: ds.cmd, id: ds.id }); return;
      case 'wsNew': send('ws', { cmd: 'new', name: (document.getElementById('wsNewName') || {}).value || '', move: !!ds.move }); return;
      case 'wsRename': {
        e.stopPropagation();
        const row = el.closest('.ws-row');
        const span = row && row.querySelector('.flex-grow-1');
        if (!span || span.querySelector('input')) return;
        const w = (data.list || []).find(function (x) { return x.id === ds.id; });
        span.innerHTML = '<input class="form-control form-control-sm" value="' + esc(w ? w.name : '') + '">';
        const inp = span.querySelector('input');
        inp.focus(); inp.select();
        inp.addEventListener('click', function (ev) { ev.stopPropagation(); });
        inp.addEventListener('keydown', function (ev) {
          ev.stopPropagation();
          if (ev.key === 'Enter' && inp.value.trim()) send('ws', { cmd: 'rename', id: ds.id, name: inp.value.trim() });
          if (ev.key === 'Escape') { workspaces(); size(); }
        });
        return;
      }
      case 'afDel': e.stopPropagation(); send('af', { i: +ds.i, cmd: 'del' }); return;
      case 'darkSite':
        e.stopPropagation();
        data.dark = !data.dark;
        el.querySelector('input').checked = data.dark;
        send('sitePerm', { perm: 'DarkMode' });
        return;
      case 'menuMore': menuSub = true; menu(); box.scrollTop = 0; size(); return;
      case 'menuBack': menuSub = false; menu(); size(); return;
      case 'pmMore': pmSub = true; pagemenu(); size(); return;
      case 'pmBack': pmSub = false; pagemenu(); size(); return;
      case 'sitePermReset': send('sitePerm', { perm: 'reset' }); return;
      case 'rlAdd': send('reading', { cmd: 'add', collection: rlCol }); return;
      case 'reading':
        if (ds.cmd !== 'open') e.stopPropagation();
        send('reading', { cmd: ds.cmd, id: ds.id || '', on: ds.on === 'true', collection: ds.col || '' });
        if (ds.cmd === 'removeCollection') rlCol = '';
        return;
      case 'remotePc': e.stopPropagation(); remoteOpen = remoteOpen === ds.pc ? '' : ds.pc; tabRest(); size();
        { const all = document.querySelector('[data-cmd="openRemote"]'); if (all) all.scrollIntoView({ block: 'nearest' }); }
        return;
      case 'palGo': palGo(palRes[+ds.i]); return;
      case 'profile': e.stopPropagation(); send('profile', { cmd: ds.cmd, folder: ds.folder || '' }); return;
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
                  edit: edit, groupmenu: groupmenu, media: media, translate: translate, capture: capture,
                  pagemenu: pagemenu, qr: qr, reading: reading, palette: palette, profiles: profiles, extensions: extensions, preview: preview, nowplaying: nowplaying, autofill: autofill, workspaces: workspaces };
  acb.on('show', function (m) {
    if (m.kind !== kind) { favQuery = ''; histQuery = ''; }
    if (m.kind === 'tabactions' && kind !== 'tabactions') tabQuery = '';
    if (m.kind === 'pagemenu') pmSub = false;
    if (m.kind === 'menu') menuSub = false;
    if (m.max) document.documentElement.style.setProperty('--max', Math.max(120, m.max - 18) + 'px');
    narrow();
    if (m.kind === 'palette' && kind !== 'palette') { palQ = ''; palSel = 0; }
    kind = m.kind;
    data = m.data || {};
    box.scrollTop = 0;
    (kinds[kind] || menu)();
    if (kind !== 'suggest' && kind !== 'preview' && kind !== 'autofill') { box.classList.remove('pop'); void box.offsetWidth; box.classList.add('pop'); }
    size();
  });
  // live updates while open (downloads progress, suggestions, favorites changed)
  acb.on('update', function (m) {
    if (m.kind !== kind) return;
    data = m.data || {};
    if (kind === 'favorites') renderTree();
    else if (kind === 'history') renderHistory();
    else if (kind === 'tabactions') { tabRest(); size(); }
    else if (kind === 'reading') { reading(); size(); }
    else { kinds[kind](); size(); }
  });
})();
