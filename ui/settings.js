// The settings page (artcore://settings/<section>). Every control with data-set="Name" is the setting Name;
// a change is sent at once, the program saves and applies it everywhere.
(function () {
  'use strict';
  const $ = function (id) { return document.getElementById(id); };
  const send = acb.send, t = acb.t, esc = acb.esc;
  let S = {}, extra = {};

  // ------------------------------------------------------------------ sections

  function show(section) {
    if (!document.getElementById(section)) section = 'appearance';
    document.querySelectorAll('section').forEach(function (s) { s.classList.toggle('on', s.id === section); });
    document.querySelectorAll('#nav .nav-link').forEach(function (a) { a.classList.toggle('active', a.dataset.s === section); });
    document.querySelector('.content').scrollTop = 0;
    if (location.pathname.replace(/\//g, '') !== section) history.replaceState(null, '', '/' + section);
  }
  $('nav').addEventListener('click', function (e) {
    const a = e.target.closest('[data-s]');
    if (!a) return;
    e.preventDefault();
    $('find').value = '';
    show(a.dataset.s);
  });
  $('find').addEventListener('input', function () {
    const q = $('find').value.trim().toLowerCase();
    if (!q) { show(document.querySelector('#nav .active') ? document.querySelector('#nav .active').dataset.s : 'appearance'); return; }
    document.querySelectorAll('section').forEach(function (s) { s.classList.toggle('on', s.textContent.toLowerCase().indexOf(q) >= 0); });
  });

  // ------------------------------------------------------------------ values

  function fill() {
    document.querySelectorAll('[data-set]').forEach(function (el) {
      const v = S[el.dataset.set];
      if (el.type === 'checkbox') el.checked = !!v;
      else if (el.type === 'radio') el.checked = el.value === v;
      else if (el.tagName === 'TEXTAREA') { if (document.activeElement !== el) el.value = Array.isArray(v) ? v.join('\n') : (v || ''); }
      else if (document.activeElement !== el) el.value = v == null ? '' : v;
    });
    $('customBox').classList.toggle('d-none', S.SearchEngine !== 'custom');
  }

  document.addEventListener('change', function (e) {
    const el = e.target.closest('[data-set]');
    if (!el) return;
    let v;
    if (el.type === 'checkbox') v = el.checked;
    else if (el.type === 'radio') { if (!el.checked) return; v = el.value; }
    else if (el.dataset.set === 'StartupPages' || el.dataset.set === 'SleepExcept') v = el.value.split(/\r?\n/).map(function (x) { return x.trim(); }).filter(Boolean);
    else v = el.value;
    S[el.dataset.set] = v;
    send('set', { key: el.dataset.set, value: v });
    fill();
  });

  // ------------------------------------------------------------------ lists from the program

  function renderExtra() {
    const x = extra;
    if (x.engines) {
      $('engines').innerHTML = x.engines.map(function (e) { return '<option value="' + esc(e.id) + '">' + esc(e.name) + '</option>'; }).join('') +
        '<option value="custom">' + esc(t('set.customEngine')) + '</option>';
    }
    if (x.ad) $('adStats').textContent = t('set.adStats', x.ad.network, x.ad.cosmetic);
    $('lists').innerHTML = (x.lists || []).map(function (l, i) {
      return '<li class="list-group-item d-flex align-items-center gap-3"><input class="form-check-input mt-0" type="checkbox" data-list="' + i + '"' + (l.enabled ? ' checked' : '') + '>' +
        '<div class="flex-grow-1 overflow-hidden"><div>' + esc(l.name) + '</div><div class="hint text-truncate">' +
        esc(l.updated ? t('set.listInfo', l.rules, l.updated) : t('set.listNever')) + ' · ' + esc(l.url) + '</div></div>' +
        (l.enabled ? '<span class="badge text-bg-success">' + esc(t('set.listOn')) + '</span>' : '<span class="badge text-bg-secondary">' + esc(t('set.listOff')) + '</span>') +
        (l.builtIn ? '' : '<button class="btn btn-sm btn-link text-danger" data-a="removeList" data-i="' + i + '"><i class="far fa-trash-can"></i></button>') + '</li>';
    }).join('');
    if (typeof x.myFilters === 'string' && document.activeElement !== $('myFilters')) $('myFilters').value = x.myFilters;
    $('allowed').innerHTML = (x.allowed || []).length ? x.allowed.map(function (s) {
      return '<li class="list-group-item d-flex align-items-center"><i class="fas fa-globe me-2 text-body-secondary"></i>' + esc(s) +
        '<button class="btn btn-sm btn-link text-danger ms-auto" data-a="removeAllowed" data-site="' + esc(s) + '"><i class="far fa-trash-can"></i></button></li>';
    }).join('') : '<li class="list-group-item hint">' + esc(t('set.allowedNone')) + '</li>';
    if (x.dlFolder) $('dlFolder').value = x.dlFolder;
    if (x.client !== undefined) {
      const cs = $('clientStatus');
      cs.className = 'alert py-2 mt-2 mb-2 small ' + (x.client ? 'alert-success' : 'alert-secondary');
      cs.innerHTML = x.client ? '<i class="fas fa-check me-1"></i>' + esc(t('set.clientFound', x.client)) : '<i class="fas fa-circle-info me-1"></i>' + esc(t('set.clientMissing'));
      $('getClient').classList.toggle('d-none', !!x.client);
    }
    $('profiles').innerHTML = (x.profiles || []).length ? x.profiles.map(function (p) {
      return '<li class="list-group-item d-flex align-items-center gap-3"><i class="' + browserIcon(p.browser) + ' fa-lg text-body-secondary" style="width:22px"></i>' +
        '<div class="flex-grow-1">' + esc(p.title) + '</div>' +
        (p.fav ? '<div class="form-check mb-0"><input class="form-check-input" type="checkbox" checked id="pf-' + esc(p.id) + '"><label class="form-check-label small" for="pf-' + esc(p.id) + '">' + esc(t('imp.fav')) + '</label></div>' : '') +
        (p.hist ? '<div class="form-check mb-0"><input class="form-check-input" type="checkbox" checked id="ph-' + esc(p.id) + '"><label class="form-check-label small" for="ph-' + esc(p.id) + '">' + esc(t('imp.hist')) + '</label></div>' : '') +
        '<button class="btn btn-sm btn-primary" data-a="importProfile" data-id="' + esc(p.id) + '">' + esc(t('imp.do')) + '</button></li>';
    }).join('') : '<li class="list-group-item hint">' + esc(t('set.importNone')) + '</li>';
    if (x.sleepChoices) $('sleepChoices').innerHTML = x.sleepChoices.map(function (q) { return '<option value="' + q.value + '">' + esc(q.name) + '</option>'; }).join('');
    if (x.about) {
      $('aVersion').textContent = t('about.version', x.about.version);
      $('aEngine').textContent = t('about.engine', x.about.engine);
      $('aPaths').textContent = t('about.paths', x.about.data) + (x.about.portable ? ' · ' + t('about.portable') : '');
    }
    renderPasswords();
    if (x.apps) $('apps').innerHTML = x.apps.map(function (a) {
      return '<li class="list-group-item d-flex align-items-center gap-3"><i class="fas ' + (a.path ? 'fa-circle-check text-success' : 'fa-circle-xmark text-body-secondary') + '"></i>' +
        '<div class="flex-grow-1 overflow-hidden"><div>' + esc(a.name) + ' — ' + esc(t(a.path ? 'set.appFound' : 'set.appMissing')) + '</div>' +
        (a.path ? '<div class="hint text-truncate">' + esc(a.path) + '</div>' : '') + '</div>' +
        '<button class="btn btn-sm btn-outline-secondary" data-a="pickApp" data-app="' + a.key + '">' + esc(t('set.appPick')) + '</button>' +
        (a.path ? '' : '<button class="btn btn-sm btn-link" data-a="getApp" data-app="' + a.key + '">' + esc(t('set.appGet')) + '</button>') + '</li>';
    }).join('');
    if (x.qualities) $('qualities').innerHTML = x.qualities.map(function (q) { return '<option value="' + q.value + '">' + esc(q.name) + '</option>'; }).join('');
    if (x.langs) $('langs').innerHTML = '<option value="">' + esc(t('set.uiLang')) + ' (' + esc(x.uiLang || '') + ')</option>' +
      x.langs.map(function (l) { return '<option value="' + esc(l.code) + '">' + esc(l.name) + '</option>'; }).join('');
    if (x.musicFolder !== undefined) $('musicFolder').value = x.musicFolder;
    if (x.captureFolder !== undefined) $('captureFolder').value = x.captureFolder;
    if (x.ytdlp !== undefined) $('ytdlpState').textContent = t('set.ytdlpState', t(x.ytdlp ? 'set.ytdlpReady' : 'set.ytdlpNone'));
    if (x.sync) {
      const y = x.sync;
      $('syncFolder').value = y.folder || '';
      $('syncKeyState').innerHTML = y.hasKey ? '<i class="fas fa-check text-success me-1"></i>' + esc(t('set.syncKeySet')) : '';
      $('syncNow').disabled = !(y.folder && y.hasKey);
      $('syncOff').classList.toggle('d-none', !(y.folder || y.hasKey));
      $('syncLast').textContent = y.folder ? t('set.syncLast', y.last || t('set.syncNever')) : '';
      $('syncPcs').textContent = (y.machines || []).length ? t('set.syncPcs', y.machines.join(', ')) : '';
      $('syncStatus').textContent = y.status || '';
      $('syncError').textContent = y.error || '';
    }
    $('neverList').innerHTML = (x.never || []).length ? x.never.map(function (o) {
      return '<li class="list-group-item d-flex align-items-center">' + esc(o) +
        '<button class="btn btn-sm btn-link text-danger ms-auto" data-a="removeNever" data-origin="' + esc(o) + '"><i class="far fa-trash-can"></i></button></li>';
    }).join('') : '<li class="list-group-item hint">' + esc(t('set.neverNone')) + '</li>';
  }

  function browserIcon(b) {
    const m = { 'Google Chrome': 'fab fa-chrome', 'Chromium': 'fab fa-chrome', 'Microsoft Edge': 'fab fa-edge', 'Opera': 'fab fa-opera', 'Opera GX': 'fab fa-opera',
                'Firefox': 'fab fa-firefox-browser', 'LibreWolf': 'fab fa-firefox-browser', 'Waterfox': 'fab fa-firefox-browser', 'Yandex': 'fab fa-yandex-international' };
    return m[b] || 'fas fa-globe';
  }

  function renderPasswords() {
    const q = $('pwFind').value.trim().toLowerCase();
    const list = (extra.passwords || []).filter(function (p) { return !q || p.origin.indexOf(q) >= 0 || p.user.toLowerCase().indexOf(q) >= 0; });
    $('pwCount').textContent = (extra.passwords || []).length;
    $('pwList').innerHTML = list.length ? list.map(function (p) {
      return '<li class="list-group-item d-flex align-items-center gap-3">' + acb.icon(p.favicon, p.origin.replace(/^https?:\/\//, ''), p.origin, 18) +
        '<div class="flex-grow-1 overflow-hidden"><div class="text-truncate">' + esc(p.origin.replace(/^https?:\/\//, '')) + '</div><div class="hint text-truncate">' + esc(p.user || '—') + '</div></div>' +
        '<span class="pw" data-pw="' + esc(p.id) + '">' + (p.shown ? esc(p.shown) : '••••••••') + '</span>' +
        '<button class="btn btn-sm btn-link" data-a="revealPw" data-id="' + esc(p.id) + '" title="' + esc(t('set.pwShow')) + '"><i class="far ' + (p.shown ? 'fa-eye-slash' : 'fa-eye') + '"></i></button>' +
        '<button class="btn btn-sm btn-link" data-a="copyPw" data-id="' + esc(p.id) + '" title="' + esc(t('set.pwCopy')) + '"><i class="far fa-copy"></i></button>' +
        '<button class="btn btn-sm btn-link text-danger" data-a="removePw" data-id="' + esc(p.id) + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></li>';
    }).join('') : '<li class="list-group-item hint">' + esc(t(q ? 'set.pwNothing' : 'set.pwNone')) + '</li>';
  }
  $('pwFind').addEventListener('input', renderPasswords);

  // ------------------------------------------------------------------ buttons

  document.addEventListener('click', function (e) {
    const go = e.target.closest('[data-go]');
    if (go) { e.preventDefault(); show(go.dataset.go); return; }
    const el = e.target.closest('[data-a]');
    if (!el) return;
    e.preventDefault();
    const a = el.dataset.a;
    switch (a) {
      case 'addList': send('action', { a: a, url: $('newList').value }); $('newList').value = ''; break;
      case 'removeList': send('action', { a: a, i: +el.dataset.i }); break;
      case 'saveFilters': send('action', { a: a, text: $('myFilters').value }); break;
      case 'removeAllowed': send('action', { a: a, site: el.dataset.site }); break;
      case 'clearData':
        send('action', { a: a, hours: +$('range').value, history: $('cHist').checked, cookies: $('cCookies').checked, cache: $('cCache').checked,
                         downloads: $('cDl').checked, passwords: $('cPw').checked });
        $('clearStatus').textContent = t('set.clearing');
        break;
      case 'importProfile': {
        const id = el.dataset.id;
        const f = document.getElementById('pf-' + id), h = document.getElementById('ph-' + id);
        send('action', { a: a, id: id, fav: !!(f && f.checked), hist: !!(h && h.checked) });
        break;
      }
      case 'revealPw': {
        const p = (extra.passwords || []).find(function (x) { return x.id === el.dataset.id; });
        if (p && p.shown) { p.shown = ''; renderPasswords(); } else send('action', { a: a, id: el.dataset.id });
        break;
      }
      case 'copyPw': case 'removePw': send('action', { a: a, id: el.dataset.id }); break;
      case 'removeNever': send('action', { a: a, origin: el.dataset.origin }); break;
      case 'pickApp': case 'getApp': send('action', { a: a, app: el.dataset.app }); break;
      case 'setSyncKey': send('action', { a: a, key: $('syncKey').value }); $('syncKey').value = ''; break;
      default: send('action', { a: a });
    }
  });
  document.addEventListener('change', function (e) {
    const l = e.target.closest('[data-list]');
    if (l) send('action', { a: 'toggleList', i: +l.dataset.list, on: l.checked });
  });

  // ------------------------------------------------------------------ messages from the program

  acb.on('init', function (m) {
    S = m.settings || {};
    extra = m.extra || {};
    renderExtra();
    fill();
    show(m.section || location.pathname.replace(/\//g, '') || 'appearance');
    document.title = t('settings.title');
    window.__acbReady = true;
  });
  acb.on('settings', function (m) {
    if (m.settings) S = m.settings;
    if (m.extra) extra = Object.assign(extra, m.extra);
    renderExtra();
    fill();
  });
  acb.on('status', function (m) {
    if (m.lists !== undefined) $('listsStatus').textContent = m.lists;
    if (m.clear !== undefined) $('clearStatus').textContent = m.clear;
    if (m.import !== undefined) $('importStatus').textContent = m.import;
    if (m.update !== undefined) $('updStatus').textContent = m.update;
    if (m.sync !== undefined) $('syncStatus').textContent = m.sync;
    if (m.pwImport !== undefined) $('pwImportStatus').textContent = m.pwImport;
  });
  acb.on('password', function (m) {
    const p = (extra.passwords || []).find(function (x) { return x.id === m.id; });
    if (p) { p.shown = m.value; renderPasswords(); }
  });
  acb.on('section', function (m) { show(m.section); });
})();
