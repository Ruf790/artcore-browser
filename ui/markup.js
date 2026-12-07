// 3.1: notes on a screenshot (artcore://markup/?f=…), like Edge's web capture: pen, marker, arrow, frame, oval, text,
// hiding a part (pixels), cropping; undo/redo; save over the picture or as a copy, copy to the clipboard.
// Everything drawn is kept as shapes over the picture, so undo is exact and nothing is lost until saving.
(function () {
  'use strict';
  const $ = function (id) { return document.getElementById(id); };
  const send = acb.send, t = acb.t;
  const cv = $('cv'), ctx = cv.getContext('2d');
  const COLORS = ['#e81123', '#ff8c00', '#ffd400', '#16c60c', '#0078d4', '#8e3ccb', '#1a1a1a', '#ffffff'];
  const img = new Image();
  let shapes = [], undone = [], cur = null, tool = 'pen', color = COLORS[0], size = 6;
  let crop = null;              // {x, y, w, h} in picture pixels; null = the whole picture
  let loaded = false, dirty = false;

  // ------------------------------------------------------------------ toolbar

  $('colors').innerHTML = COLORS.map(function (c, i) {
    return '<button class="sw' + (i === 0 ? ' on' : '') + '" data-color="' + c + '" style="background:' + c + '" aria-label="' + c + '"></button>';
  }).join('');
  document.addEventListener('click', function (e) {
    const b = e.target.closest('button');
    if (!b) return;
    if (b.dataset.tool) { tool = b.dataset.tool; mark('#tools .tool', b); cv.style.cursor = tool === 'text' ? 'text' : 'crosshair'; }
    if (b.dataset.color) { color = b.dataset.color; mark('#colors .sw', b); }
    if (b.dataset.size) { size = +b.dataset.size; mark('#sizes .size', b); }
  });
  function mark(sel, on) { document.querySelectorAll(sel).forEach(function (x) { x.classList.toggle('on', x === on); }); }

  $('undo').onclick = undo;
  $('redo').onclick = redo;
  $('clear').onclick = function () { if (!shapes.length && !crop) return; shapes.push({ type: 'clear', prev: shapes.slice(), crop: crop }); shapes = [shapes.pop()]; crop = null; undone = []; changed(); };
  $('save').onclick = function () { save(false); };
  $('saveCopy').onclick = function () { save(true); };
  $('copy').onclick = function () { if (loaded) send('copy', { data: exportPng() }); };
  $('show').onclick = function () { send('show'); };
  document.addEventListener('keydown', function (e) {
    if (document.activeElement === $('txt')) return;
    if (e.ctrlKey && (e.key === 'z' || e.key === 'Z' || e.key === 'я' || e.key === 'Я')) { e.preventDefault(); e.shiftKey ? redo() : undo(); }
    else if (e.ctrlKey && (e.key === 'y' || e.key === 'Y' || e.key === 'н' || e.key === 'Н')) { e.preventDefault(); redo(); }
    else if (e.ctrlKey && (e.key === 's' || e.key === 'S' || e.key === 'ы' || e.key === 'Ы')) { e.preventDefault(); save(false); }
    else if (e.ctrlKey && (e.key === 'c' || e.key === 'C' || e.key === 'с' || e.key === 'С')) { e.preventDefault(); $('copy').click(); }
  });

  function undo() {
    const s = shapes.pop();
    if (!s) return;
    if (s.type === 'clear') { shapes = s.prev; crop = s.crop; }
    else if (s.type === 'crop') crop = s.prev;
    undone.push(s);
    changed();
  }
  function redo() {
    const s = undone.pop();
    if (!s) return;
    if (s.type === 'clear') { s.prev = shapes.slice(); s.crop = crop; shapes = []; crop = null; }
    else if (s.type === 'crop') { s.prev = crop; crop = s.rect; }
    shapes.push(s);
    changed();
  }
  function changed() {
    dirty = true;
    $('undo').disabled = !shapes.length;
    $('redo').disabled = !undone.length;
    resize();
    draw();
  }

  // ------------------------------------------------------------------ drawing

  function view() { return crop || { x: 0, y: 0, w: img.naturalWidth, h: img.naturalHeight }; }

  function resize() {
    const v = view();
    if (cv.width !== v.w || cv.height !== v.h) { cv.width = v.w; cv.height = v.h; }
  }

  function draw(target, noOverlay) {
    const c = target || ctx;
    const v = view();
    c.save();
    c.clearRect(0, 0, v.w, v.h);
    c.translate(-v.x, -v.y);
    c.drawImage(img, 0, 0);
    shapes.concat(cur && cur.type !== 'crop' ? [cur] : []).forEach(function (s) { shape(c, s); });
    c.restore();
    if (!noOverlay && cur && cur.type === 'crop') {
      const r = norm(cur);
      c.save();
      c.translate(-v.x, -v.y);
      c.fillStyle = 'rgba(0,0,0,.45)';
      c.beginPath();
      c.rect(v.x, v.y, v.w, v.h);
      c.rect(r.x, r.y, r.w, r.h);
      c.fill('evenodd');
      c.strokeStyle = '#fff';
      c.setLineDash([6, 4]);
      c.lineWidth = Math.max(1, v.w / 800);
      c.strokeRect(r.x, r.y, r.w, r.h);
      c.restore();
    }
  }

  function norm(s) {
    return { x: Math.min(s.x1, s.x2), y: Math.min(s.y1, s.y2), w: Math.abs(s.x2 - s.x1), h: Math.abs(s.y2 - s.y1) };
  }

  // sizes grow with the picture, so a line looks the same on a small and a huge screenshot
  function scale() { const v = view(); return Math.max(1, Math.max(v.w, v.h) / 1400); }

  function shape(c, s) {
    c.save();
    c.lineCap = c.lineJoin = 'round';
    c.strokeStyle = c.fillStyle = s.color;
    c.lineWidth = s.size;
    if (s.type === 'pen' || s.type === 'marker') {
      if (s.type === 'marker') { c.globalAlpha = 0.38; c.globalCompositeOperation = 'multiply'; c.lineWidth = s.size * 3.2; c.lineCap = 'square'; }
      c.beginPath();
      s.pts.forEach(function (p, i) { if (i) c.lineTo(p[0], p[1]); else c.moveTo(p[0], p[1]); });
      if (s.pts.length === 1) c.lineTo(s.pts[0][0] + 0.1, s.pts[0][1]);
      c.stroke();
    } else if (s.type === 'rect') {
      const r = norm(s);
      c.strokeRect(r.x, r.y, r.w, r.h);
    } else if (s.type === 'ellipse') {
      const r = norm(s);
      c.beginPath();
      c.ellipse(r.x + r.w / 2, r.y + r.h / 2, Math.max(1, r.w / 2), Math.max(1, r.h / 2), 0, 0, Math.PI * 2);
      c.stroke();
    } else if (s.type === 'arrow') {
      const a = Math.atan2(s.y2 - s.y1, s.x2 - s.x1), head = Math.max(12, s.size * 3.4);
      c.beginPath();
      c.moveTo(s.x1, s.y1);
      c.lineTo(s.x2 - Math.cos(a) * head * 0.6, s.y2 - Math.sin(a) * head * 0.6);
      c.stroke();
      c.beginPath();
      c.moveTo(s.x2, s.y2);
      c.lineTo(s.x2 - head * Math.cos(a - 0.45), s.y2 - head * Math.sin(a - 0.45));
      c.lineTo(s.x2 - head * Math.cos(a + 0.45), s.y2 - head * Math.sin(a + 0.45));
      c.closePath();
      c.fill();
    } else if (s.type === 'text') {
      c.font = '600 ' + s.px + 'px "Segoe UI", system-ui, sans-serif';
      c.textBaseline = 'top';
      c.lineWidth = Math.max(2, s.px / 7);
      c.strokeStyle = s.color === '#ffffff' || s.color === '#ffd400' ? '#1a1a1a' : '#ffffff';
      c.strokeText(s.text, s.x, s.y);
      c.fillText(s.text, s.x, s.y);
    } else if (s.type === 'blur') {
      // big squares of the picture's own colours: the text under it can't be read back
      const r = norm(s), cell = Math.max(8, Math.round(Math.max(r.w, r.h) / 18));
      if (r.w >= 2 && r.h >= 2) {
        const tmp = document.createElement('canvas');
        tmp.width = Math.max(1, Math.ceil(r.w / cell));
        tmp.height = Math.max(1, Math.ceil(r.h / cell));
        const tc = tmp.getContext('2d');
        tc.drawImage(img, r.x, r.y, r.w, r.h, 0, 0, tmp.width, tmp.height);
        c.imageSmoothingEnabled = false;
        c.drawImage(tmp, 0, 0, tmp.width, tmp.height, r.x, r.y, r.w, r.h);
      }
    }
    c.restore();
  }

  // ------------------------------------------------------------------ the mouse

  function at(e) {
    const b = cv.getBoundingClientRect(), v = view();
    return [v.x + (e.clientX - b.left) * v.w / b.width, v.y + (e.clientY - b.top) * v.h / b.height];
  }

  cv.addEventListener('pointerdown', function (e) {
    if (!loaded || e.button !== 0) return;
    commitText();
    const p = at(e), k = scale();
    if (tool === 'text') { e.preventDefault(); startText(e, p); return; }
    cv.setPointerCapture(e.pointerId);
    if (tool === 'pen' || tool === 'marker') cur = { type: tool, color: color, size: size * k, pts: [p] };
    else cur = { type: tool, color: color, size: size * k, x1: p[0], y1: p[1], x2: p[0], y2: p[1] };
    draw();
  });
  cv.addEventListener('pointermove', function (e) {
    if (!cur) return;
    const p = at(e);
    if (cur.pts) cur.pts.push(p);
    else {
      cur.x2 = p[0]; cur.y2 = p[1];
      if (e.shiftKey && (cur.type === 'rect' || cur.type === 'ellipse')) {   // Shift: a square / a circle
        const d = Math.max(Math.abs(cur.x2 - cur.x1), Math.abs(cur.y2 - cur.y1));
        cur.x2 = cur.x1 + Math.sign(cur.x2 - cur.x1 || 1) * d; cur.y2 = cur.y1 + Math.sign(cur.y2 - cur.y1 || 1) * d;
      }
    }
    draw();
  });
  cv.addEventListener('pointerup', finish);
  cv.addEventListener('pointercancel', finish);
  function finish() {
    if (!cur) return;
    const s = cur;
    cur = null;
    const r = s.pts ? null : norm(s);
    if (r && r.w < 3 && r.h < 3) { draw(); return; }      // a click, not a shape
    if (s.type === 'crop') {
      const v = view();
      const x = Math.max(v.x, Math.round(r.x)), y = Math.max(v.y, Math.round(r.y));
      const rect = { x: x, y: y, w: Math.min(v.x + v.w, Math.round(r.x + r.w)) - x, h: Math.min(v.y + v.h, Math.round(r.y + r.h)) - y };
      if (rect.w < 8 || rect.h < 8) { draw(); return; }
      shapes.push({ type: 'crop', rect: rect, prev: crop });
      crop = rect;
    } else shapes.push(s);
    undone = [];
    changed();
  }

  // text: a box where it was clicked; Enter puts it on the picture, Esc drops it
  let textAt = null;
  function startText(e, p) {
    const b = cv.getBoundingClientRect(), v = view();
    const px = Math.round(size * 4 * scale() + 10);
    const shown = px * b.height / v.h;
    const box = $('txt');
    textAt = { x: p[0], y: p[1], px: px, color: color };
    box.style.left = e.clientX + 'px';
    box.style.top = (e.clientY - 2) + 'px';
    box.style.font = '600 ' + shown + 'px "Segoe UI", system-ui, sans-serif';
    box.style.color = color === '#ffffff' ? '#1a1a1a' : color;
    box.value = '';
    box.style.display = 'block';
    box.focus();                                        // at once: the first letters typed must not be lost
    setTimeout(function () { if (document.activeElement !== box && box.style.display === 'block') box.focus(); }, 0);
  }
  function commitText() {
    const box = $('txt');
    if (box.style.display !== 'block') return;
    box.style.display = 'none';
    const v = box.value.trim();
    if (textAt && v) {
      shapes.push({ type: 'text', text: v, x: textAt.x, y: textAt.y, px: textAt.px, color: textAt.color });
      undone = [];
      changed();
    }
    textAt = null;
  }
  $('txt').addEventListener('keydown', function (e) {
    if (e.key === 'Enter') { e.preventDefault(); commitText(); }
    else if (e.key === 'Escape') { textAt = null; $('txt').style.display = 'none'; }
  });
  $('txt').addEventListener('blur', commitText);

  // ------------------------------------------------------------------ saving

  function exportPng() {
    const out = document.createElement('canvas');
    const v = view();
    out.width = v.w;
    out.height = v.h;
    draw(out.getContext('2d'), true);
    return out.toDataURL('image/png').split(',')[1];
  }

  function save(asCopy) {
    if (!loaded) return;
    commitText();
    send('save', { data: exportPng(), copy: !!asCopy });
    dirty = false;
  }

  acb.on('saved', function (m) { if (m.file) $('file').textContent = m.file; });

  acb.on('init', function (m) {
    document.title = t('mk.title');
    $('file').textContent = m.file || '';
    $('file').title = m.path || '';
    img.onload = function () {
      loaded = true;
      resize();
      draw();
      window.__acbReady = true;
    };
    img.onerror = function () { $('file').textContent = t('mk.noFile'); };
    img.src = m.img;
  });

  window.addEventListener('beforeunload', function () { if (dirty && shapes.length) commitText(); });
})();
