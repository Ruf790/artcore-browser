/* Runs in web pages (WebEnv.NoCodecScript), not in the browser's own ones: a video that the built-in Chromium can't decode
   (no H.264 / AAC in it) gets a panel with "Watch in ArtCore Player" in its place. Everything lives in a closed shadow root,
   so the page's styles don't reach it; no HTML strings, so strict pages (Trusted Types) allow it. */
(function (T) {
  'use strict';
  if (window.__acbNoCodec) return;
  window.__acbNoCodec = 1;
  var MIN_W = 200, MIN_H = 110, shown = new Map(), told = false;

  function post(o) { try { CefSharp.PostMessage(JSON.stringify(o)); } catch (e) { /* the page is closing */ } }
  function srcOf(v) {
    if (v.currentSrc || v.src) return v.currentSrc || v.src;
    var s = v.querySelector('source[src]');
    return s ? s.src : '';
  }
  // MEDIA_ERR_SRC_NOT_SUPPORTED, or every <source> was refused
  function broken(v) {
    if (v.error && /^\d{3}:/.test(v.error.message || '')) return false;      // "404: Not Found": no codec would help
    return !!((v.error && v.error.code === 4) || (v.networkState === 3 && srcOf(v)));
  }

  function el(tag, css, text) {
    var e = document.createElement(tag);
    e.style.cssText = css;
    if (text) e.textContent = text;
    return e;
  }

  function panel(v) {
    var host = el('div', 'all:initial;position:absolute;z-index:2147483000;');
    host.className = 'acb-nocodec';
    var box = el('div', 'box-sizing:border-box;width:100%;height:100%;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:10px;' +
      'padding:12px;text-align:center;overflow:hidden;color:#fff;background:rgba(18,18,22,.88);font:14px "Segoe UI",system-ui,sans-serif;');
    var title = el('div', 'font-weight:600;line-height:1.35;max-width:460px;', T.title);
    var why = el('div', 'font-size:12.5px;line-height:1.35;color:#c4c6cf;max-width:460px;', T.why);
    var b = el('button', 'all:unset;box-sizing:border-box;cursor:pointer;padding:9px 18px;border-radius:6px;font:600 14px "Segoe UI",system-ui,sans-serif;' +
      'color:#fff;background:linear-gradient(90deg,#1f6bff,#7a3cf0);white-space:nowrap;', '\u25B6  ' + T.play);
    b.type = 'button';
    b.onfocus = function () { b.style.outline = '2px solid #fff'; b.style.outlineOffset = '2px'; };
    b.onblur = function () { b.style.outline = ''; };
    ['click', 'mousedown', 'mouseup', 'pointerdown', 'pointerup', 'dblclick'].forEach(function (n) {
      host.addEventListener(n, function (e) { e.stopPropagation(); });    // the player's own "click = play" stays out of it
    });
    b.addEventListener('click', function (e) {
      e.preventDefault();
      if (e.isTrusted) post({ type: 'acb-nocodec-play', src: srcOf(v) });
    });
    box.appendChild(title); box.appendChild(why); box.appendChild(b);
    host.attachShadow({ mode: 'closed' }).appendChild(box);
    return { host: host, title: title, why: why };
  }

  function place(v, p) {
    var r = v.getBoundingClientRect(), h = p.host;
    var ok = v.isConnected && r.width >= MIN_W && r.height >= MIN_H && getComputedStyle(v).visibility !== 'hidden';
    if (!ok) { h.style.display = 'none'; return; }
    h.style.display = 'block';
    p.why.style.display = r.height >= 170 ? '' : 'none';
    p.title.style.display = r.height >= 130 ? '' : 'none';
    h.style.width = r.width + 'px';
    h.style.height = r.height + 'px';
    // measured, not computed: whatever the page's positioned parents are
    var o = h.getBoundingClientRect(), l = parseFloat(h.style.left) || 0, t = parseFloat(h.style.top) || 0;
    if (Math.abs(o.left - r.left) > 0.5) h.style.left = l + r.left - o.left + 'px';
    if (Math.abs(o.top - r.top) > 0.5) h.style.top = t + r.top - o.top + 'px';
  }

  function drop(v) {
    var p = shown.get(v);
    if (p) { p.host.remove(); shown.delete(v); }
  }

  function check(v) {
    if (!broken(v)) return;
    var r = v.getBoundingClientRect(), big = r.width >= MIN_W && r.height >= MIN_H;
    if (!told) { told = true; post({ type: 'acb-nocodec', src: srcOf(v), over: big }); }
    if (shown.has(v) || !document.body) return;
    var p = panel(v);
    p.host.style.left = p.host.style.top = '0px';
    (v.parentNode || document.body).insertBefore(p.host, v.nextSibling);
    shown.set(v, p);
    place(v, p);
    // another source that works, or a new one on the way: the panel leaves
    ['loadstart', 'loadedmetadata'].forEach(function (n) { v.addEventListener(n, function () { drop(v); }, { once: true }); });
  }

  function later(v) { setTimeout(function () { check(v); }, 400); }
  function all() { Array.prototype.forEach.call(document.querySelectorAll('video'), check); }

  document.addEventListener('error', function (e) {
    var t = e.target;
    if (!t || !t.tagName) return;
    var v = t.tagName === 'SOURCE' ? t.parentElement : t;
    if (v && v.tagName === 'VIDEO') later(v);
  }, true);
  setTimeout(all, 300);       // the error may have come before this script
  setTimeout(all, 2500);
  setInterval(function () {
    shown.forEach(function (p, v) {
      if (!v.isConnected || !broken(v)) { drop(v); return; }
      if (!p.host.isConnected && v.parentNode) v.parentNode.insertBefore(p.host, v.nextSibling);   // the page redrew itself
      place(v, p);
    });
  }, 500);
  addEventListener('resize', function () { shown.forEach(function (p, v) { place(v, p); }); });
})
