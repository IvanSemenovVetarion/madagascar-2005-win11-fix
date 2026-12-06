// Publisher for the madagascar-fix repository (run through Electron-as-Node).
// Usage: GH_TOKEN=... node publish.mjs repo|release
import fs from 'node:fs';

const token = process.env.GH_TOKEN;
if (!token) { console.error('GH_TOKEN is required'); process.exit(2); }
const API = 'https://api.github.com';
const OWNER = process.env.GH_OWNER || 'IvanSemenovVetarion';
const NAME = 'madagascar-2005-win11-fix';
const UA = 'madagascar-fix-publisher';

async function gh(path, opts = {}) {
  const res = await fetch(API + path, {
    ...opts,
    headers: {
      Authorization: `Bearer ${token}`,
      Accept: 'application/vnd.github+json',
      'X-GitHub-Api-Version': '2022-11-28',
      'User-Agent': UA,
      ...(opts.headers || {}),
    },
  });
  const text = await res.text();
  let body;
  try { body = JSON.parse(text); } catch { body = text; }
  return { status: res.status, body };
}

const DESCRIPTION =
  'Launch, sound and Full HD fixes for Madagascar (2005, Activision/Beenox) on Windows 10/11 — one file: ' +
  'in-memory DirectSound crash patch + DSOAL + resolution chooser. / Фикс запуска, звука и Full HD для «Мадагаскара» (2005).';

const TOPICS = [
  'madagascar', 'activision', 'beenox', 'renderware', 'directsound', 'dsoal', 'openal',
  'windows-11', 'windows-10', 'retro-gaming', 'game-fix', 'full-hd', 'eax', 'directx-8',
  'game-launcher', 'russian', 'csharp',
];

async function cmdRepo() {
  const me = await gh('/user');
  if (me.status !== 200) throw new Error(`identity failed: ${me.status} ${JSON.stringify(me.body).slice(0, 300)}`);
  console.log(`identity: ${me.body.login} (${me.body.name || '-'})`);

  const existing = await gh(`/repos/${OWNER}/${NAME}`);
  if (existing.status === 200) {
    console.log(`repository already exists: ${existing.body.html_url}`);
  } else {
    const created = await gh('/user/repos', {
      method: 'POST',
      body: JSON.stringify({
        name: NAME,
        description: DESCRIPTION,
        homepage: '',
        private: false,
        has_issues: true,
        has_projects: false,
        has_wiki: false,
        auto_init: false,
      }),
    });
    if (created.status !== 201) throw new Error(`create failed: ${created.status} ${JSON.stringify(created.body).slice(0, 400)}`);
    console.log(`created: ${created.body.html_url}`);
  }

  const topics = await gh(`/repos/${OWNER}/${NAME}/topics`, {
    method: 'PUT',
    body: JSON.stringify({ names: TOPICS }),
  });
  console.log(`topics: ${topics.status} ${(topics.body.names || []).length} -> ${(topics.body.names || []).join(', ')}`);
}

async function cmdRelease() {
  const notes = fs.readFileSync(new URL('./RELEASE_NOTES.md', import.meta.url), 'utf8');
  const zipPath = new URL('./dist/madagascar-fix-v2.0.zip', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1');

  let rel = await gh(`/repos/${OWNER}/${NAME}/releases/tags/v2.0`);
  if (rel.status === 200) {
    console.log(`release v2.0 already exists: ${rel.body.html_url}`);
  } else {
    rel = await gh(`/repos/${OWNER}/${NAME}/releases`, {
      method: 'POST',
      body: JSON.stringify({
        tag_name: 'v2.0',
        target_commitish: 'main',
        name: 'v2.0 — sound fixed',
        body: notes,
        draft: false,
        prerelease: false,
      }),
    });
    if (rel.status !== 201) throw new Error(`release failed: ${rel.status} ${JSON.stringify(rel.body).slice(0, 400)}`);
    console.log(`release created: ${rel.body.html_url}`);
  }

  const bin = fs.readFileSync(zipPath);
  const assetName = 'madagascar-fix-v2.0.zip';
  const has = (rel.body.assets || []).some((a) => a.name === assetName);
  if (has) {
    console.log(`asset already uploaded: ${assetName}`);
    return;
  }
  const url = `https://uploads.github.com/repos/${OWNER}/${NAME}/releases/${rel.body.id}/assets?name=${encodeURIComponent(assetName)}`;
  const up = await fetch(url, {
    method: 'POST',
    headers: {
      Authorization: `Bearer ${token}`,
      Accept: 'application/vnd.github+json',
      'User-Agent': UA,
      'Content-Type': 'application/zip',
      'Content-Length': String(bin.length),
    },
    body: bin,
  });
  const txt = await up.text();
  console.log(`asset upload: ${up.status} ${txt.slice(0, 200)}`);
}

const cmd = process.argv[2];
if (cmd === 'repo') await cmdRepo();
else if (cmd === 'release') await cmdRelease();
else { console.error('usage: node publish.mjs repo|release'); process.exit(2); }
