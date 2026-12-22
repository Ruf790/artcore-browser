// The task manager (artcore://tasks/): memory and processor per tab, refreshed every two seconds.
(function () {
  'use strict';
  const $ = function (id) { return document.getElementById(id); };
  const send = acb.send, t = acb.t, esc = acb.esc;

  function sec(ms) { return (ms / 1000).toFixed(1).replace('.', acb.lang === 'ru' ? ',' : '.'); }

  function render(d) {
    $('total').textContent = t('tm.total', d.mem, d.procs);
    if (d.start > 0 && d.page > 0) $('start').textContent = t('tm.start', sec(d.start), sec(d.page));
    const max = Math.max(1, Math.max.apply(null, (d.rows || []).map(function (r) { return r.js; })));
    $('rows').innerHTML = (d.rows || []).map(function (r) {
      return '<tr><td class="name"><div class="d-flex align-items-center gap-2">' + acb.icon(r.favicon, r.title, r.url, 16) +
        '<div class="tt' + (r.active ? ' fw-semibold' : '') + '" title="' + esc(r.url) + '">' + esc(r.title) + '</div>' +
        (r.audible ? '<i class="fas fa-volume-high text-body-secondary"></i>' : '') + (r.asleep ? '<span class="badge text-bg-secondary">' + esc(t('sleep.asleep')) + '</span>' : '') +
        '</div>' + (r.asleep ? '' : '<div class="bar mt-1" style="width:' + Math.round(r.js / max * 100) + '%"></div>') + '</td>' +
        '<td class="num">' + (r.asleep ? '—' : r.js.toFixed(1) + ' ' + t('unit.mb')) + '</td><td class="num">' + (r.asleep ? '—' : r.nodes) + '</td>' +
        '<td class="num">' + (r.asleep || r.cpu < 0 ? '—' : r.cpu.toFixed(1) + ' %') + '</td>' +
        '<td class="text-end text-nowrap"><button class="btn btn-sm btn-link" data-a="go" data-w="' + r.win + '" data-id="' + r.id + '" title="' + esc(t('tm.go')) + '"><i class="fas fa-arrow-right"></i></button>' +
        (r.asleep || r.active ? '' : '<button class="btn btn-sm btn-link" data-a="sleep" data-w="' + r.win + '" data-id="' + r.id + '" title="' + esc(t('sleep.tab')) + '"><i class="fas fa-moon"></i></button>') +
        '<button class="btn btn-sm btn-link text-danger" data-a="close" data-w="' + r.win + '" data-id="' + r.id + '" title="' + esc(t('tm.close')) + '"><i class="fas fa-xmark"></i></button></td></tr>';
    }).join('');
    window.__acbReady = true;
  }

  $('rows').addEventListener('click', function (e) {
    const b = e.target.closest('[data-a]');
    if (b) send(b.dataset.a, { win: +b.dataset.w, id: +b.dataset.id });
  });
  acb.on('init', function () { document.title = t('tm.title'); send('refresh'); });
  acb.on('tasks', function (m) { render(m.data); });
  setInterval(function () { if (!document.hidden) send('refresh'); }, 2000);
})();
