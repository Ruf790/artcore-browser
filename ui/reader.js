// The reading view (artcore://reader/?src=…): the article Readability found on the page, in a quiet layout.
(function () {
  'use strict';
  const $ = function (id) { return document.getElementById(id); };
  const send = acb.send, t = acb.t, esc = acb.esc;
  const frame = $('doc');
  const colors = {
    light: { bg: '#ffffff', fg: '#1d1d1f', muted: '#6b6b72', link: '#1f6bff', line: 'rgba(0,0,0,.1)', code: '#f3f3f5' },
    sepia: { bg: '#f4ecd8', fg: '#433422', muted: '#7a6a55', link: '#8a4b08', line: 'rgba(80,60,20,.2)', code: '#ebe0c4' },
    dark: { bg: '#1c1c21', fg: '#e4e4e8', muted: '#9a9aa5', link: '#8ab4ff', line: 'rgba(255,255,255,.12)', code: '#2a2a31' },
  };
  let prefs = { size: 20, theme: 'light', serif: true, width: 720 };
  let article = null, source = '';

  function css() {
    const c = colors[prefs.theme] || colors.light;
    const font = prefs.serif ? 'Georgia, Cambria, "Times New Roman", serif' : '"Segoe UI", Arial, sans-serif';
    return 'html{background:' + c.bg + '}' +
      'body{margin:0;padding:44px 28px 96px;background:' + c.bg + ';color:' + c.fg + ';font:' + prefs.size + 'px/1.65 ' + font + ';-webkit-font-smoothing:antialiased}' +
      '.w{max-width:' + prefs.width + 'px;margin:0 auto}' +
      'h1.title{font-size:1.8em;line-height:1.22;margin:0 0 .35em}' +
      '.meta{color:' + c.muted + ';font:14px/1.5 "Segoe UI",sans-serif;margin-bottom:2.2em;padding-bottom:1.2em;border-bottom:1px solid ' + c.line + '}' +
      'h2,h3,h4{line-height:1.3;margin:1.6em 0 .5em}p{margin:0 0 1em}' +
      'a{color:' + c.link + '}img,video,svg,iframe,figure,picture{max-width:100%!important;height:auto!important}figure{margin:1.5em 0}' +
      'figcaption{color:' + c.muted + ';font-size:.8em;margin-top:.4em}' +
      'blockquote{margin:1.2em 0;padding:.2em 1em;border-left:3px solid ' + c.line + ';color:' + c.muted + '}' +
      'pre,code{font-family:Consolas,monospace;font-size:.85em;background:' + c.code + ';border-radius:5px}pre{padding:12px;overflow:auto;white-space:pre-wrap}code{padding:1px 4px}' +
      'table{border-collapse:collapse;max-width:100%;font-size:.9em}td,th{border:1px solid ' + c.line + ';padding:4px 8px}hr{border:0;border-top:1px solid ' + c.line + '}';
  }

  function applyPrefs(save) {
    document.body.className = prefs.theme;
    $('size').textContent = prefs.size;
    $('serif').classList.toggle('on', prefs.serif);
    $('sans').classList.toggle('on', !prefs.serif);
    document.querySelectorAll('.swatch').forEach(function (s) { s.classList.toggle('on', s.dataset.theme === prefs.theme); });
    try {
      const st = frame.contentDocument && frame.contentDocument.getElementById('acb-style');
      if (st) st.textContent = css();
    } catch (e) { }
    if (save) send('readerPrefs', prefs);
  }

  function render() {
    const a = article;
    document.title = a.title || '';
    let host = '';
    try { host = new URL(source).hostname.replace(/^www\./, ''); } catch (e) { }
    $('site').textContent = a.site || host;
    const mins = Math.max(1, Math.round((a.length || 0) / 1100));
    const meta = [a.byline, a.site || host, t('reader.minutes', mins)].filter(Boolean).map(esc).join(' · ');
    frame.srcdoc = '<!doctype html><html' + (a.lang ? ' lang="' + esc(a.lang) + '"' : '') + (a.dir ? ' dir="' + esc(a.dir) + '"' : '') + '><head><meta charset="utf-8">' +
      '<meta http-equiv="Content-Security-Policy" content="script-src \'none\'; object-src \'none\'; frame-src \'none\'">' +
      '<base href="' + esc(source) + '" target="_blank"><style id="acb-style">' + css() + '</style></head>' +
      '<body><div class="w"><h1 class="title">' + esc(a.title || '') + '</h1><div class="meta">' + meta + '</div>' + (a.content || '') + '</div></body></html>';
  }

  $('orig').onclick = function (e) { e.preventDefault(); send('original'); };
  $('serif').onclick = function () { prefs.serif = true; applyPrefs(true); };
  $('sans').onclick = function () { prefs.serif = false; applyPrefs(true); };
  $('smaller').onclick = function () { prefs.size = Math.max(12, prefs.size - 2); applyPrefs(true); };
  $('bigger').onclick = function () { prefs.size = Math.min(40, prefs.size + 2); applyPrefs(true); };
  $('narrower').onclick = function () { prefs.width = Math.max(480, prefs.width - 80); applyPrefs(true); };
  $('wider').onclick = function () { prefs.width = Math.min(1400, prefs.width + 80); applyPrefs(true); };
  document.querySelectorAll('.swatch').forEach(function (s) { s.onclick = function () { prefs.theme = s.dataset.theme; applyPrefs(true); }; });
  frame.addEventListener('load', function () { applyPrefs(false); });

  acb.on('init', function (m) {
    if (m.prefs) prefs = Object.assign(prefs, m.prefs);
    source = m.source || '';
    applyPrefs(false);
    if (!m.article) { send('original'); return; }
    if (!article) { article = m.article; render(); }
    window.__acbReady = true;
  });
})();
