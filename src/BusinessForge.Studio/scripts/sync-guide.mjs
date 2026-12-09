import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { importGuideJson, validateGuideSection } from '../src/features/guide/guide-schema.ts';
import { DEFAULT_GUIDE_SECTIONS } from '../src/features/guide/default-guide-sections.ts';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const targetFile = path.resolve(__dirname, '../src/features/guide/default-guide-sections.ts');

const args = process.argv.slice(2);
if (args.includes('--check')) {
  let hasError = false;
  for (const section of DEFAULT_GUIDE_SECTIONS) {
    const res = validateGuideSection(section);
    if (!res.valid) {
      console.error(`Invalid default guide section "${section.id}": ${res.errors.join(' ')}`);
      hasError = true;
    }
  }
  if (hasError) process.exit(1);
  console.log(`Guide check passed (${DEFAULT_GUIDE_SECTIONS.length} sections).`);
  process.exit(0);
}

const inputPath = args[0];
if (!inputPath) {
  console.error('Usage: node scripts/sync-guide.mjs <exported-guide.json> | --check');
  process.exit(1);
}

const raw = fs.readFileSync(path.resolve(process.cwd(), inputPath), 'utf8');
const parsed = importGuideJson(raw);
if (!parsed.ok) {
  console.error(`Invalid guide JSON: ${parsed.error}`);
  process.exit(1);
}

const output = `import type { GuideSection } from './guide-schema';\n\nexport const DEFAULT_GUIDE_SECTIONS: GuideSection[] = ${JSON.stringify(parsed.sections, null, 2)};\n`;
fs.writeFileSync(targetFile, output, 'utf8');
console.log(`Updated ${path.relative(process.cwd(), targetFile)} with ${parsed.sections.length} sections.`);
