'use strict';
const fs = require('node:fs');
const crypto = require('node:crypto');
const path = require('node:path');
const REPOSITORY = 'remicks/RMPCS-Windows';
const BASE = `https://github.com/${REPOSITORY}`;
function versionTag(value) {
  if (typeof value !== 'string' || value.trim() !== value || !/^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$/.test(value)) throw new Error('Use an exact RMPCS release tag such as v0.9.2.');
  return value.slice(1);
}
function webhookToken(value) {
  let url;
  try { url = new URL((value || '').trim()); } catch { throw new Error('DISCORD_WEBHOOK_URL is missing or invalid. Set the repository Actions secret.'); }
  const match = /^\/api(?:\/v[0-9]+)?\/webhooks\/[0-9]{17,20}\/([A-Za-z0-9_-]{30,200})$/.exec(url.pathname);
  if (url.protocol !== 'https:' || !['discord.com', 'discordapp.com'].includes(url.hostname) || url.port || url.username || url.password || url.search || url.hash || !match) throw new Error('Use a standard HTTPS Discord webhook URL without query parameters.');
  return match[1];
}
function summarizeNotes(body) {
  // Keep announcements deterministic and short; the full changelog stays on GitHub.
  const lines = body.replace(/\r/g, '').replace(/```[^\n]*\n[\s\S]*?(?:```|$)/g, '').split('\n');
  const bullets = lines.filter(line => /^[-*+]\s+/.test(line)).map(line => line.replace(/^[-*+]\s+/, ''));
  const candidates = bullets.length ? bullets : lines.filter(line => line.trim() && !/^\s*(?:#|RMPCS\s+v\d|\[|https?:\/\/)/i.test(line));
  const highlights = [];
  for (const candidate of candidates) {
    let text = candidate.replace(/!?\[([^\]]*)\]\([^)]*\)/g, '$1').replace(/<[^>]*>/g, '').replace(/[*_`~]/g, '').replace(/@/g, '\uFF20').replace(/\s+/g, ' ').trim();
    if (!text) continue;
    // The first sentence. When that is only a lead-in, a bold "**Signed update checksums.**" or a label such as
    // "New: Signed updates.", the next sentence is added so the highlight still says something.
    const sentences = text.match(/\S.*?(?:[.!?](?=\s|$)|$)/gu) || [text];
    const leadIn = /^\s*\*\*[^*]+[.!?:]\*\*/.test(candidate) || /^[A-Z][A-Za-z]*: \S+(?: \S+){0,2}[.!?]$/u.test(sentences[0].trim());
    text = (leadIn && sentences.length > 1 ? sentences[0].trim() + ' ' + sentences[1].trim() : sentences[0].trim());
    if (text.length > 140) {
      const shortened = text.slice(0, 139).replace(/\s+\S*$/, '').trimEnd();
      text = shortened + '\u2026';
    }
    if (!highlights.includes(text)) highlights.push(text);
    if (highlights.length === 3) break;
  }
  return highlights.length ? highlights.map(text => `\u2022 ${text}`).join('\n') : 'See the release notes for details.';
}
function prepareRelease(release, tag) {
  const version = versionTag(tag);
  if (!release || release.draft !== false || release.tag_name !== tag || release.html_url !== `${BASE}/releases/tag/${tag}` || typeof release.body !== 'string' || release.body.length > 65536 || typeof release.prerelease !== 'boolean') throw new Error('The requested release is not a valid published RMPCS release.');
  const versionedSetup = `RMPCS-Setup-${version}-x64.exe`;
  const [major, minor, patch] = version.split('.').map(Number);
  const legacyRelease = major === 0 && (minor < 13 || minor === 13 && patch <= 8);
  const setupName = legacyRelease && !release.assets?.some(a => a.name === versionedSetup) ? 'RMPCS.Setup.exe' : versionedSetup;
  const names = [setupName, `RMPCS-v${version}-win-x64-portable.zip`, `RMPCS-v${version}-icons.zip`, `RMPCS-v${version}.zip`, 'RUNTIMES.md', 'SHA256SUMS.txt'];
  const unifiedSetup = major > 0 || minor > 14 || minor === 14 && patch >= 14;
  if (!unifiedSetup) names.push(`RMPCS-Setup-${version}-x64.msi`);
  const offline = major > 0 || minor > 14 || minor === 14 && patch >= 1;
  if (offline) names.push(`RMPCS-Offline-Setup-${version}-x64.exe`, `RMPCS-v${version}-win-x64-offline-portable.zip`);
  if (!Array.isArray(release.assets) || !names.every(name => release.assets.filter(a => a.name === name && a.state === 'uploaded' && Number.isSafeInteger(a.size) && a.size > 0 && a.browser_download_url === `${BASE}/releases/download/${tag}/${name}`).length === 1)) throw new Error('Release files are missing or still uploading. No announcement prepared.');
  const download = `${BASE}/releases/download/${tag}`;
  const notes = summarizeNotes(release.body);
  const offlineLinks = offline ? `\n[Offline setup](${download}/RMPCS-Offline-Setup-${version}-x64.exe) | [Offline portable](${download}/RMPCS-v${version}-win-x64-offline-portable.zip)` : '';
  return {
    name: `RMPCS ${tag} - Rusty's PC Toolkit${release.prerelease ? ' (Preview)' : ''}`,
    url: release.html_url,
    published_at: typeof release.published_at === 'string' && !Number.isNaN(Date.parse(release.published_at)) ? new Date(release.published_at).toISOString() : '',
    body: `${release.prerelease ? '**Preview release**' : '**New release**'}\n\n[Install RMPCS](${download}/${setupName}) | [Portable ZIP](${download}/RMPCS-v${version}-win-x64-portable.zip)${offlineLinks}\n[Runtime requirements](${download}/RUNTIMES.md) | [Checksums](${download}/SHA256SUMS.txt)\n\n${notes}\n\n[Full release notes and all downloads](${release.html_url})`
  };
}
// The post is built and sent here, not by a third-party action: on a `release: published` event such actions read the
// event's own release (the full GitHub notes) and ignore the prepared summary, and GITHUB_EVENT_PATH cannot be overridden.
function buildPayload(prepared) {
  if (!prepared || typeof prepared.name !== 'string' || typeof prepared.body !== 'string' || !String(prepared.url).startsWith(`${BASE}/releases/tag/`)) throw new Error('No prepared announcement to send.');
  const embed = {
    title: prepared.name.slice(0, 256),
    url: prepared.url,
    color: 12462926,
    description: prepared.body.length > 4000 ? prepared.body.slice(0, 3999) + '\u2026' : prepared.body,
    footer: { text: "Rusty's PC Toolkit" }
  };
  if (prepared.published_at) embed.timestamp = prepared.published_at;
  return { username: 'RMPCS Releases', allowed_mentions: { parse: [], users: [], roles: [], replied_user: false }, embeds: [embed] };
}
async function sendDiscord(secret, payload, { fetcher = fetch, sleep = ms => new Promise(done => setTimeout(done, ms)) } = {}) {
  webhookToken(secret);
  const endpoint = new URL(secret.trim()); endpoint.searchParams.set('wait', 'true');
  for (let attempt = 0; attempt < 4; attempt++) {
    let response;
    try { response = await fetcher(endpoint, { method: 'POST', redirect: 'error', signal: AbortSignal.timeout(30000), headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) }); }
    catch { throw new Error('Discord request failed. Its delivery is uncertain; check the channel before retrying.'); }
    if (response.status === 429 && attempt < 3) {
      const seconds = Number(response.headers.get('retry-after') || '1');
      await response.body?.cancel?.(); await sleep(Math.min(30, Math.max(1, Number.isFinite(seconds) ? seconds : 1)) * 1000); continue;
    }
    if (!response.ok) { await response.body?.cancel?.(); throw new Error(`Discord rejected the announcement (HTTP ${response.status}). Check the webhook secret and channel permissions.`); }
    const message = await response.json().catch(() => ({}));
    if (!message.id || message.mention_everyone !== false) throw new Error('Discord returned unexpected delivery details; check the channel before retrying.');
    return message.id;
  }
  throw new Error('Discord kept rate-limiting the announcement; nothing was posted.');
}
function testMessage(prepared, enabled) {
  return enabled ? { ...prepared, name: `[Test] ${prepared.name}`, body: `**Discord notification test**\nThis checks the announcement configuration for an existing release. No new version is being announced.\n\n${prepared.body}` } : prepared;
}
async function readRelease(tag, token, fetcher = fetch) {
  versionTag(tag);
  const response = await fetcher(`https://api.github.com/repos/${REPOSITORY}/releases/tags/${encodeURIComponent(tag)}`, {
    redirect: 'error', signal: AbortSignal.timeout(15000),
    headers: { Accept: 'application/vnd.github+json', Authorization: `Bearer ${token}`, 'X-GitHub-Api-Version': '2022-11-28', 'User-Agent': 'RMPCS-release-announcements' }
  });
  if (!response.ok) throw new Error(`Release metadata could not be verified (HTTP ${response.status}).`);
  if (Number(response.headers.get('content-length')) > 1048576) throw new Error('Release metadata exceeds its size budget.');
  const chunks = []; let bytes = 0;
  for await (const chunk of response.body) { bytes += chunk.length; if (bytes > 1048576) throw new Error('Release metadata exceeds its size budget.'); chunks.push(chunk); }
  return JSON.parse(Buffer.concat(chunks).toString('utf8'));
}
function outputFields(file, fields) {
  for (const [name, value] of Object.entries(fields)) {
    const delimiter = `RMPCS_${crypto.randomUUID()}`;
    fs.appendFileSync(file, `${name}<<${delimiter}\n${value}\n${delimiter}\n`, 'utf8');
  }
}
async function main() {
  if (process.env.GITHUB_REPOSITORY !== REPOSITORY) throw new Error('Announcements are restricted to the RMPCS repository.');
  const token = webhookToken(process.env.DISCORD_WEBHOOK_URL);
  console.log(`::add-mask::${token}`);
  const tag = process.env.RELEASE_TAG || `v${fs.readFileSync('release-version.txt', 'utf8').trim()}`;
  const prepared = testMessage(prepareRelease(await readRelease(tag, process.env.GH_TOKEN), tag), process.env.DISCORD_TEST === 'true');
  if (!process.env.GITHUB_OUTPUT) throw new Error('GitHub Actions output file is unavailable.');
  if (!process.env.RUNNER_TEMP) throw new Error('Runner temporary folder is unavailable.');
  const eventPath = path.join(process.env.RUNNER_TEMP, 'rmpcs-discord-release.json');
  fs.writeFileSync(eventPath, JSON.stringify(prepared), 'utf8');
  outputFields(process.env.GITHUB_OUTPUT, { name: prepared.name, url: prepared.url, event_path: eventPath });
  console.log(`Verified ${tag}: published release, complete download set, and webhook-secret format. No Discord request made during preflight.`);
}
async function send() {
  const file = process.env.PREPARED_ANNOUNCEMENT;
  if (!file || !process.env.RUNNER_TEMP || path.dirname(path.resolve(file)) !== path.resolve(process.env.RUNNER_TEMP)) throw new Error('The prepared announcement is missing.');
  const id = await sendDiscord(process.env.DISCORD_WEBHOOK_URL, buildPayload(JSON.parse(fs.readFileSync(file, 'utf8'))));
  console.log(`Announced in Discord (message ${id}).`);
}
if (require.main === module && process.argv[2] === 'send') send().catch(error => { console.error(`Announcement delivery failed: ${error.message} Secret values were not printed.`); process.exitCode = 1; });
else if (require.main === module) main().catch(() => { console.error('Announcement preflight failed. Check the saved webhook secret, exact release tag and completed release files. Secret values were not printed.'); process.exitCode = 1; });
module.exports = { versionTag, webhookToken, summarizeNotes, prepareRelease, testMessage, readRelease, outputFields, buildPayload, sendDiscord };
