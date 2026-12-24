// Fails when the app's shipped packages (not test or build tools) have a high or critical advisory, apart from the
// ones accepted in Documentation/06_Testing/SECURITY_REVIEW.md (D-126). Run from an app folder:
//   node ../../.github/scripts/npm-audit.mjs [accepted-package ...]
import { execSync } from 'node:child_process'

const accepted = new Set(process.argv.slice(2))
let report
try {
  report = execSync('npm audit --omit=dev --json', { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] })
} catch (error) {
  report = error.stdout // npm audit exits non-zero when it finds anything
}

const found = Object.entries(JSON.parse(report).vulnerabilities ?? {})
  .filter(([, v]) => v.severity === 'high' || v.severity === 'critical')
const blocking = found.filter(([name]) => !accepted.has(name))
for (const [name, v] of found) {
  console.log(`${accepted.has(name) ? 'accepted' : 'BLOCKING'}: ${v.severity} ${name} ${v.range}`)
}
if (blocking.length > 0) {
  console.error(`${blocking.length} high / critical advisories not accepted in SECURITY_REVIEW.md`)
  process.exit(1)
}
console.log('No unaccepted high or critical advisories in shipped packages.')
