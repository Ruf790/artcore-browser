// The browser window's frame: title bar with tabs, toolbar, favorites bar, info / find strips, vertical tab pane.
// The pages themselves are windows of their own that the program puts over #page.
(function () {
  'use strict';
  const $ = function (id) { return document.getElementById(id); };
  const send = acb.send, t = acb.t, esc = acb.esc;

  let state = { vertical: true, collapsed: false, paneWidth: 250, favBar: 'newtab', home: false, favBtn: true, histBtn: true, dlBtn: true, priv: false };
  let tabs = [];
  let groups = {};
  let nav = { url: '', display: '', internal: true, secure: false, canBack: false, canFwd: false, loading: false, blocked: 0, adOn: true, starred: false, zoom: 100, newTab: true };
  let editing = false;
  let shownDisplay = '';

  // ------------------------------------------------------------------ layout: where the page goes

  let lastRect = '';
  function reportLayout() {
    const r = $('page').getBoundingClientRect();
    const sr = $('sidePage').getBoundingClientRect();
    const sideOn = !$('side').classList.contains('d-none');
    const key = [r.left, r.top, r.width, r.height, sideOn, sr.left, sr.top, sr.width, sr.height].map(function (v) { return typeof v === 'number' ? Math.round(v) : v; }).join(',');
    if (key === lastRect) return;
    lastRect = key;
    send('layout', { x: r.left, y: r.top, w: r.width, h: r.height, side: { x: sr.left, y: sr.top, w: sideOn ? sr.width : 0, h: sideOn ? sr.height : 0 } });
  }
  new ResizeObserver(reportLayout).observe($('page'));
  new ResizeObserver(reportLayout).observe($('sidePage'));

  // ------------------------------------------------------------------ the side panel
  let side = { open: false, apps: [], show: true };
  const appIcons = { notes: 'fas fa-note-sticky', telegram: 'fab fa-telegram', chatgpt: 'fas fa-robot', whatsapp: 'fab fa-whatsapp',
                     ytmusic: 'fab fa-youtube', translate: 'fas fa-language' };
  function renderSide() {
    $('sidestrip').classList.toggle('d-none', !side.show);
    $('side').classList.toggle('d-none', !side.open);
    $('side').style.width = (side.width || 400) + 'px';
    $('sideTitle').textContent = side.title || '';
    $('sidestrip').innerHTML = (side.apps || []).map(function (a) {
      const ic = appIcons[a.key] ? '<i class="' + appIcons[a.key] + '"></i>' : acb.icon('', a.name, a.url, 18);
      return '<button class="tb-btn' + (a.url === side.app ? ' on' : '') + '" data-side="' + esc(a.url) + '" title="' + esc(a.name) + '">' + ic + '</button>';
    }).join('') + '<div class="sep"></div><button class="tb-btn" id="sideAdd" title="' + esc(t('side.add')) + '"><i class="fas fa-plus"></i></button>';
    reportLayout();
  }
  acb.on('side', function (m) { side = m; renderSide(); });
  $('sidestrip').addEventListener('click', function (e) {
    const b = e.target.closest('[data-side]');
    if (b) { send('side', { cmd: 'open', url: b.dataset.side }); return; }
    if (e.target.closest('#sideAdd')) send('side', { cmd: 'add' });
  });
  $('sidestrip').addEventListener('contextmenu', function (e) {
    const b = e.target.closest('[data-side]');
    if (b && b.dataset.side.indexOf('artcore:') !== 0) send('side', { cmd: 'remove', url: b.dataset.side });
  });
  $('sideClose').onclick = function () { send('side', { cmd: 'close' }); };
  $('sideTab').onclick = function () { send('side', { cmd: 'toTab' }); };
  (function () {
    let drag = false, startX = 0, startW = 0;
    $('sideGrip').addEventListener('pointerdown', function (e) { drag = true; startX = e.clientX; startW = $('side').getBoundingClientRect().width; $('sideGrip').setPointerCapture(e.pointerId); });
    $('sideGrip').addEventListener('pointermove', function (e) {
      if (!drag) return;
      side.width = Math.max(280, Math.min(900, startW + (startX - e.clientX)));
      $('side').style.width = side.width + 'px';
    });
    $('sideGrip').addEventListener('pointerup', function () { if (!drag) return; drag = false; send('side', { cmd: 'width', w: Math.round(side.width) }); });
  })();
  $('bSplit').onclick = function () { send('run', { kind: 'cmd', cmd: 'split' }); };
  $('bRead').onclick = function () { send('flyout', { kind: 'reading', rect: rectOf($('bRead')) }); };
  $('bNow').onclick = function () { send('flyout', { kind: 'nowplaying', rect: rectOf($('bNow')) }); };
  $('bExt').onclick = function () { send('flyout', { kind: 'extensions', rect: rectOf($('bExt')) }); };
  $('bCap').onclick = function () { send('flyout', { kind: 'capture', rect: rectOf($('bCap')) }); };
  $('bTop').onclick = function () { send('onTop'); };
  $('bEff').onclick = function () { send('settings', { section: 'appearance' }); };
  $('bWs').onclick = function () { send('flyout', { kind: 'workspaces', rect: rectOf($('bWs')) }); };
  $('profBadge').onclick = function () { send('flyout', { kind: 'profiles', rect: rectOf($('profBadge')) }); };
  $('bAvatar').onclick = function () { send('flyout', { kind: 'profiles', rect: rectOf($('bAvatar')) }); };
  window.addEventListener('resize', reportLayout);

  function rectOf(el) {
    const r = el.getBoundingClientRect();
    return { x: r.left, y: r.top, w: r.width, h: r.height };
  }

  // ------------------------------------------------------------------ title bar

  function isDragArea(e) {
    return e.target.id === 'drag' || e.target.id === 'titlebar' || e.target.id === 'htabs' || e.target.id === 'wintitle'
      || (e.target.closest && e.target.closest('#wintitle'));
  }
  $('titlebar').addEventListener('mousedown', function (e) {
    if (e.button === 0 && isDragArea(e)) { e.preventDefault(); send('drag'); }
  });
  $('titlebar').addEventListener('dblclick', function (e) { if (isDragArea(e)) send('maxToggle'); });
  $('bMin').onclick = function () { send('min'); };
  $('bMax').onclick = function () { send('maxToggle'); };
  $('bClose').onclick = function () { send('closeWindow'); };
  $('tabActions').onclick = function () { send('flyout', { kind: 'tabactions', rect: rectOf($('tabActions')) }); };
  $('hNew').onclick = $('vNew').onclick = function () { send('newTab'); };
  $('vCollapse').onclick = function () { send('collapsePane'); };

  // ------------------------------------------------------------------ tabs

  function tabIcon(tb) {
    if (tb.loading) return '<span class="spinner-border spin"></span>';
    return acb.icon(tb.favicon, tb.title, tb.url, 16);
  }

  function tabHtml(tb, vertical) {
    const cls = (vertical ? 'vtab' : 'htab') + (tb.active ? ' active' : '') + (tb.pinned && !vertical ? ' pinned' : '') + (tb.asleep ? ' asleep' : '')
      + (tb.group && !vertical ? ' grouped' : '');
    const snd = tb.audible || tb.muted
      ? '<i class="snd fas ' + (tb.muted ? 'fa-volume-xmark' : 'fa-volume-high') + '" data-act="mute" title="' + esc(t('tab.mute')) + '"></i>' : '';
    const g = tb.group ? groups[tb.group] : null;
    return '<div class="' + cls + '" data-id="' + tb.id + '" title="' + esc(tb.title + (tb.asleep ? ' · ' + t('sleep.asleep') : '')) + '"' + (g && !vertical ? ' style="--gc:' + g.color + '"' : '') + '>' + tabIcon(tb)
      + '<span class="t">' + esc(tb.title) + '</span>' + (tb.split ? '<i class="fas fa-table-columns split-mark" title="' + esc(t('cmd.split')) + '"></i>' : '') + snd
      + (tb.pinned ? '' : '<span class="x" data-act="close" title="' + esc(t('tab.close')) + '"><i class="fas fa-xmark"></i></span>') + '</div>';
  }

  function groupTitle(g) { return g.title || ''; }

  function vGroupHead(g) {
    return '<div class="vghead" data-gid="' + esc(g.id) + '" title="' + esc((g.title || t('grp.unnamed')) + ' · ' + t('grp.count', g.count)) + '">' +
      '<span class="gdot"></span><span class="t">' + esc(g.title || t('grp.unnamed')) + '</span><span class="gcount">' + g.count + '</span>' +
      '<i class="fas fa-chevron-down caret"></i></div>';
  }

  function hGroupHead(g) {
    const title = groupTitle(g);
    return '<div class="hgroup' + (title ? '' : ' notitle') + '" data-gid="' + esc(g.id) + '" style="--gc:' + g.color + '" title="' +
      esc((g.title || t('grp.unnamed')) + ' · ' + t('grp.count', g.count)) + '">' + esc(title) +
      (g.collapsed && title ? '<span class="gcount">' + g.count + '</span>' : '') + '</div>';
  }

  // tabs in order, a group's header before its first tab; a collapsed group shows only the header
  function tabsHtml(list, vertical) {
    let html = '', cur = null;
    list.forEach(function (tb) {
      const g = tb.group ? groups[tb.group] : null;
      if (g !== cur) {
        if (cur && vertical) html += '</div></div>';
        cur = g;
        if (g) html += vertical
          ? '<div class="vgroup' + (g.collapsed ? ' collapsed' : '') + '" style="--gc:' + g.color + '">' + vGroupHead(g) + '<div class="vgtabs">'
          : hGroupHead(g);
      }
      if (!(g && g.collapsed && !vertical)) html += tabHtml(tb, vertical);
    });
    if (cur && vertical) html += '</div></div>';
    return html;
  }

  function renderTabs() {
    if (state.vertical) {
      $('htabs').innerHTML = '';
      const pinned = tabs.filter(function (x) { return x.pinned; });
      $('vpinned').classList.toggle('d-none', pinned.length === 0);
      $('vpinned').innerHTML = pinned.map(function (tb) {
        return '<div class="p vtab' + (tb.active ? ' active' : '') + (tb.asleep ? ' asleep' : '') + '" data-id="' + tb.id + '" title="' + esc(tb.title) + '">' + tabIcon(tb) + '</div>';
      }).join('');
      $('vtabs').innerHTML = tabsHtml(tabs.filter(function (x) { return !x.pinned; }), true);
      const a = tabs.find(function (x) { return x.active; });
      $('wtIcon').innerHTML = a ? tabIcon(a) : '';
      $('wtText').textContent = a ? a.title : '';
      const act = document.querySelector('#vtabs .active');
      if (act) act.scrollIntoView({ block: 'nearest' });
    } else {
      $('vtabs').innerHTML = '';
      $('vpinned').innerHTML = '';
      $('htabs').innerHTML = tabs.filter(function (x) { return x.pinned; }).map(function (tb) { return tabHtml(tb, false); }).join('') +
        tabsHtml(tabs.filter(function (x) { return !x.pinned; }), false);
      fitTabs();
      send('tabCentres', { xs: Array.prototype.map.call(document.querySelectorAll('.htab[data-id]'), function (el) { const r = el.getBoundingClientRect(); return r.left + r.width / 2; }) });
    }
  }

  function fitTabs() {
    if (state.vertical) return;
    const strip = $('titlebar');
    const pinned = tabs.filter(function (x) { return x.pinned; }).length;
    const n = Math.max(1, document.querySelectorAll('.htab:not(.pinned)').length);
    let heads = 0;
    document.querySelectorAll('.hgroup').forEach(function (el) { heads += el.getBoundingClientRect().width + 8; });
    const avail = strip.clientWidth - 36 - 36 - 36 - 8 - 138 - 60 - pinned * 46 - heads - ($('privBadge').classList.contains('d-none') ? 0 : 110);
    const w = Math.max(56, Math.min(248, Math.floor(avail / n) - 4));   // Edge: wide tabs, up to ~250 px
    document.querySelectorAll('.htab:not(.pinned)').forEach(function (el) { el.style.width = w + 'px'; });
  }
  window.addEventListener('resize', fitTabs);

  // click, middle click, right click, drag to reorder
  let drag = null;
  function tabFrom(e) { return e.target.closest('[data-id]'); }

  // the self-test follows the mouse here (window.__acbTrace)
  ['pointerdown', 'pointerup', 'pointercancel', 'lostpointercapture', 'dragstart'].forEach(function (n) {
    document.addEventListener(n, function (e) {
      if (window.__acbTrace) send('trace', { text: 'shell ' + n + ' ' + e.clientX + ',' + e.clientY + ' target=' + (e.target.className || e.target.tagName) + ' drag=' + JSON.stringify(drag && { id: drag.id, moved: drag.moved, out: drag.out }) });
    }, true);
  });
  let traceMoves = 0;
  document.addEventListener('pointermove', function (e) {
    if (window.__acbTrace && drag && traceMoves++ % 4 === 0) send('trace', { text: 'shell move ' + e.clientX + ',' + e.clientY + ' buttons=' + e.buttons });
  }, true);

  // Chromium's own drag and drop of a favicon picture would swallow the tab drag (and hold the mouse)
  document.addEventListener('dragstart', function (e) { if (e.target.closest && e.target.closest('[data-id], [data-gid]')) e.preventDefault(); }, true);

  document.addEventListener('pointerdown', function (e) {
    const el = tabFrom(e);
    if (!el || e.button !== 0) return;
    const act = e.target.closest('[data-act]');
    if (act) return;
    send('activate', { id: +el.dataset.id });
    drag = { id: +el.dataset.id, x: e.clientX, y: e.clientY, moved: false, el: el };
  });
  // Dragging a tab (like Edge): the tab follows the mouse, the others slide out of its way; the order changes once, on release.
  function dragEls() {
    const sel = state.vertical ? '#vtabs [data-id]' : '.htab[data-id]';
    return Array.prototype.filter.call(document.querySelectorAll(sel), function (el) { return el.offsetParent !== null; });
  }
  function startVisualDrag() {
    const els = dragEls();
    const idx = els.findIndex(function (el) { return +el.dataset.id === drag.id; });
    if (idx < 0) return false;
    const me = tabs.find(function (x) { return x.id === drag.id; });
    const pinned = !!(me && me.pinned);
    let lo = idx, hi = idx;
    function samePin(el) { const t2 = tabs.find(function (x) { return x.id === +el.dataset.id; }); return !!(t2 && t2.pinned) === pinned; }
    while (lo > 0 && samePin(els[lo - 1])) lo--;
    while (hi < els.length - 1 && samePin(els[hi + 1])) hi++;
    drag.els = els; drag.idx = idx; drag.target = idx; drag.lo = lo; drag.hi = hi;
    drag.rects = els.map(function (el) { return el.getBoundingClientRect(); });
    drag.el = els[idx];
    drag.el.classList.add('tab-dragging');
    els.forEach(function (el, i) { if (i !== idx) el.classList.add('tab-shifting'); });
    document.body.classList.add('tabs-dragging');
    return true;
  }
  function placeVisualDrag(e) {
    const horiz = !state.vertical, R = drag.rects, r0 = R[drag.idx];
    let d = horiz ? e.clientX - drag.x : e.clientY - drag.y;
    const minD = horiz ? R[drag.lo].left - r0.left : R[drag.lo].top - r0.top;
    const maxD = horiz ? R[drag.hi].right - r0.right : R[drag.hi].bottom - r0.bottom;
    d = Math.max(minD - 6, Math.min(maxD + 6, d));
    drag.el.style.transform = horiz ? 'translateX(' + d + 'px)' : 'translateY(' + d + 'px)';
    // the leading edge of the dragged tab passing the middle of a neighbour moves it (as in Chrome and Edge)
    const lead = d < 0 ? (horiz ? r0.left : r0.top) + d : (horiz ? r0.right : r0.bottom) + d;
    let t2 = drag.idx;
    for (let i = drag.idx + 1; i <= drag.hi; i++) if (d > 0 && lead > (horiz ? R[i].left + R[i].width / 2 : R[i].top + R[i].height / 2)) t2 = i;
    for (let i = drag.idx - 1; i >= drag.lo; i--) if (d < 0 && lead < (horiz ? R[i].left + R[i].width / 2 : R[i].top + R[i].height / 2)) t2 = i;
    drag.target = t2;
    // the others make room: by the dragged tab's size plus the gap between tabs
    const gap = drag.els.length > 1 ? Math.max(0, horiz ? R[Math.min(1, R.length - 1)].left - R[0].right : R[Math.min(1, R.length - 1)].top - R[0].bottom) : 0;
    const size = (horiz ? r0.width : r0.height) + Math.min(gap, 12);
    drag.els.forEach(function (el, i) {
      if (i === drag.idx) return;
      let sh = 0;
      if (t2 > drag.idx && i > drag.idx && i <= t2) sh = -size;
      if (t2 < drag.idx && i >= t2 && i < drag.idx) sh = size;
      el.style.transform = sh ? (horiz ? 'translateX(' + sh + 'px)' : 'translateY(' + sh + 'px)') : '';
    });
  }
  function clearVisualDrag() {
    (drag && drag.els || []).forEach(function (el) { el.style.transform = ''; el.classList.remove('tab-dragging', 'tab-shifting', 'tab-settling'); });
    document.body.classList.remove('tabs-dragging');
  }
  let pendingTabs = null;

  document.addEventListener('pointermove', function (e) {
    if (!drag) return;
    if (!drag.moved && Math.abs(e.clientX - drag.x) + Math.abs(e.clientY - drag.y) < 6) return;
    if (!drag.moved) {
      drag.moved = true;
      hidePreview();
      if (!startVisualDrag()) { drag = null; return; }
    }
    // far from the strip: the tab will leave the window (into another window or a new one)
    const away = state.vertical ? (e.clientX > $('vpane').getBoundingClientRect().right + 60 || e.clientX < -30)
                                : (e.clientY > $('titlebar').getBoundingClientRect().bottom + 50 || e.clientY < -30);
    drag.out = away || e.clientX < -30 || e.clientX > window.innerWidth + 30;
    document.body.classList.toggle('tearing', drag.out);
    if (drag.out) {
      drag.els.forEach(function (el, i) { if (i !== drag.idx) el.style.transform = ''; });
      drag.target = drag.idx;
      return;
    }
    placeVisualDrag(e);
  });
  document.addEventListener('pointerup', function (e) {
    const d = drag;
    drag = null;
    document.body.classList.remove('tearing');
    if (!d || !d.moved || !d.els) return;
    if (d.out) {
      d.els.forEach(function (el) { el.style.transform = ''; el.classList.remove('tab-dragging', 'tab-shifting'); });
      document.body.classList.remove('tabs-dragging');
      send('tearOff', { id: d.id, sx: e.screenX, sy: e.screenY });
      return;
    }
    // the tab settles into its place, then the order changes for real
    const horiz = !state.vertical, R = d.rects, r0 = R[d.idx], t2 = d.target;
    const off = t2 === d.idx ? 0 : t2 > d.idx ? (horiz ? R[t2].right - r0.right : R[t2].bottom - r0.bottom)
                                              : (horiz ? R[t2].left - r0.left : R[t2].top - r0.top);
    d.el.classList.add('tab-settling');
    d.el.style.transform = off ? (horiz ? 'translateX(' + off + 'px)' : 'translateY(' + off + 'px)') : '';
    setTimeout(function () {
      d.els.forEach(function (el) { el.style.transform = ''; el.classList.remove('tab-dragging', 'tab-shifting', 'tab-settling'); });
      document.body.classList.remove('tabs-dragging');
      if (t2 !== d.idx) {
        const targetId = +d.els[t2].dataset.id;
        const from = tabs.findIndex(function (x) { return x.id === d.id; });
        const to = tabs.findIndex(function (x) { return x.id === targetId; });
        if (from >= 0 && to >= 0) {
          const moved = tabs.splice(from, 1)[0];
          tabs.splice(to, 0, moved);
          send('moveTab', { id: d.id, to: to });
        }
      }
      if (pendingTabs) { const m = pendingTabs; pendingTabs = null; applyTabs(m); }
      else renderTabs();
    }, 150);
  });
  document.addEventListener('pointercancel', function () {
    if (drag && drag.els) clearVisualDrag();
    drag = null;
    if (pendingTabs) { const m = pendingTabs; pendingTabs = null; applyTabs(m); }
  });

  // a preview of the tab under the mouse (after a short wait)
  let pvTimer = 0, pvId = 0;
  function hidePreview() {
    clearTimeout(pvTimer);
    if (pvId) { pvId = 0; send('tabPreviewHide'); }
  }
  document.addEventListener('pointerover', function (e) {
    const el = e.target.closest && e.target.closest('.htab[data-id], .vtab[data-id]');
    if (!el) { if (!e.target.closest || !e.target.closest('[data-id]')) hidePreview(); return; }
    const id = +el.dataset.id;
    if (id === pvId || drag) return;
    clearTimeout(pvTimer);
    pvTimer = setTimeout(function () {
      pvId = id;
      const r = el.getBoundingClientRect();
      send('tabPreview', { id: id, rect: state.vertical ? { x: r.right + 4, y: r.top - 8, w: 0, h: 0 } : { x: r.left, y: r.bottom - 2, w: r.width, h: 0 } });
    }, pvId ? 120 : 650);
  });
  document.addEventListener('pointerleave', hidePreview);
  document.addEventListener('pointerdown', hidePreview, true);
  window.addEventListener('blur', hidePreview);

  // links, addresses and text dropped on the tab strip open in a new tab
  function stripDrop(e) { return e.target.closest && e.target.closest('#titlebar, #vpane'); }
  document.addEventListener('dragover', function (e) {
    if (!stripDrop(e)) return;
    e.preventDefault();
    e.dataTransfer.dropEffect = 'copy';
    document.body.classList.add('dropping');
  });
  document.addEventListener('dragleave', function (e) { if (!e.relatedTarget) document.body.classList.remove('dropping'); });
  document.addEventListener('drop', function (e) {
    document.body.classList.remove('dropping');
    if (!stripDrop(e)) return;
    e.preventDefault();
    const dt = e.dataTransfer;
    const text = dt.getData('text/uri-list') || dt.getData('URL') || dt.getData('text/plain') || '';
    const over = e.target.closest('[data-id]');
    if (text) send('dropOpen', { text: text, before: over ? +over.dataset.id : 0 });
  });

  document.addEventListener('click', function (e) {
    const el = tabFrom(e);
    if (!el) return;
    const act = e.target.closest('[data-act]');
    if (act && act.dataset.act === 'close') send('closeTab', { id: +el.dataset.id });
    if (act && act.dataset.act === 'mute') send('muteTab', { id: +el.dataset.id });
  });
  document.addEventListener('click', function (e) {
    const gh = e.target.closest('[data-gid]');
    if (gh && e.button === 0) send('groupCmd', { gid: gh.dataset.gid, cmd: 'collapse' });
  });
  document.addEventListener('auxclick', function (e) {
    const el = tabFrom(e);
    if (el && e.button === 1) { e.preventDefault(); send('closeTab', { id: +el.dataset.id }); }
  });
  let editMenu = false;
  document.addEventListener('contextmenu', function (e) {
    e.preventDefault();
    const at = { x: e.clientX, y: e.clientY, w: 0, h: 0 };
    const inp = e.target.closest('input');
    if (inp) {
      if (document.activeElement !== inp) inp.focus();
      editMenu = true;
      send('editMenu', { addr: inp.id === 'addrInput', sel: inp.selectionStart !== inp.selectionEnd, text: inp.value.length > 0, rect: at });
      return;
    }
    const gh = e.target.closest('[data-gid]');
    if (gh) { send('flyout', { kind: 'groupmenu', gid: gh.dataset.gid, rect: at }); return; }
    const el = tabFrom(e);
    if (el) send('flyout', { kind: 'tabmenu', id: +el.dataset.id, rect: at });
  });
  function closeEditMenu() {
    if (!editMenu) return;
    editMenu = false;
    send('editMenuClose');
  }
  document.addEventListener('mousedown', function (e) { if (e.button !== 2) closeEditMenu(); }, true);
  document.addEventListener('keydown', closeEditMenu, true);
  acb.on('editMenuClosed', function () { editMenu = false; });
  // a new group: its name and color are asked right away, at its header
  acb.on('editGroup', function (m) {
    setTimeout(function () {
      const h = document.querySelector('[data-gid="' + m.gid + '"]');
      if (h) send('flyout', { kind: 'groupmenu', gid: m.gid, rect: rectOf(h) });
    }, 60);
  });

  // vertical pane width
  let split = null;
  $('splitter').addEventListener('pointerdown', function (e) {
    split = { x: e.clientX, w: $('vpane').getBoundingClientRect().width };
    $('splitter').setPointerCapture(e.pointerId);
  });
  $('splitter').addEventListener('pointermove', function (e) {
    if (!split) return;
    const w = Math.max(180, Math.min(520, split.w + e.clientX - split.x));
    $('vpane').style.width = w + 'px';
  });
  $('splitter').addEventListener('pointerup', function () {
    if (!split) return;
    split = null;
    send('paneWidth', { w: Math.round($('vpane').getBoundingClientRect().width) });
  });

  // ------------------------------------------------------------------ toolbar and address bar

  $('bBack').onclick = function () { send('back'); };
  $('bFwd').onclick = function () { send('forward'); };
  $('bReload').onclick = function () { send(nav.loading ? 'stop' : 'reload'); };
  $('bHome').onclick = function () { send('home'); };
  $('bFav').onclick = function () { send('flyout', { kind: 'favorites', rect: rectOf($('bFav')) }); };
  $('bHist').onclick = function () { send('flyout', { kind: 'history', rect: rectOf($('bHist')) }); };
  $('bDl').onclick = function () { send('flyout', { kind: 'downloads', rect: rectOf($('bDl')) }); };
  $('bMenu').onclick = function () { send('flyout', { kind: 'menu', rect: rectOf($('bMenu')) }); };
  $('bStar').onclick = function () { send('flyout', { kind: 'star', rect: rectOf($('bStar')) }); };
  $('bSite').onclick = function () {
    if (nav.internal) { focusAddress(''); return; }
    send('flyout', { kind: 'site', rect: rectOf($('bSite')) });
  };
  $('shield').onclick = function () { send('flyout', { kind: 'site', rect: rectOf($('shield')) }); };
  $('zoomPill').onclick = function () { send('zoom', { step: 0 }); };
  $('bReader').onclick = function () { send('reader'); };
  $('bTranslate').onclick = function () { send('flyout', { kind: 'translate', rect: rectOf($('bTranslate')) }); };
  $('bMedia').onclick = function () { send('flyout', { kind: 'media', rect: rectOf($('bMedia')) }); };

  const input = $('addrInput');
  input.addEventListener('focus', function () {
    editing = true;
    $('addr').classList.add('focus');
    setTimeout(function () { input.select(); }, 0);
  });
  input.addEventListener('blur', function () {
    editing = false;
    $('addr').classList.remove('focus');
    send('addrBlur');
    setTimeout(function () {
      if (editing) return;
      input.value = nav.display;
      // 3.2.2: a click into the page takes the focus from the whole frame, the field stays its active element: the address stood there
      // selected (grey), and came back selected with any click into the frame
      input.setSelectionRange(0, 0);
      input.scrollLeft = 0;
      if (document.activeElement === input) input.blur();
    }, 150);
  });
  input.addEventListener('input', function () {
    send('addrInput', { text: input.value, rect: rectOf($('addr')) });
  });
  input.addEventListener('keydown', function (e) {
    if (e.key === 'Enter') {
      e.preventDefault();
      send('go', { text: input.value, newTab: e.altKey });
    } else if (e.key === 'Escape') {
      e.preventDefault();
      send('addrKey', { key: 'Escape' });
      input.value = nav.display;
      input.select();
    } else if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      send('addrKey', { key: e.key });
    }
  });

  function focusAddress(text) {
    input.focus();
    if (text) { input.value = text; input.setSelectionRange(text.length, text.length); if (text[0] === '@') input.dispatchEvent(new Event('input')); }
    else input.select();
  }

  // ------------------------------------------------------------------ favorites bar

  function renderFavbar(m) {
    const items = m.items || [];
    $('favItems').innerHTML = items.length === 0 ? '<span class="empty">' + esc(t('fav.barEmpty')) + '</span>' : items.map(function (it) {
      const ic = it.folder ? '<i class="fas fa-folder text-warning"></i>' : acb.icon(it.favicon, it.title, it.url, 14);
      return '<a href="#" data-fav="' + esc(it.id) + '" data-folder="' + (it.folder ? 1 : 0) + '" data-url="' + esc(it.url || '') + '" title="'
        + esc(it.folder ? it.title : it.title + '\n' + it.url) + '">' + ic + '<span>' + esc(it.title) + '</span></a>';
    }).join('');
    $('otherFav').classList.toggle('d-none', !m.other);
  }
  $('favbar').addEventListener('click', function (e) {
    const a = e.target.closest('a');
    if (!a) return;
    e.preventDefault();
    if (a.id === 'otherFav') { send('flyout', { kind: 'folder', id: 'other', rect: rectOf(a) }); return; }
    if (a.dataset.folder === '1') send('flyout', { kind: 'folder', id: a.dataset.fav, rect: rectOf(a) });
    else send('open', { url: a.dataset.url, newTab: e.ctrlKey, background: e.ctrlKey });
  });
  $('favbar').addEventListener('auxclick', function (e) {
    const a = e.target.closest('a[data-url]');
    if (a && e.button === 1 && a.dataset.folder !== '1') { e.preventDefault(); send('open', { url: a.dataset.url, newTab: true, background: true }); }
  });
  $('favbar').addEventListener('contextmenu', function (e) {
    const a = e.target.closest('a[data-fav]');
    if (!a) return;
    e.preventDefault();
    send('flyout', { kind: 'favmenu', id: a.dataset.fav, rect: { x: e.clientX, y: e.clientY, w: 0, h: 0 } });
  });

  // ------------------------------------------------------------------ info strip (passwords, pop-ups), find strip

  let infoId = '';
  acb.on('info', function (m) {
    infoId = m.id || '';
    $('infobar').classList.toggle('d-none', !m.text);
    if (!m.text) return;
    $('infoIcon').className = 'fas ' + (m.icon || 'fa-circle-info') + ' text-primary';
    $('infoText').textContent = m.text;
    $('infoYes').textContent = m.yes || '';
    $('infoNo').textContent = m.no || '';
    $('infoYes').classList.toggle('d-none', !m.yes);
    $('infoNo').classList.toggle('d-none', !m.no);
  });
  $('infoYes').onclick = function () { send('info', { id: infoId, answer: 'yes' }); };
  $('infoNo').onclick = function () { send('info', { id: infoId, answer: 'no' }); };
  $('infoClose').onclick = function () { send('info', { id: infoId, answer: 'close' }); };

  const findInput = $('findInput');
  acb.on('find', function (m) {
    $('findbar').classList.toggle('d-none', !m.visible);
    if (m.visible && m.focus) { findInput.focus(); findInput.select(); }
    if (typeof m.count === 'number') $('findCount').textContent = m.count > 0 ? t('find.count', m.index, m.count) : (findInput.value ? t('find.none') : '');
  });
  findInput.addEventListener('input', function () { send('find', { text: findInput.value, forward: true, next: false }); });
  findInput.addEventListener('keydown', function (e) {
    if (e.key === 'Enter') { e.preventDefault(); send('find', { text: findInput.value, forward: !e.shiftKey, next: true }); }
    if (e.key === 'Escape') { e.preventDefault(); send('findClose'); }
  });
  $('findPrev').onclick = function () { send('find', { text: findInput.value, forward: false, next: true }); };
  $('findNext').onclick = function () { send('find', { text: findInput.value, forward: true, next: true }); };
  $('findClose').onclick = function () { send('findClose'); };

  // ------------------------------------------------------------------ messages from the program

  function applyState() {
    document.body.classList.toggle('private', state.priv);
    $('privBadge').classList.toggle('d-none', !state.priv);
    $('profBadge').classList.add('d-none');
    const pf = state.profile, av = $('bAvatar');
    av.title = pf ? pf.name : '';
    av.classList.toggle('has-color', !!(pf && pf.color));
    av.style.setProperty('--avc', pf && pf.color ? pf.color : '');
    $('avLetter').innerHTML = pf && pf.color && pf.name ? acb.esc(pf.name.trim().charAt(0).toUpperCase()) : '<i class="fas fa-user"></i>';
    if (state.profile) { $('profName').textContent = state.profile.name; $('profBadge').style.background = state.profile.color; }
    $('htabs').classList.toggle('d-none', state.vertical);
    $('hNew').classList.toggle('d-none', state.vertical);
    $('wintitle').classList.toggle('d-none', !state.vertical);
    $('vpane').classList.toggle('d-none', !state.vertical);
    $('vpane').classList.toggle('collapsed', state.collapsed);
    $('vpane').style.width = state.paneWidth + 'px';
    $('splitter').classList.toggle('d-none', !state.vertical || state.collapsed);
    $('collapseIcon').className = 'fas fa-sm ' + (state.collapsed ? 'fa-angles-right' : 'fa-angles-left');
    $('vCollapse').title = t(state.collapsed ? 'tabs.expand' : 'tabs.collapse');
    $('vtop').classList.toggle('flex-column', state.collapsed);
    $('bHome').classList.toggle('d-none', !state.home);
    $('updDot').classList.toggle('d-none', !state.update);
    applyToolbar();
    applyFavbarVisibility();
    renderTabs();
    applyNav();
    reportLayout();
  }

  // the buttons right of the address bar: order and visibility from Settings
  const TB = { split: 'bSplit', read: 'bRead', fav: 'bFav', hist: 'bHist', now: 'bNow', ext: 'bExt', capture: 'bCap', top: 'bTop', dl: 'bDl' };
  function applyToolbar() {
    const list = state.toolbar || [];
    list.forEach(function (x, i) {
      const el = $(TB[x.id]);
      if (!el) return;
      el.style.order = 10 + i;
      const auto = x.id === 'now' ? !!state.media : x.id === 'ext' ? !!state.ext : x.id === 'dl' ? !!nav.dlActive : false;
      el.classList.toggle('d-none', x.mode === 'hide' || (x.mode === 'auto' && !auto));
    });
    $('bTop').classList.toggle('on', !!state.onTop);
    $('bEff').classList.toggle('d-none', !state.eff);
    $('bEff').style.order = 98;
    $('bMenu').style.order = 99;
    const ws = state.ws;
    $('bWs').classList.toggle('in-ws', !!ws);
    $('bWs').classList.toggle('d-none', !ws && !state.wsAny && !!state.vertical);
    $('bWs').style.setProperty('--wsc', ws ? ws.color : '');
    $('wsName').textContent = ws ? ws.name : '';
    $('wsName').classList.toggle('d-none', !ws);
    $('wsIcon').className = ws ? 'fas fa-square' : 'fas fa-briefcase';
  }

  function applyFavbarVisibility() {
    const show = state.favBar === 'always' || (state.favBar === 'newtab' && nav.newTab);
    $('favbar').classList.toggle('d-none', !show);
  }

  function applyNav() {
    $('bBack').disabled = !nav.canBack;
    $('bFwd').disabled = !nav.canFwd;
    $('reloadIcon').className = 'fas ' + (nav.loading ? 'fa-xmark' : 'fa-rotate-right');
    $('bReload').title = t(nav.loading ? 'nav.stop' : 'nav.refresh');
    // the page changed while the address bar is focused but untouched: show the new address
    if (!editing || input.value === shownDisplay) { input.value = nav.display; if (editing) input.select(); }
    shownDisplay = nav.display;
    input.placeholder = t('address.hint', nav.engine || 'Google');
    const si = $('siteIcon');
    $('bSite').classList.remove('insecure');
    if (nav.internal) si.className = nav.newTab ? 'fas fa-magnifying-glass' : 'fas fa-gear';
    else if (nav.secure) si.className = 'fas fa-lock';
    else { si.className = 'fas fa-circle-info'; if (/^http:/i.test(nav.url)) $('bSite').classList.add('insecure'); }
    $('bStar').classList.toggle('d-none', nav.internal && !nav.readerOn);
    $('starIcon').className = nav.starred ? 'fas fa-star text-warning' : 'far fa-star';
    $('bStar').title = t(nav.starred ? 'fav.editTip' : 'fav.addTip');
    $('shield').classList.toggle('d-none', nav.internal);
    $('shield').classList.toggle('off', !nav.adOn);
    $('shieldCount').textContent = nav.adOn ? nav.blocked : t('shield.offShort');
    $('zoomPill').classList.toggle('d-none', nav.internal || nav.zoom === 100);
    $('bMedia').classList.toggle('d-none', !nav.media);
    $('bTranslate').classList.toggle('d-none', !nav.translate);
    $('bTranslate').classList.toggle('on', !!nav.translated);
    $('bReader').classList.toggle('d-none', !nav.reader && !nav.readerOn);
    $('bReader').classList.toggle('on', !!nav.readerOn);
    $('bReader').title = t(nav.readerOn ? 'reader.exitTip' : 'reader.tip');
    $('zoomPill').textContent = nav.zoom + '%';
    $('zoomPill').title = t('zoom.tip', nav.zoom);
    $('dlDot').classList.toggle('d-none', !nav.dlActive);
    applyToolbar();
    applyFavbarVisibility();
  }

  acb.on('init', function (m) { if (m.state) state = Object.assign(state, m.state); applyState(); });
  acb.on('state', function (m) { state = Object.assign(state, m.state); applyState(); });
  function applyTabs(m) {
    tabs = m.tabs || [];
    groups = {};
    (m.groups || []).forEach(function (g) { groups[g.id] = g; });
    renderTabs();
  }
  // while a tab is being dragged the strip isn't redrawn (it would jump); the last state comes after the drop
  acb.on('tabs', function (m) { if (drag && drag.els) { pendingTabs = m; return; } applyTabs(m); });
  acb.on('nav', function (m) { nav = Object.assign(nav, m.nav); applyNav(); reportLayout(); });
  acb.on('favbar', renderFavbar);
  acb.on('focusAddress', function (m) { focusAddress(m.text || ''); });
  acb.on('maximized', function (m) { $('maxIcon').className = m.on ? 'far fa-clone' : 'far fa-square'; });
  acb.on('fullscreen', function (m) { $('win').classList.toggle('fullscreen', !!m.on); setTimeout(reportLayout, 0); });
  acb.on('setAddress', function (m) { input.value = m.text; input.setSelectionRange(m.text.length, m.text.length); });
})();
