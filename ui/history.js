// The history page (artcore://history/): every visit of the last 90 days by day, search, selection, removal by site.
(function () {
  'use strict';
  const $ = function (id) { return document.getElementById(id); };
  const send = acb.send, t = acb.t, esc = acb.esc;
  let entries = [], sel = new Set(), limit = 400;

  function dayKey(ms) { const d = new Date(ms); return new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime(); }
  function dayName(k) {
    const today = dayKey(Date.now());
    if (k === today) return t('hp.today');
    if (k === today - 86400000) return t('hp.yesterday');
    return new Date(k).toLocaleDateString(acb.lang === 'ru' ? 'ru-RU' : 'en-US', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
  }

  function filtered() {
    const q = $('q').value.trim().toLowerCase();
    const range = +$('range').value;
    const today = dayKey(Date.now());
    return entries.filter(function (e) {
      if (q && (e.title || '').toLowerCase().indexOf(q) < 0 && e.url.toLowerCase().indexOf(q) < 0) return false;
      if (range === 1) return e.t >= today;
      if (range === 2) return e.t >= today - 86400000 && e.t < today;
      if (range > 2) return e.t >= Date.now() - range * 86400000;
      return true;
    });
  }

  function render() {
    const list = filtered();
    $('count').textContent = t('hp.count', list.length);
    let html = '', last = -1;
    list.slice(0, limit).forEach(function (e) {
      const k = dayKey(e.t);
      if (k !== last) { html += '<div class="day">' + esc(dayName(k)) + '</div>'; last = k; }
      const tm = new Date(e.t).toLocaleTimeString(acb.lang === 'ru' ? 'ru-RU' : 'en-US', { hour: '2-digit', minute: '2-digit' });
      html += '<div class="row-h' + (sel.has(e.url) ? ' sel' : '') + '" data-url="' + esc(e.url) + '" title="' + esc(e.url) + '">' +
        '<input class="form-check-input m-0" type="checkbox" data-pick' + (sel.has(e.url) ? ' checked' : '') + '>' +
        '<span class="tm">' + tm + '</span>' + acb.icon(e.favicon, e.title, e.url, 16) +
        '<span class="tt">' + esc(e.title || e.url) + '</span><span class="hs">' + esc(e.host) + '</span>' +
        '<span class="acts"><button class="tb-btn" data-site="' + esc(e.host) + '" title="' + esc(t('hp.deleteSite', e.host)) + '"><i class="fas fa-globe"></i></button>' +
        '<button class="tb-btn" data-del title="' + esc(t('btn.remove')) + '"><i class="fas fa-xmark"></i></button></span></div>';
    });
    if (list.length > limit) html += '<div class="text-center my-3"><button class="btn btn-sm btn-outline-secondary" id="more">' + esc(t('hp.more')) + '</button></div>';
    if (!list.length) html = '<div class="text-center text-body-secondary py-5">' + esc(t('hp.empty')) + '</div>';
    $('list').innerHTML = html;
    $('delSel').classList.toggle('d-none', sel.size === 0);
  }

  $('list').addEventListener('click', function (e) {
    if (e.target.id === 'more') { limit += 400; render(); return; }
    const row = e.target.closest('[data-url]');
    if (!row) return;
    const url = row.dataset.url;
    if (e.target.hasAttribute('data-pick')) { if (e.target.checked) sel.add(url); else sel.delete(url); row.classList.toggle('sel', e.target.checked); $('delSel').classList.toggle('d-none', sel.size === 0); return; }
    const site = e.target.closest('[data-site]');
    if (site) { send('removeSite', { host: site.dataset.site }); return; }
    if (e.target.closest('[data-del]')) { send('remove', { urls: [url] }); return; }
    send('open', { url: url, newTab: e.ctrlKey || e.button === 1 });
  });
  $('list').addEventListener('auxclick', function (e) { const row = e.target.closest('[data-url]'); if (row && e.button === 1) send('open', { url: row.dataset.url, newTab: true }); });
  $('q').addEventListener('input', function () { limit = 400; render(); });
  $('range').addEventListener('change', function () { limit = 400; render(); });
  $('delSel').onclick = function () { send('remove', { urls: Array.from(sel) }); sel.clear(); };
  document.querySelectorAll('[data-clear]').forEach(function (a) { a.onclick = function (e) { e.preventDefault(); send('clear', { hours: +a.dataset.clear }); }; });

  acb.on('init', function (m) { document.title = t('hp.title'); entries = m.entries || []; render(); window.__acbReady = true; });
  acb.on('entries', function (m) { entries = m.entries || []; render(); });
})();
