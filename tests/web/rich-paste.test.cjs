// The editor of Email (ms3d.rich in ui.js) in a real Chromium (the engine of WebView2) without a window, with its own DOMParser.
// Run: node --test tests/web/rich-paste.test.cjs (skipped where neither Chrome nor Edge is installed; Edge refuses to start
// without a window on some PCs, so Chrome comes first).
const { test, before, after } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawn } = require('node:child_process');

const browserPath = ['C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(fs.existsSync);
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'rich-paste-'));
let browser, socket, id = 0;
const waiting = new Map();

const send = (method, params = {}) => new Promise(resolve => { const n = ++id; waiting.set(n, resolve); socket.send(JSON.stringify({ id: n, method, params })); });
async function run(expression) {
  const r = await send('Runtime.evaluate', { expression, returnByValue: true });
  if (r.result.exceptionDetails) throw new Error(r.result.exceptionDetails.exception?.description ?? 'erreur');
  return r.result.result.value;
}

before(async () => {
  if (!browserPath) return;
  browser = spawn(browserPath, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profile}`, '--no-first-run', 'about:blank'], { stdio: 'ignore' });
  const portFile = path.join(profile, 'DevToolsActivePort');
  for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await new Promise(r => setTimeout(r, 100));
  const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
  let page;
  for (let i = 0; i < 50 && !page; i++) {
    page = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(t => t.type === 'page');
    if (!page) await new Promise(r => setTimeout(r, 100));
  }
  socket = new WebSocket(page.webSocketDebuggerUrl);
  socket.onmessage = e => { const m = JSON.parse(e.data); waiting.get(m.id)?.(m); waiting.delete(m.id); };
  await new Promise(r => socket.onopen = r);
  await run(fs.readFileSync(path.join(__dirname, '../../src/MS3DPRINT.Manager.Ui/wwwroot/ui.js'), 'utf8') + ';1');
});

after(() => { socket?.close(); browser?.kill(); try { fs.rmSync(profile, { recursive: true, force: true }); } catch { } });

test('a hostile paste keeps no script, handler, style nor odd link', { skip: !browserPath && 'navigateur absent' }, async () => {
  const html = await run(`ms3d.rich.pasted('<style>p{}</style><p style="color:red" onclick="x()">Texte<script>alert(1)</script>'
    + '<img src=x onerror="alert(2)"><a href="javascript:alert(3)">piège</a><a href="https://ms3dprint.fr" target="_blank">site</a></p>'
    + '<table><tr><td colspan="2" style="x" onmouseover="y()">A</td><td rowspan="javascript:1">B</td></tr></table><iframe src="https://x"></iframe>', '')`);
  assert.doesNotMatch(html, /script|onerror|onclick|onmouseover|style|javascript|iframe|img|target/i);
  assert.match(html, /<a href="https:\/\/ms3dprint.fr">site<\/a>/);
  assert.match(html, /<td colspan="2">A<\/td><td>B<\/td>/);
  assert.match(html, /<a>piège<\/a>/);
});

test('a Markdown table from ChatGPT becomes a table, its text escaped', { skip: !browserPath && 'navigateur absent' }, async () => {
  const html = await run(`ms3d.rich.pasted('', 'Voici le devis :\\n| Pièce | Prix |\\n|---|:---:|\\n| Clip <b> | 2 € |\\n| Support | 5 € |\\nMerci')`);
  assert.equal(html, 'Voici le devis :<br><table><thead><tr><th>Pièce</th><th>Prix</th></tr></thead><tbody><tr><td>Clip &lt;b&gt;</td><td>2 €</td></tr>'
    + '<tr><td>Support</td><td>5 €</td></tr></tbody></table><br>Merci<br>');
});

test('plain text without a table stays plain text', { skip: !browserPath && 'navigateur absent' }, async () => {
  assert.equal(await run(`ms3d.rich.pasted('', 'Un | deux, sans tableau')`), null);
});
