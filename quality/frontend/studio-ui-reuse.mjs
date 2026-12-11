import { readFileSync } from 'node:fs';
import { posix, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { nativeReuse, reuseCheckCommand, sharedUiRoot, textFieldTypes } from './studio-ui-reuse-policy.mjs';

const baseline = JSON.parse(readFileSync(new URL('./studio-ui-reuse-baseline.json', import.meta.url), 'utf8'));
const studioRoot = 'src/BusinessForge.Studio/src/';
const sourceRoot = fileURLToPath(new URL('../../' + studioRoot, import.meta.url)).replaceAll('\\', '/');
const generatedForm = 'features/template-catalog/CreateForm.tsx';
const primitiveTags = {
  'shared/ui/Button.tsx': 'button',
  'shared/ui/FormField.tsx': 'input',
  'shared/ui/DataTable.tsx': 'table',
  'shared/ui/Modal.tsx': 'dialog',
};

function literalAttribute(node, name) {
  const attr = node.attributes.find(attr => attr.type === 'JSXAttribute' && attr.name.name === name);
  const value = attr?.value?.type === 'JSXExpressionContainer' ? attr.value.expression : attr?.value;
  return value?.type === 'Literal' ? value.value : undefined;
}

function isPrimitiveElement(relative, tag, node) {
  return primitiveTags[relative] === tag ||
    (relative === 'shared/ui/Tabs.tsx' && tag === 'button' && literalAttribute(node, 'role') === 'tab');
}

export function classifyNativeControl(node) {
  const tag = node.name.type === 'JSXIdentifier' ? node.name.name : null;
  if (tag !== 'input') return tag && Object.hasOwn(nativeReuse, tag) ? tag : null;
  const value = literalAttribute(node, 'type');
  return typeof value !== 'string' || textFieldTypes.includes(value.toLowerCase()) ? 'input' : null;
}

export function createStudioUiReuseRule(legacy) {
  return {
    meta: {
      type: 'problem',
      schema: [],
      messages: {
        reuse: 'BFUI001: Replace native <{{tag}}> with {{source}}. Import: {{importLine}}. {{fix}} Do not increase legacy allowances. Verify: {{check}}.',
        staleAllowance: 'BFUI002: {{file}} still reserves {{before}} native <{{tag}}> but uses {{actual}}. Reduce or remove its studio-ui-reuse-baseline.json entry. Verify: {{check}}.',
      },
    },
    create(context) {
      const filename = resolve(context.cwd, context.filename).replaceAll('\\', '/');
      if (!filename.startsWith(sourceRoot)) return {};
      const relative = filename.slice(sourceRoot.length);
      if (relative === generatedForm) return {};
      const allowed = Object.hasOwn(legacy, relative) ? legacy[relative] : {};
      const counts = {};
      return {
        JSXOpeningElement(node) {
          const tag = classifyNativeControl(node);
          if (!tag || isPrimitiveElement(relative, tag, node)) return;
          counts[tag] = (counts[tag] ?? 0) + 1;
          if (counts[tag] > (allowed[tag] ?? 0)) {
            const recipe = nativeReuse[tag];
            const source = sharedUiRoot + recipe.component;
            const importPath = posix.relative(posix.dirname(studioRoot + relative), source);
            const specifier = importPath.startsWith('../') ? importPath : './' + importPath;
            const importLine = 'import { ' + recipe.component + ' } from "' + specifier + '"';
            context.report({
              node,
              messageId: 'reuse',
              data: { tag, source: source + '.tsx', importLine, fix: recipe.fix, check: reuseCheckCommand },
            });
          }
        },
        'Program:exit'(node) {
          for (const [tag, before] of Object.entries(allowed)) {
            const actual = counts[tag] ?? 0;
            if (actual >= before) continue;
            context.report({ node, messageId: 'staleAllowance',
              data: { file: relative, tag, before, actual, check: reuseCheckCommand } });
          }
        },
      };
    },
  };
}

export const studioUiReuse = createStudioUiReuseRule(baseline);
