import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const workspace = new URL('./', import.meta.url);
const json = (url) => JSON.parse(readFileSync(new URL(url, workspace), 'utf8'));
const policy = json('../../../config/dependencies/dependency-policy.json');
const manifest = json('./package.json');
const report = JSON.parse(execFileSync('pnpm', ['licenses', 'list', '--json'], {
  cwd: fileURLToPath(workspace), encoding: 'utf8', timeout: 30000
}));
const entries = Object.values(report).flat();
if (entries.length === 0) throw new Error('Performance dependencies are not installed.');
for (const entry of entries) {
  if (!policy.allowedLicenses.includes(entry.license)) {
    throw new Error('Unapproved performance dependency: ' + entry.name + ' (' + (entry.license ?? 'unknown license') + ')');
  }
}
for (const [name, version] of Object.entries(manifest.devDependencies)) {
  if (!entries.some((entry) => entry.name === name && entry.versions.includes(version))) {
    throw new Error('Missing installed license evidence for ' + name + '@' + version);
  }
}
console.log('Performance dependency licenses: ' + entries.length + ' installed packages approved.');
