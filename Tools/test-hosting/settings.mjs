// Used by setup-server.sh (D-133). Writes the trial server's settings into out/test-site/web.config (IIS never shows
// that file to visitors) and keeps the keys in ~/KaamKaaj-keys, so a later upload keeps the same ones.
// In: SITE, DB_SERVER, DB_NAME, DB_USER, DB_PASSWORD (environment) and `dotnet user-secrets list` on standard input.
// Out: the settings as shell exports, for the commands that run from this PC.
import { randomBytes } from 'node:crypto'
import { existsSync, readFileSync, writeFileSync } from 'node:fs'

const [webConfig, keysFile] = process.argv.slice(2)
const { SITE: site, DB_SERVER, DB_NAME, DB_USER, DB_PASSWORD } = process.env
const quote = (value) => `"${value.replaceAll('"', '""')}"`
const secrets = Object.fromEntries(readFileSync(0, 'utf8').split(/\r?\n/).filter((l) => l.startsWith('WhatsApp:'))
  .map((l) => { const at = l.indexOf(' = '); return [l.slice(0, at), l.slice(at + 3)] }))

if (!existsSync(keysFile)) {
  const key = (bytes) => randomBytes(bytes).toString('base64')
  writeFileSync(keysFile, JSON.stringify({
    Auth__SigningKey: key(48), Otp__HashKey: key(48), Files__LinkSigningKey: key(48), Payments__AccountKey: key(32),
  }, null, 2))
}

const settings = {
  ASPNETCORE_ENVIRONMENT: 'HostedTest',
  ConnectionStrings__WorkerMarketplace: `Server=${DB_SERVER};Database=${DB_NAME};`
    + (DB_USER ? `User Id=${quote(DB_USER)};Password=${quote(DB_PASSWORD)};` : 'Trusted_Connection=True;')
    + 'Encrypt=True;TrustServerCertificate=True',
  ...JSON.parse(readFileSync(keysFile, 'utf8')),
  Payments__TestGatewayBaseUrl: site,
  Payments__ReturnUrlPrefixes__1: `${site}/`,
  Companies__InvitationLinkBaseUrl: site,
  Staff__AdminSiteUrl: `${site}/admin`,
  AllowedHosts: new URL(site).hostname,
}
for (const name of ['PhoneNumberId', 'BusinessAccountId', 'AccessToken']) {
  if (secrets[`WhatsApp:${name}`]) settings[`WhatsApp__${name}`] = secrets[`WhatsApp:${name}`]
}

const xml = (value) => value.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('"', '&quot;')
// The uploaded site uses the host's inside name, so it keeps working when remote access is switched off again.
const inside = { ...settings, ConnectionStrings__WorkerMarketplace: settings.ConnectionStrings__WorkerMarketplace
  .replace(/^Server=([a-z0-9]+)\.public\.databaseasp\.net;/i, 'Server=$1.databaseasp.net;') }
const variables = Object.entries(inside)
  .map(([name, value]) => `          <environmentVariable name="${name}" value="${xml(value)}" />`).join('\n')
const before = readFileSync(webConfig, 'utf8').replace(/<environmentVariables>[\s\S]*?<\/environmentVariables>\s*<\/aspNetCore>/, '</aspNetCore>')
const after = before
  .replace(/(<aspNetCore [^>]*?)\s*\/>/, '$1></aspNetCore>')
  .replace('</aspNetCore>', () => `\n        <environmentVariables>\n${variables}\n        </environmentVariables>\n      </aspNetCore>`)
if (after === before) throw new Error('web.config has no <aspNetCore> part')
writeFileSync(webConfig, after)

console.log(Object.entries(settings).map(([name, value]) => `export ${name}='${value.replaceAll("'", `'\\''`)}'`).join('\n'))
