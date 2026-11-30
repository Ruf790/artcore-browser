// The page source view (artcore://source/?src=…, what view-source: opens): line numbers, HTML colors, line wrapping.
(function () {
  'use strict';
  const $ = function (id) { return document.getElementById(id); };
  const send = acb.send, t = acb.t, esc = acb.esc;
  let done = false;

  // tokens: [class, text]; tags with their attributes, comments, the doctype; the rest is plain text
  const re = /(<!--[\s\S]*?-->)|(<!DOCTYPE[^>]*>)|(<\/?[A-Za-z][\w:-]*)((?:\s+[^\s=>\/]+(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s>]+))?)*)(\s*\/?>)/gi;
  const attrRe = /(\s+)([^\s=>\/]+)(?:(\s*=\s*)("[^"]*"|'[^']*'|[^\s>]+))?/g;

  function tokens(src) {
    const out = [];
    let last = 0, m;
    re.lastIndex = 0;
    while ((m = re.exec(src))) {
      if (m.index > last) out.push(['', src.slice(last, m.index)]);
      if (m[1]) out.push(['cm', m[1]]);
      else if (m[2]) out.push(['dt', m[2]]);
      else {
        out.push(['tg', m[3]]);
        let a;
        attrRe.lastIndex = 0;
        while ((a = attrRe.exec(m[4]))) {
          out.push(['', a[1]]);
          out.push(['an', a[2]]);
          if (a[3]) { out.push(['', a[3]]); out.push(['av', a[4]]); }
        }
        out.push(['tg', m[5]]);
      }
      last = re.lastIndex;
    }
    if (last < src.length) out.push(['', src.slice(last)]);
    return out;
  }

  // tokens broken into lines (a comment or an attribute value can span several)
  function render(src) {
    const big = src.length > 3000000;
    const toks = big ? [['', src]] : tokens(src);
    const lines = [];
    let cur = '';
    toks.forEach(function (tk) {
      const parts = tk[1].split('\n');
      parts.forEach(function (p, i) {
        if (i > 0) { lines.push(cur); cur = ''; }
        const txt = esc(p.replace(/\r$/, ''));
        if (txt) cur += tk[0] ? '<span class="' + tk[0] + '">' + txt + '</span>' : txt;
      });
    });
    lines.push(cur);
    $('code').innerHTML = lines.map(function (l) { return '<div class="l"><span class="c">' + (l || ' ') + '</span></div>'; }).join('');
    $('lines').textContent = t('src.lines', lines.length);
    done = true;
    window.__acbReady = true;
  }

  $('wrap').onchange = function () { document.body.classList.toggle('wrap', $('wrap').checked); };
  $('open').onclick = function (e) { e.preventDefault(); send('open'); };

  acb.on('init', function (m) {
    $('page').textContent = m.page || '';
    document.title = 'view-source:' + (m.page || '');
    if (!done && m.text) render(m.text);
  });
  acb.on('source', function (m) { if (!done) render(m.text || ''); });
})();
