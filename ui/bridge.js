// The link between the interface pages and the browser program (C#).
// Page → program: acb.send('type', {...}) (CefSharp.PostMessage with JSON).
// Program → page: acb._recv({type: ..., ...}) called by the program; acb.on('type', fn) to listen.
window.acb = (function () {
  'use strict';
  const handlers = {};
  let strings = {};
  let lang = 'ru';

  function send(type, data) {
    const msg = JSON.stringify(Object.assign({ type: type }, data || {}));
    try { CefSharp.PostMessage(msg); } catch (e) { console.log('[acb] ' + msg); }
  }

  function on(type, fn) { (handlers[type] = handlers[type] || []).push(fn); }

  function _recv(m) {
    if (!m || !m.type) return;
    if (m.strings) { strings = m.strings; }
    if (m.lang) { lang = m.lang; document.documentElement.lang = lang; }
    if (typeof m.dark === 'boolean') theme(m.dark);
    if (typeof m.accent === 'string') accent(m.accent, document.documentElement.dataset.bsTheme === 'dark');
    if (m.strings) applyTexts(document);
    (handlers[m.type] || []).forEach(function (f) {
      try { f(m); } catch (e) { console.error(e); }
    });
  }

  // t('key', a, b) — "{0}", "{1}" in the text are replaced
  function t(key) {
    let s = strings[key];
    if (s === undefined) s = key;
    for (let i = 1; i < arguments.length; i++) s = s.split('{' + (i - 1) + '}').join(arguments[i]);
    return s;
  }

  // data-t: text, data-tp: placeholder, data-tt: title (tooltip)
  function applyTexts(root) {
    root.querySelectorAll('[data-t]').forEach(function (e) { e.textContent = t(e.dataset.t); });
    root.querySelectorAll('[data-tp]').forEach(function (e) { e.placeholder = t(e.dataset.tp); });
    root.querySelectorAll('[data-tt]').forEach(function (e) { e.title = t(e.dataset.tt); });
  }

  function theme(dark) { document.documentElement.dataset.bsTheme = dark ? 'dark' : 'light'; }

  // the accent colour from Settings; in the dark theme a lighter shade of it
  function accent(hex, dark) {
    const st = document.documentElement.style;
    const names = ['--bs-primary', '--bs-primary-rgb', '--bs-link-color', '--bs-link-color-rgb', '--bs-link-hover-color', '--ac-on-primary'];
    if (!/^#[0-9a-f]{6}$/i.test(hex || '')) { names.forEach(function (n) { st.removeProperty(n); }); return; }
    let r = parseInt(hex.substr(1, 2), 16), g = parseInt(hex.substr(3, 2), 16), b = parseInt(hex.substr(5, 2), 16);
    if (dark) { r = Math.round(r + (255 - r) * 0.35); g = Math.round(g + (255 - g) * 0.35); b = Math.round(b + (255 - b) * 0.35); }
    const c = 'rgb(' + r + ',' + g + ',' + b + ')', rgb = r + ',' + g + ',' + b;
    // the text on a button of this colour: black or white, whichever is read better
    const lin = [r, g, b].map(function (v) { v /= 255; return v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); });
    st.setProperty('--ac-on-primary', 0.2126 * lin[0] + 0.7152 * lin[1] + 0.0722 * lin[2] > 0.26 ? '#0b0b0b' : '#fff');
    st.setProperty('--bs-primary', c); st.setProperty('--bs-primary-rgb', rgb);
    st.setProperty('--bs-link-color', c); st.setProperty('--bs-link-color-rgb', rgb); st.setProperty('--bs-link-hover-color', c);
  }

  function esc(s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }

  // a site icon: the favicon when there is one, otherwise a coloured letter
  const colors = ['#1f6bff', '#7a3cf0', '#e83e8c', '#0f9d58', '#f4511e', '#0097a7', '#5c6bc0', '#8d6e63'];
  function colorFor(s) {
    let h = 0;
    for (let i = 0; i < s.length; i++) h = (h * 31 + s.charCodeAt(i)) | 0;
    return colors[Math.abs(h) % colors.length];
  }
  function icon(fav, title, url, size) {
    size = size || 16;
    if (fav) return '<img class="fav-img" src="' + esc(fav) + '" width="' + size + '" height="' + size + '" onload="acb.look(this)" onerror="this.replaceWith(acb.letterNode(this.dataset.l, this.dataset.u, ' + size + '))" data-l="' + esc(title || '') + '" data-u="' + esc(url || '') + '">';
    return letter(title, url, size);
  }
  // 3.2: a black icon on the dark frame (GitHub) or a white one on the light frame can't be seen. The icon is looked at once:
  // 'dark' / 'light' = one tone on a transparent ground (fluent.css turns it over in the theme where it would vanish),
  // 'unknown' = the site doesn't let its pixels be read (a thin light outline in the dark theme), 'ok' = fine as it is.
  const looks = new Map();
  function tone(img) {
    const n = 24, c = document.createElement('canvas');
    c.width = c.height = n;
    const g = c.getContext('2d', { willReadFrequently: true });
    g.drawImage(img, 0, 0, n, n);
    const d = g.getImageData(0, 0, n, n).data;
    let seen = 0, dark = 0, light = 0;
    for (let i = 0; i < d.length; i += 4) {
      if (d[i + 3] < 110) continue;
      seen++;
      const l = 0.299 * d[i] + 0.587 * d[i + 1] + 0.114 * d[i + 2];
      if (l < 80) dark++; else if (l > 215) light++;
    }
    if (!seen || seen > n * n * 0.93) return 'ok';
    return dark > seen * 0.85 ? 'dark' : light > seen * 0.85 ? 'light' : 'ok';
  }
  function look(img) {
    const src = img.getAttribute('src') || '';
    const known = looks.get(src);
    if (typeof known === 'string') { img.dataset.look = known; return; }
    if (known) { known.push(img); return; }
    const waiting = [img];
    looks.set(src, waiting);
    const done = function (v) { looks.set(src, v); waiting.forEach(function (x) { x.dataset.look = v; }); };
    const probe = new Image();
    if (/^https?:/i.test(src)) probe.crossOrigin = 'anonymous';
    probe.onload = function () { let v = 'unknown'; try { v = tone(probe); } catch (e) { /* not readable */ } done(v); };
    probe.onerror = function () { done('unknown'); };
    probe.src = src;
  }

  function letter(title, url, size) {
    const ch = (String(title || url || '?').replace(/^https?:\/\/(www\.)?/, '').charAt(0) || '?').toUpperCase();
    return '<span class="fav" style="width:' + size + 'px;height:' + size + 'px;font-size:' + Math.round(size * 0.62) + 'px;background:' + colorFor(url || title || '') + '">' + esc(ch) + '</span>';
  }
  function letterNode(title, url, size) {
    const d = document.createElement('span');
    d.innerHTML = letter(title, url, size);
    return d.firstChild;
  }

  window.addEventListener('DOMContentLoaded', function () { send('ready', { page: document.body.dataset.page || '' }); });
  // the browser's own pages have no text selection / context menu of their own unless an input asks for it
  window.addEventListener('contextmenu', function (e) {
    if (!e.target.closest('input, textarea, [data-own-menu]')) e.preventDefault();
  });

  return { send: send, on: on, _recv: _recv, t: t, applyTexts: applyTexts, theme: theme, esc: esc, icon: icon, look: look, letterNode: letterNode, colorFor: colorFor,
           get lang() { return lang; } };
})();
