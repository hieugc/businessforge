import { readFileSync } from 'node:fs';

const baseline = JSON.parse(readFileSync(new URL('./studio-ui-reuse-baseline.json', import.meta.url), 'utf8'));
const studioRoot = 'src/BusinessForge.Studio/src/';
const generatedForm = 'features/template-catalog/CreateForm.tsx';
const replacements = { button: 'Button', input: 'FormField', table: 'DataTable', dialog: 'Modal' };

export function classifyNativeControl(node) {
  const tag = node.name.type === 'JSXIdentifier' ? node.name.name : null;
  if (tag !== 'input') return ['button', 'table', 'dialog'].includes(tag) ? tag : null;
  const type = node.attributes.find(attr => attr.type === 'JSXAttribute' && attr.name.name === 'type');
  const value = type?.value?.type === 'Literal' ? type.value.value
    : type?.value?.expression?.type === 'Literal' ? type.value.expression.value : undefined;
  return value === undefined || ['text', 'password', 'email', 'search'].includes(value) ? 'input' : null;
}

export function createStudioUiReuseRule(legacy) {
  return {
    meta: {
      type: 'problem',
      schema: [],
      messages: { reuse: 'Use shared/ui/{{component}} instead of native <{{tag}}>. Existing legacy allowances must not grow.' },
    },
    create(context) {
      const filename = context.filename.replaceAll('\\', '/');
      const index = filename.lastIndexOf(studioRoot);
      if (index < 0) return {};
      const relative = filename.slice(index + studioRoot.length);
      if (!/^(app|features)\//.test(relative) || relative === generatedForm) return {};
      const allowed = Object.hasOwn(legacy, relative) ? legacy[relative] : {};
      const counts = {};
      return {
        JSXOpeningElement(node) {
          const tag = classifyNativeControl(node);
          if (!tag) return;
          counts[tag] = (counts[tag] ?? 0) + 1;
          if (counts[tag] > (allowed[tag] ?? 0))
            context.report({ node, messageId: 'reuse', data: { component: replacements[tag], tag } });
        },
      };
    },
  };
}

export const studioUiReuse = createStudioUiReuseRule(baseline);
