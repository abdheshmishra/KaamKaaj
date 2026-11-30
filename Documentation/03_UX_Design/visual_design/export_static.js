// Exports the design-canvas artboards (*.dc.html) to plain HTML pages that open by double-click.
// Usage (from the repo root):  node Documentation/03_UX_Design/visual_design/export_static.js
// Output: Documentation/03_UX_Design/visual_design/static/  (index.html = gallery, one .html per screen)
'use strict';
const fs = require('fs');
const path = require('path');

const SRC = __dirname;
const OUT = path.join(SRC, 'static');
fs.mkdirSync(OUT, { recursive: true });

class DCLogic {
  constructor() { this.props = {}; this.state = {}; }
  setState(s) { Object.assign(this.state, s); }
  forceUpdate() {}
}

function lookup(scope, expr) {
  expr = expr.trim();
  if (expr === 'true') return true;
  if (expr === 'false') return false;
  if (/^-?\d+(\.\d+)?$/.test(expr)) return Number(expr);
  let v = scope;
  for (const part of expr.split('.')) {
    if (v == null) return '';
    v = v[part];
  }
  return v;
}

const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

function fillHoles(text, scope) {
  // boolean attributes bound to a hole: checked="{{x}}" -> checked / removed
  text = text.replace(/\s(checked|selected|disabled)="\{\{([^}]+)\}\}"/g, (_, attr, e) => (lookup(scope, e) ? ` ${attr}` : ''));
  return text.replace(/\{\{([^}]+)\}\}/g, (_, e) => {
    const v = lookup(scope, e);
    return v == null ? '' : esc(v);
  });
}

// Expand <sc-for list="{{x}}" as="y">…</sc-for> (nested) and <sc-if value="{{x}}">…</sc-if>
function expand(html, scope) {
  let out = '';
  let i = 0;
  const open = /<sc-(for|if)\b([^>]*)>/g;
  while (true) {
    open.lastIndex = i;
    const m = open.exec(html);
    if (!m) { out += fillHoles(html.slice(i), scope); break; }
    out += fillHoles(html.slice(i, m.index), scope);
    const tag = m[1];
    // find matching close tag, counting nesting of the same tag
    const re = new RegExp(`<sc-${tag}\\b[^>]*>|</sc-${tag}>`, 'g');
    re.lastIndex = m.index + m[0].length;
    let depth = 1, mm, bodyEnd = -1, closeEnd = -1;
    while ((mm = re.exec(html))) {
      if (mm[0].startsWith('</')) { depth--; if (depth === 0) { bodyEnd = mm.index; closeEnd = re.lastIndex; break; } }
      else depth++;
    }
    if (bodyEnd < 0) throw new Error(`Unclosed <sc-${tag}>`);
    const body = html.slice(m.index + m[0].length, bodyEnd);
    const attrs = m[2];
    if (tag === 'for') {
      const listExpr = /list="\{\{([^}]+)\}\}"/.exec(attrs)[1];
      const as = /as="([^"]+)"/.exec(attrs)[1];
      const list = lookup(scope, listExpr) || [];
      list.forEach((item, idx) => { out += expand(body, { ...scope, [as]: item, $index: idx }); });
    } else {
      const cond = lookup(scope, /value="\{\{([^}]+)\}\}"/.exec(attrs)[1]);
      if (cond) out += expand(body, scope);
    }
    i = closeEnd;
  }
  return out;
}

function exportBoard(file, board) {
  const src = fs.readFileSync(path.join(SRC, file), 'utf8');
  const title = (/<title>([\s\S]*?)<\/title>/.exec(src) || [, file])[1];
  const lang = (/<html lang="([^"]+)"/.exec(src) || [, 'en'])[1];
  const xdc = /<x-dc>([\s\S]*?)<\/x-dc>/.exec(src)[1];
  const helmet = (/<helmet>([\s\S]*?)<\/helmet>/.exec(xdc) || [, ''])[1];
  const markup = xdc.replace(/<helmet>[\s\S]*?<\/helmet>/, '');
  const script = /<script type="text\/x-dc"[^>]*>([\s\S]*?)<\/script>/.exec(src)[1];
  const Component = new Function('DCLogic', `${script}\nreturn Component;`)(DCLogic);
  const vals = new Component().renderVals();
  let body = expand(markup, vals)
    .replace(/\shint-[a-z-]+="[^"]*"/g, '')
    .replace(/href="([^"#:]+)\.dc\.html"/g, (_, n) => `href="${n === 'Main' ? 'C02-Home' : n}.html"`);
  const fluid = board.expand === 'fill';
  const wrapper = fluid
    ? `<div style="min-height:100vh">${body}</div>`
    : `<div style="min-height:100vh;display:flex;align-items:flex-start;justify-content:center;padding:32px 16px;box-sizing:border-box;background:#E6E9EE">
<div style="border-radius:${board.radius || 0}px;overflow:hidden;box-shadow:0 8px 32px rgba(16,24,40,.18);flex-shrink:0">${body}</div></div>`;
  const html = `<!doctype html>
<html lang="${lang}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${title} — ${board.title || file}</title>
${helmet.trim()}
</head>
<body>
<a href="index.html" style="position:fixed;bottom:16px;right:16px;z-index:10;font:600 13px system-ui,sans-serif;background:#1B2430;color:#fff;text-decoration:none;padding:8px 12px;border-radius:8px">&larr; All screens</a>
${wrapper}
</body>
</html>
`;
  const base = file === 'Main.dc.html' ? 'C02-Home' : file.replace('.dc.html', '');
  const outName = base + '.html';
  fs.writeFileSync(path.join(OUT, outName), html);
  // bare version (screen only, exact size) used to take the PNG
  fs.mkdirSync(path.join(OUT, '_raw'), { recursive: true });
  fs.writeFileSync(path.join(OUT, '_raw', outName), `<!doctype html>
<html lang="${lang}"><head><meta charset="utf-8">${helmet.trim()}</head>
<body style="margin:0">${body}</body></html>
`);
  return { outName, base };
}

// Headless Edge/Chrome for PNG screenshots (optional: skipped if neither is installed)
const { execFileSync } = require('child_process');
const BROWSER = [
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
].find((p) => fs.existsSync(p));
function screenshot(base, w, h) {
  if (!BROWSER) return false;
  fs.mkdirSync(path.join(OUT, 'png'), { recursive: true });
  const target = path.join(OUT, 'png', base + '.png');
  const url = 'file:///' + path.join(OUT, '_raw', base + '.html').replace(/\\/g, '/');
  try {
    execFileSync(BROWSER, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=2',
      `--window-size=${w},${h}`, '--virtual-time-budget=4000', `--screenshot=${target}`, url], { stdio: 'ignore', timeout: 60000 });
    return fs.existsSync(target);
  } catch (e) { return fs.existsSync(target); }
}

const canvas = JSON.parse(fs.readFileSync(path.join(SRC, 'canvas.json'), 'utf8'));
const pages = canvas.pages && canvas.pages.length ? canvas.pages : [{ id: '', name: canvas.title }];
let sections = '';
for (const pg of pages) {
  const files = canvas.order.filter((f) => (canvas.boards[f].page || pages[0].id) === pg.id);
  const cards = files.map((f) => {
    const b = canvas.boards[f];
    const { outName: out, base } = exportBoard(f, b);
    const scale = b.expand === 'fill' ? 0.5 : 0.6;
    const w = b.w, h = b.h;
    const hasPng = screenshot(base, w, h);
    console.log(`  ${base}: page${hasPng ? ' + png' : ''}`);
    const thumb = hasPng
      ? `<img src="png/${base}.png" alt="${esc(b.title || f)}" style="display:block;width:100%;height:100%;object-fit:cover;object-position:top">`
      : `<span style="display:flex;height:100%;align-items:center;justify-content:center;font:14px system-ui;color:#5B6675">Open screen</span>`;
    return `<figure style="margin:0;display:flex;flex-direction:column;gap:8px">
<figcaption style="font:600 14px system-ui,sans-serif;color:#1B2430"><a href="${out}" style="color:inherit">${esc(b.title || f)}</a></figcaption>
<a href="${out}" style="display:block;width:${Math.round(w * scale)}px;height:${Math.round(h * scale)}px;overflow:hidden;border-radius:${Math.round((b.radius || 6) * scale)}px;box-shadow:0 4px 16px rgba(16,24,40,.15);background:#fff">
${thumb}</a>
</figure>`;
  }).join('\n');
  sections += `<section style="display:flex;flex-direction:column;gap:16px">
<h2 style="margin:0;font:700 22px system-ui,sans-serif;color:#1B2430">${esc(pg.name)}</h2>
<div style="display:flex;flex-wrap:wrap;gap:28px;align-items:flex-start">${cards}</div></section>\n`;
}

fs.writeFileSync(path.join(OUT, 'index.html'), `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${esc(canvas.title)}</title>
<style>
body{margin:0;background:#EEF0F3}
</style>
</head>
<body>
<main style="padding:32px;display:flex;flex-direction:column;gap:40px">
<header style="display:flex;flex-direction:column;gap:4px">
<h1 style="margin:0;font:700 28px system-ui,sans-serif;color:#1B2430">${esc(canvas.title)}</h1>
<p style="margin:0;font:14px system-ui,sans-serif;color:#5B6675">Static export of the design canvas · sample data only · click any screen to open it full size (links between screens work).</p>
</header>
${sections}
</main>
</body>
</html>
`);
console.log('Exported to', OUT);
for (const f of fs.readdirSync(OUT)) console.log(' ', f);
