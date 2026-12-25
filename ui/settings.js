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
    if (e.target.dataset && e.target.dataset.ext) { send('action', { a: 'extToggle', id: e.target.dataset.ext, on: e.target.checked }); return; }
    if (e.target.dataset && e.target.dataset.coe) {
      const what = Array.prototype.filter.call(document.querySelectorAll('[data-coe]'), function (c) { return c.checked; }).map(function (c) { return c.dataset.coe; });
      send('action', { a: 'coeWhat', what: what }); return;
    }
    if (e.target.dataset && e.target.dataset.tb) { send('action', { a: 'tbMode', id: e.target.dataset.tb, mode: e.target.value }); return; }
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
        (p.pw ? '<div class="form-check mb-0"><input class="form-check-input" type="checkbox" id="pp-' + esc(p.id) + '"><label class="form-check-label small" for="pp-' + esc(p.id) + '">' + esc(t('imp.pw')) + '</label></div>' : '') +
        (p.cards ? '<div class="form-check mb-0"><input class="form-check-input" type="checkbox" id="pc-' + esc(p.id) + '"><label class="form-check-label small" for="pc-' + esc(p.id) + '">' + esc(t('imp.cards')) + '</label></div>' : '') +
        '<button class="btn btn-sm btn-primary" data-a="importProfile" data-id="' + esc(p.id) + '">' + esc(t('imp.do')) + '</button></li>';
    }).join('') : '<li class="list-group-item hint">' + esc(t('set.importNone')) + '</li>';
    renderV23(x);
    renderV24(x);
    if (x.sleepChoices) $('sleepChoices').innerHTML = x.sleepChoices.map(function (q) { return '<option value="' + q.value + '">' + esc(q.name) + '</option>'; }).join('');
    if (x.about) {
      $('aVersion').textContent = t('about.version', x.about.version);
      $('aEngine').textContent = t('about.engine', x.about.engine);
      $('aPaths').textContent = t('about.paths', x.about.data) + (x.about.portable ? ' · ' + t('about.portable') : '');
      // Проверка кодеков самим движком (есть/нет H.264 + AAC) — сразу видно, сработала ли проприетарная сборка CEF
      try {
        var h264 = document.createElement('video').canPlayType('video/mp4; codecs="avc1.42E01E"') !== '';
        var aac = document.createElement('audio').canPlayType('audio/mp4; codecs="mp4a.40.2"') !== '';
        var ac = $('aCodecs');
        ac.textContent = t('about.codecs', t(h264 && aac ? 'about.codecsOn' : 'about.codecsOff'));
        ac.classList.toggle('text-success', h264 && aac);
      } catch (e) { }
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
      $('syncHistoryHint').textContent = t(y.historyOff ? 'set.syncHistoryOff' : 'set.syncHistoryHint');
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

  // ------------------------------------------------------------------ 2.3: sites, forms, shortcuts, voices, side panel

  const permVals = ['', 'allow', 'block'];
  let editAddr = null;
  let cardsCache = [], editCard = '';
  acb.on('cardSaved', function (m) { if (m.ok) $('cardForm').classList.add('d-none'); else $('cfErr').textContent = m.error || ''; });
  const ACCENTS = ['', '#0f6cbd', '#7a3cf0', '#c239b3', '#d13438', '#e3008c', '#ca5010', '#c19c00', '#107c10', '#038387', '#5c6b7a'];
  function renderAccents(cur) {
    $('accents').innerHTML = ACCENTS.map(function (c) {
      return '<button class="gsw' + ((cur || '') === c ? ' on' : '') + '" data-a="accent" data-v="' + c + '" title="' + esc(c || t('acc.default')) + '" style="width:26px;height:26px;border-radius:50%;border:2px solid var(--bs-body-bg);' +
        'outline:2px solid ' + ((cur || '') === c ? 'var(--bs-body-color)' : 'transparent') + ';background:' + (c || 'linear-gradient(135deg,#4f5bd5 50%,#8b96ff 50%)') + '"></button>';
    }).join('');
  }

  const TBI = { split: 'fas fa-table-columns', read: 'fas fa-glasses', fav: 'far fa-bookmark', hist: 'fas fa-clock-rotate-left', now: 'fas fa-music',
                ext: 'fas fa-puzzle-piece', capture: 'fas fa-camera', top: 'fas fa-thumbtack', dl: 'fas fa-download' };
  function renderCoe(cur) {
    $('coeWhat').innerHTML = ['cookies', 'cache', 'history', 'downloads', 'forms'].map(function (k) {
      return '<div class="form-check"><input class="form-check-input" type="checkbox" id="coe-' + k + '" data-coe="' + k + '"' + (cur.indexOf(k) >= 0 ? ' checked' : '') + '>' +
        '<label class="form-check-label" for="coe-' + k + '">' + esc(t('coe.' + k)) + '</label></div>';
    }).join('');
  }

  document.querySelectorAll('#nav .nav-link').forEach(function (a) {
    a.addEventListener('mouseenter', function () { const s = a.querySelector('span'); a.title = s && !s.offsetWidth ? s.textContent : ''; });
  });

  function renderV24(x) {
    if (x.clearWhat) renderCoe(x.clearWhat);
    if (x.accent !== undefined) renderAccents(x.accent);
    if (x.toolbar) {
      const n = x.toolbar.length;
      $('tbList').innerHTML = x.toolbar.map(function (b, i) {
        return '<li class="list-group-item d-flex align-items-center gap-2 py-1"><i class="' + TBI[b.id] + ' text-body-secondary" style="width:18px;text-align:center"></i>' +
          '<span class="flex-grow-1" style="min-width:0">' + esc(t('tb.' + b.id)) + '</span>' +
          '<select class="form-select form-select-sm" style="width:auto" data-tb="' + b.id + '">' +
          '<option value="show"' + (b.mode === 'show' ? ' selected' : '') + '>' + esc(t('tb.show')) + '</option>' +
          (b.auto ? '<option value="auto"' + (b.mode === 'auto' ? ' selected' : '') + '>' + esc(t('tb.auto')) + '</option>' : '') +
          '<option value="hide"' + (b.mode === 'hide' ? ' selected' : '') + '>' + esc(t('tb.hide')) + '</option></select>' +
          '<button class="btn btn-sm btn-link px-1" data-a="tbMove" data-id="' + b.id + '" data-d="-1"' + (i === 0 ? ' disabled' : '') + '><i class="fas fa-arrow-up"></i></button>' +
          '<button class="btn btn-sm btn-link px-1" data-a="tbMove" data-id="' + b.id + '" data-d="1"' + (i === n - 1 ? ' disabled' : '') + '><i class="fas fa-arrow-down"></i></button></li>';
      }).join('');
    }
    if (x.adStats2) {
      $('stTotal').textContent = t('stats.total', x.adStats2.total);
      $('stSince').textContent = t('stats.since', x.adStats2.since);
      $('stTop').innerHTML = x.adStats2.top.length ? x.adStats2.top.map(function (r) {
        return '<tr><td>' + acb.icon('', r.host, 'https://' + r.host, 16) + ' <span class="ms-1">' + esc(r.host) + '</span></td><td class="text-end fw-semibold">' + r.count.toLocaleString() + '</td></tr>';
      }).join('') : '<tr><td class="hint">' + esc(t('stats.none')) + '</td></tr>';
    }
    if (x.extensions) {
      $('extList').innerHTML = x.extensions.length ? x.extensions.map(function (e) {
        return '<li class="list-group-item d-flex align-items-center gap-3">' +
          (e.icon ? '<img src="' + e.icon + '" width="28" height="28" style="border-radius:6px">' : '<i class="fas fa-puzzle-piece fa-lg text-body-secondary" style="width:28px;text-align:center"></i>') +
          '<div class="flex-grow-1 overflow-hidden"><div class="fw-semibold">' + esc(e.name) + ' <span class="small text-body-secondary fw-normal">' + esc(e.version) +
          (e.source === 'folder' ? ' · ' + esc(t('ext.unpacked')) : '') + '</span></div>' +
          '<div class="small text-body-secondary text-truncate">' + esc(e.missing ? t('ext.missing') : e.description) + '</div></div>' +
          (e.options ? '<button class="btn btn-sm btn-link" data-a="extOptions" data-id="' + e.id + '">' + esc(t('ext.options')) + '</button>' : '') +
          '<div class="form-switch"><input class="form-check-input" type="checkbox" data-ext="' + e.id + '"' + (e.enabled ? ' checked' : '') + '></div>' +
          '<button class="btn btn-sm btn-link text-danger" data-a="extRemove" data-id="' + e.id + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></li>';
      }).join('') : '<li class="list-group-item hint">' + esc(t('ext.none')) + '</li>';
    }
  }

  function renderV23(x) {
    // sites
    const names = x.permNames || {};
    $('siteList').innerHTML = (x.sites || []).length ? x.sites.map(function (s) {
      return '<div class="card"><div class="card-header d-flex align-items-center gap-2">' + acb.icon('', s.host, 'https://' + s.host, 16) +
        '<span class="fw-semibold flex-grow-1">' + esc(s.host) + '</span>' +
        (s.zoom ? '<span class="badge text-bg-secondary">' + esc(t('site.zoom', s.zoom)) + ' <a href="#" class="text-reset" data-a="siteZoomReset" data-host="' + esc(s.host) + '">×</a></span>' : '') +
        (s.dark ? '<span class="badge text-bg-dark">' + esc(t(s.dark === 'on' ? 'dark.forcedOn' : 'dark.forcedOff')) + '</span>' : '') +
        (s.httpOk ? '<span class="badge text-bg-warning">HTTP</span>' : '') +
        '<button class="btn btn-sm btn-link text-danger" data-a="siteReset" data-host="' + esc(s.host) + '">' + esc(t('site.reset')) + '</button></div>' +
        '<div class="card-body"><div class="row g-2">' + s.perms.map(function (p) {
          return '<div class="col-md-3 col-6"><label class="small text-body-secondary">' + esc(names[p.key] || p.key) + '</label>' +
            '<select class="form-select form-select-sm" data-site="' + esc(s.host) + '" data-perm="' + p.key + '">' +
            permVals.map(function (v) { return '<option value="' + v + '"' + (p.value === v ? ' selected' : '') + '>' + esc(t('perm.v.' + (v || 'ask'))) + '</option>'; }).join('') + '</select></div>';
        }).join('') + '</div></div></div>';
    }).join('') : '<div class="card"><div class="card-body hint">' + esc(t('sites.none')) + '</div></div>';

    // cards, form history
    $('cardList').innerHTML = (x.cards || []).map(function (c) {
      return '<div class="d-flex align-items-center gap-2 border rounded px-3 py-2 mb-2"><i class="far fa-credit-card text-primary"></i>' +
        '<div class="flex-grow-1"><div class="fw-semibold">' + esc(c.masked) + (c.nick ? ' <span class="small text-body-secondary fw-normal">· ' + esc(c.nick) + '</span>' : '') + '</div>' +
        '<div class="small text-body-secondary">' + esc([c.name, c.exp].filter(Boolean).join(' · ')) + '</div></div>' +
        '<button class="btn btn-sm btn-link" data-a="cardEdit" data-id="' + c.id + '">' + esc(t('btn.edit')) + '</button>' +
        '<button class="btn btn-sm btn-link text-danger" data-a="cardRemove" data-id="' + c.id + '"><i class="far fa-trash-can"></i></button></div>';
    }).join('') || '<div class="hint">' + esc(t('card.none')) + '</div>';
    cardsCache = x.cards || [];
    $('fhCount').textContent = t('fh.count', x.formHistory || 0);

    // password health
    const pws = x.passwords || [];
    const weak = pws.filter(function (p) { return p.weak; }).length, reused = pws.filter(function (p) { return p.reused; }).length;
    const leaked = pws.filter(function (p) { return p.leaked; }).length;
    $('pwLeakStatus').textContent = x.leakStatus || '';
    if (leaked) $('pwLeakStatus').innerHTML = '<i class="fas fa-circle-exclamation text-danger me-1"></i>' + esc(t('leak.found', leaked));
    $('pwHealth').innerHTML = pws.length ? (weak || reused
      ? '<i class="fas fa-triangle-exclamation text-warning me-1"></i>' + esc(t('pw.health', weak, reused))
      : '<i class="fas fa-circle-check text-success me-1"></i>' + esc(t('pw.healthy'))) : '';

    // addresses
    $('addrList').innerHTML = (x.addresses || []).map(function (a) {
      return '<div class="d-flex align-items-center gap-2 border rounded px-3 py-2 mb-2"><i class="far fa-address-card text-primary"></i>' +
        '<div class="flex-grow-1"><div class="fw-semibold">' + esc(a.Label || a.Name || '—') + '</div><div class="hint">' +
        esc([a.Name, a.Email, a.Phone, a.City].filter(Boolean).join(' · ')) + '</div></div>' +
        '<button class="btn btn-sm btn-link" data-a="addrEdit" data-id="' + a.Id + '">' + esc(t('btn.edit')) + '</button>' +
        '<button class="btn btn-sm btn-link text-danger" data-a="addressRemove" data-id="' + a.Id + '"><i class="far fa-trash-can"></i></button></div>';
    }).join('');
    // spelling
    $('spellLangs').innerHTML = (x.spellLangs || []).map(function (l) {
      return '<div class="form-check"><input class="form-check-input" type="checkbox" data-spell="' + l.code + '" id="sl-' + l.code + '"' + (l.on ? ' checked' : '') + '>' +
        '<label class="form-check-label" for="sl-' + l.code + '">' + esc(l.name) + '</label></div>';
    }).join('');
    // shortcuts
    $('hotkeyList').innerHTML = (x.hotkeys || []).map(function (h) {
      return '<li class="list-group-item d-flex align-items-center gap-3"><span class="flex-grow-1">' + esc(h.name) + '</span>' +
        '<input class="form-control form-control-sm text-center hk" style="width:170px" readonly data-cmd="' + h.cmd + '" value="' + esc(h.key) + '" placeholder="—" title="' + esc(t('keys.press')) + '">' +
        (h.custom ? '<button class="btn btn-sm btn-link" data-a="hotkeyReset" data-cmd="' + h.cmd + '" title="' + esc(t('keys.default', h.def || '—')) + '"><i class="fas fa-rotate-left"></i></button>'
                  : '<span style="width:38px"></span>') + '</li>';
    }).join('');
    $('gestList').innerHTML = (x.gestures || []).map(function (g) {
      const arrows = g.strokes.split('').map(function (c) { return { L: '←', R: '→', U: '↑', D: '↓' }[c]; }).join(' ');
      return '<span class="badge rounded-pill text-bg-light border fs-6 fw-normal"><b class="me-2">' + arrows + '</b>' + esc(g.name) + '</span>';
    }).join('');
    kw = (x.keywords || []).map(function (k) { return { Keyword: k.Keyword, Name: k.Name, Url: k.Url }; });
    renderKw();
    // voices, side panel apps
    $('voices').innerHTML = '<option value="">' + esc(t('ra.auto')) + '</option>' + (x.voices || []).map(function (v) {
      return '<option value="' + esc(v.name) + '">' + esc(v.name + ' (' + v.culture + ')') + '</option>';
    }).join('');
    $('sideApps').innerHTML = (x.sidebarApps || []).map(function (a) {
      return '<li class="list-group-item d-flex align-items-center gap-2">' + acb.icon('', a.name, a.url, 16) + '<span class="flex-grow-1">' + esc(a.name) +
        ' <span class="hint">' + esc(a.url) + '</span></span><button class="btn btn-sm btn-link text-danger" data-a="sideRemove" data-url="' + esc(a.url) + '"><i class="far fa-trash-can"></i></button></li>';
    }).join('');
  }

  let kw = [];
  function renderKw() {
    $('kwList').innerHTML = kw.map(function (k, i) {
      return '<tr><td><input class="form-control form-control-sm mono" data-kw="' + i + '" data-f="Keyword" value="' + esc(k.Keyword) + '"></td>' +
        '<td><input class="form-control form-control-sm" data-kw="' + i + '" data-f="Name" value="' + esc(k.Name) + '"></td>' +
        '<td><input class="form-control form-control-sm mono" data-kw="' + i + '" data-f="Url" value="' + esc(k.Url) + '"></td>' +
        '<td><button class="btn btn-sm btn-link text-danger" data-a="kwDel" data-i="' + i + '"><i class="fas fa-xmark"></i></button></td></tr>';
    }).join('');
  }
  document.addEventListener('input', function (e) {
    const el = e.target.closest('[data-kw]');
    if (el) kw[+el.dataset.kw][el.dataset.f] = el.value;
  });
  document.addEventListener('change', function (e) {
    const p = e.target.closest('[data-perm][data-site]');
    if (p) { send('action', { a: 'siteSet', host: p.dataset.site, perm: p.dataset.perm, value: p.value }); return; }
    if (e.target.closest('[data-spell]')) {
      const list = Array.from(document.querySelectorAll('[data-spell]')).filter(function (c) { return c.checked; }).map(function (c) { return c.dataset.spell; });
      send('set', { key: 'SpellLanguages', value: list });
    }
  });
  // a shortcut field takes the next key combination pressed (Backspace / Delete clears it)
  document.addEventListener('keydown', function (e) {
    const el = e.target.closest('.hk');
    if (!el) return;
    e.preventDefault();
    if (['Control', 'Shift', 'Alt', 'Meta'].indexOf(e.key) >= 0) return;
    if (e.key === 'Tab') return;
    let key = e.key.length === 1 ? e.key.toUpperCase() : e.key;
    if (key === ' ') key = 'Space';
    if (key === 'Escape') key = 'Esc';
    if (key === 'ArrowLeft') key = 'Left'; if (key === 'ArrowRight') key = 'Right'; if (key === 'ArrowUp') key = 'Up'; if (key === 'ArrowDown') key = 'Down';
    if (key === '+' || key === '=') key = 'Plus'; if (key === '-') key = 'Minus';
    const combo = (e.key === 'Backspace' || e.key === 'Delete') && !e.ctrlKey && !e.altKey ? '' :
      (e.ctrlKey ? 'Ctrl+' : '') + (e.shiftKey ? 'Shift+' : '') + (e.altKey ? 'Alt+' : '') + key;
    el.value = combo;
    send('action', { a: 'hotkeySet', cmd: el.dataset.cmd, key: combo });
  }, true);

  function addrForm(a) {
    editAddr = a || { Id: Math.random().toString(16).slice(2, 10) };
    const f = ['Label', 'Name', 'Company', 'Email', 'Phone', 'Street', 'City', 'Region', 'Zip', 'Country'];
    $('addrForm').innerHTML = '<div class="row g-2">' + f.map(function (k) {
      return '<div class="col-md-6"><label class="small text-body-secondary">' + esc(t('addr.f.' + k)) + '</label><input class="form-control form-control-sm" data-af="' + k + '" value="' + esc(editAddr[k] || '') + '"></div>';
    }).join('') + '</div><div class="mt-3 d-flex gap-2"><button class="btn btn-sm btn-primary" data-a="addrSave">' + esc(t('btn.save')) + '</button>' +
      '<button class="btn btn-sm btn-outline-secondary" data-a="addrCancel">' + esc(t('btn.cancel')) + '</button></div>';
    $('addrForm').classList.remove('d-none');
  }

  function renderPasswords() {
    const q = $('pwFind').value.trim().toLowerCase();
    const list = (extra.passwords || []).filter(function (p) { return !q || p.origin.indexOf(q) >= 0 || p.user.toLowerCase().indexOf(q) >= 0; });
    $('pwCount').textContent = (extra.passwords || []).length;
    $('pwList').innerHTML = list.length ? list.map(function (p) {
      return '<li class="list-group-item d-flex align-items-center gap-3">' + acb.icon(p.favicon, p.origin.replace(/^https?:\/\//, ''), p.origin, 18) +
        '<div class="flex-grow-1 overflow-hidden"><div class="text-truncate">' + esc(p.origin.replace(/^https?:\/\//, '')) + '</div><div class="hint text-truncate">' + esc(p.user || '—') + '</div></div>' +
        (p.weak ? '<span class="badge text-bg-warning">' + esc(t('pw.weak')) + '</span>' : '') + (p.reused ? '<span class="badge text-bg-danger">' + esc(t('pw.reused')) + '</span>' : '') +
        (p.leaked ? '<span class="badge text-bg-danger"><i class="fas fa-circle-exclamation me-1"></i>' + esc(t('leak.badge')) + '</span>' : '') +
        '<span class="pw" data-pw="' + esc(p.id) + '">' + (p.shown ? esc(p.shown) : '••••••••') + '</span>' +
        '<button class="btn btn-sm btn-link" data-a="revealPw" data-id="' + esc(p.id) + '" title="' + esc(t('set.pwShow')) + '"><i class="far ' + (p.shown ? 'fa-eye-slash' : 'fa-eye') + '"></i></button>' +
        '<button class="btn btn-sm btn-link" data-a="copyPw" data-id="' + esc(p.id) + '" title="' + esc(t('set.pwCopy')) + '"><i class="far fa-copy"></i></button>' +
        '<button class="btn btn-sm btn-link text-danger" data-a="removePw" data-id="' + esc(p.id) + '" title="' + esc(t('btn.remove')) + '"><i class="far fa-trash-can"></i></button></li>';
    }).join('') : '<li class="list-group-item hint">' + esc(t(q ? 'set.pwNothing' : 'set.pwNone')) + '</li>';
  }
  $('pwFind').addEventListener('input', renderPasswords);
  $('genCopy').onclick = function () { send('action', { a: 'copyText', text: $('genOut').textContent }); };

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
        const pw = document.getElementById('pp-' + id), cc = document.getElementById('pc-' + id);
        send('action', { a: a, id: id, fav: !!(f && f.checked), hist: !!(h && h.checked), pw: !!(pw && pw.checked), cards: !!(cc && cc.checked) });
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
      case 'siteReset': case 'siteZoomReset': send('action', { a: a, host: el.dataset.host }); break;
      case 'addressRemove': send('action', { a: a, id: el.dataset.id }); break;
      case 'addrNew': addrForm(null); break;
      case 'addrEdit': addrForm((extra.addresses || []).find(function (x) { return x.Id === el.dataset.id; })); break;
      case 'addrCancel': $('addrForm').classList.add('d-none'); break;
      case 'addrSave':
        document.querySelectorAll('[data-af]').forEach(function (i) { editAddr[i.dataset.af] = i.value.trim(); });
        send('action', { a: 'addressSave', address: editAddr });
        $('addrForm').classList.add('d-none');
        break;
      case 'hotkeyReset': send('action', { a: a, cmd: el.dataset.cmd }); break;
      case 'kwAdd': kw.push({ Keyword: '', Name: '', Url: 'https://example.com/search?q=%s' }); renderKw(); break;
      case 'kwDel': kw.splice(+el.dataset.i, 1); renderKw(); break;
      case 'kwSave': send('action', { a: 'keywordsSave', list: kw }); break;
      case 'genPassword': send('action', { a: a, length: +$('genLen').value, symbols: $('genSym').checked }); break;
      case 'sideRemove': send('action', { a: a, url: el.dataset.url }); break;
      case 'setSyncKey': send('action', { a: a, key: $('syncKey').value }); $('syncKey').value = ''; break;
      case 'extStore': send('action', { a: a, url: $('extUrl').value }); $('extUrl').value = ''; break;
      case 'extOptions': case 'extRemove': send('action', { a: a, id: el.dataset.id }); break;
      case 'accent': renderAccents(el.dataset.v); send('action', { a: a, v: el.dataset.v }); break;
      case 'tbMove': send('action', { a: a, id: el.dataset.id, d: +el.dataset.d }); break;
      case 'cardNew': case 'cardEdit': {
        const c = a === 'cardEdit' ? cardsCache.find(function (x) { return x.id === el.dataset.id; }) : null;
        editCard = c ? c.id : '';
        $('cfNumber').value = ''; $('cfNumber').placeholder = c ? c.masked : '';
        $('cfExp').value = c ? c.exp : ''; $('cfName').value = c ? c.name : ''; $('cfNick').value = c ? c.nick : ''; $('cfErr').textContent = '';
        $('cardForm').classList.remove('d-none'); $('cfNumber').focus(); break;
      }
      case 'cardCancel': $('cardForm').classList.add('d-none'); break;
      case 'cardSave': send('action', { a: a, id: editCard, number: $('cfNumber').value, exp: $('cfExp').value, name: $('cfName').value, nick: $('cfNick').value }); break;
      case 'cardRemove': send('action', { a: a, id: el.dataset.id }); break;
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
    if (m.net !== undefined) $('netStatus').textContent = m.net;
    if (m.gen !== undefined) { $('genOut').textContent = m.gen; $('genCopy').classList.remove('d-none'); }
  });
  acb.on('password', function (m) {
    const p = (extra.passwords || []).find(function (x) { return x.id === m.id; });
    if (p) { p.shown = m.value; renderPasswords(); }
  });
  acb.on('section', function (m) { show(m.section); });
})();
