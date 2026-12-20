import fs from 'node:fs';
import path from 'node:path';

const repoRoot = process.argv[2] || process.cwd();
const refsRoot = path.join(repoRoot, '.references', 'ui-libraries');
const outFile = path.join(
  repoRoot,
  'src',
  'BusinessForge.Studio',
  'src',
  'features',
  'generation',
  'ui-library-catalog.generated.json',
);

const SOURCES = [
  { dir: 'shadcn-ui/apps/v4/registry/new-york-v4/ui', registry: 'shadcn/ui', category: 'Primitives', license: 'MIT' },
  { dir: 'shadcn-ui/apps/v4/registry/new-york-v4/blocks', registry: 'shadcn/ui', category: 'Blocks', license: 'MIT' },
  { dir: 'blocks/content/components', registry: 'Blocks.so', category: 'Blocks', license: 'MIT' },
  { dir: 'blocks/src/components', registry: 'Blocks.so', category: 'App UI', license: 'MIT' },
  { dir: 'untitled-ui-react/src/components', registry: 'Untitled UI', category: 'Components', license: 'MIT' },
  { dir: 'untitled-ui-react/components', registry: 'Untitled UI', category: 'Components', license: 'MIT' },
  { dir: 'tremor/src/components', registry: 'Tremor', category: 'Dashboard & Charts', license: 'Apache-2.0' },
  { dir: 'coss-ui/apps/ui/registry', registry: 'Coss UI', category: 'Patterns & UI', license: 'MIT' },
  { dir: 'coss-ui/packages', registry: 'Coss UI', category: 'Primitives', license: 'MIT' },
  { dir: 'shadcn-admin/src/features', registry: 'Shadcn Admin', category: 'Admin Pages', license: 'MIT' },
  { dir: 'shadcn-admin/src/components', registry: 'Shadcn Admin', category: 'Admin UI', license: 'MIT' },
  { dir: 'refine/packages/antd/src/components', registry: 'Refine', category: 'CRUD (AntD)', license: 'MIT' },
  { dir: 'refine/packages/mui/src/components', registry: 'Refine', category: 'CRUD (MUI)', license: 'MIT' },
  { dir: 'refine/packages/mantine/src/components', registry: 'Refine', category: 'CRUD (Mantine)', license: 'MIT' },
  { dir: 'refine/packages/chakra-ui/src/components', registry: 'Refine', category: 'CRUD (Chakra)', license: 'MIT' },
];

const IGNORE_NAMES = new Set(['index', 'page', 'layout', 'loading', 'error', 'not-found']);

function walkTsx(dir, results = []) {
  if (!fs.existsSync(dir)) return results;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    if (entry.name.startsWith('.') || entry.name === 'node_modules' || entry.name === '__tests__') continue;
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walkTsx(full, results);
    } else if (
      entry.isFile() &&
      entry.name.endsWith('.tsx') &&
      !entry.name.endsWith('.test.tsx') &&
      !entry.name.endsWith('.spec.tsx') &&
      !entry.name.endsWith('.stories.tsx')
    ) {
      results.push(full);
    }
  }
  return results;
}

function toDisplayName(base) {
  return base
    .replace(/[-_]+/g, ' ')
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/\b\w/g, (m) => m.toUpperCase())
    .trim();
}

const seen = new Set();
const items = [];

for (const src of SOURCES) {
  const absDir = path.join(refsRoot, src.dir);
  const files = walkTsx(absDir);
  for (const file of files) {
    let base = path.basename(file, '.tsx');
    if (base.toLowerCase() === 'index') {
      base = path.basename(path.dirname(file));
    }
    if (IGNORE_NAMES.has(base.toLowerCase()) || base === 'components' || base === 'src') continue;
    const relFromSource = path.relative(absDir, file).replace(/\\/g, '/');
    const relFromRefs = path.relative(refsRoot, file).replace(/\\/g, '/');
    const id = `${src.registry.toLowerCase().replace(/[^a-z0-9]+/g, '-')}:${relFromSource.replace(/\.tsx$/, '').replace(/\//g, '.')}`;
    const dedupeKey = `${src.registry}:${src.category}:${base.toLowerCase()}`;
    if (seen.has(dedupeKey)) continue;
    seen.add(dedupeKey);
    items.push({
      id,
      name: toDisplayName(base),
      registry: src.registry,
      category: src.category,
      license: src.license,
      sourcePath: relFromRefs,
    });
  }
}

items.sort((a, b) => a.registry.localeCompare(b.registry) || a.name.localeCompare(b.name));

const counts = {};
for (const item of items) {
  counts[item.registry] = (counts[item.registry] ?? 0) + 1;
}

fs.writeFileSync(outFile, JSON.stringify({ generatedFrom: '.references/ui-libraries', total: items.length, counts, items }, null, 2) + '\n', 'utf8');
console.log(`Synced ${items.length} UI components into ${path.relative(repoRoot, outFile)}`);
console.log(JSON.stringify(counts, null, 2));
