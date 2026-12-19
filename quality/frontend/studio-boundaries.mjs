import { readFileSync } from 'node:fs';
import { dirname, isAbsolute, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const sourceRoot = fileURLToPath(new URL('../../src/BusinessForge.Studio/src/', import.meta.url));
const policyUrl = new URL('../../docs/architecture/rules/scaffold.json', import.meta.url);
const { allowedStudioFeatureImports: approvedEdges } = JSON.parse(readFileSync(policyUrl, 'utf8'));

function owner(file) {
  const path = relative(sourceRoot, file);
  if (!path || path === '..' || path.startsWith('..' + sep) || isAbsolute(path)) return null;
  return path.split(sep);
}

function literal(node) {
  if (node?.type === 'Literal' && typeof node.value === 'string') return node.value;
  if (node?.type === 'TemplateLiteral' && !node.expressions.length) return node.quasis[0].value.cooked;
  return null;
}

export const studioBoundaries = {
  meta: {
    type: 'problem',
    schema: [],
    messages: {
      shared: 'Shared Studio code must not import app or feature modules.',
      app: 'A Studio feature must not import the app shell.',
      edge: 'Cross-feature import {{from}} → {{to}} is not allowed by docs/architecture/rules/scaffold.json.',
      transport: 'Studio presenters use typed props and callbacks, not HTTP transport.',
      dynamic: 'Use an explicit module path so Studio architecture can verify this dependency.',
    },
  },
  create(context) {
    const filename = context.physicalFilename;
    const from = owner(filename);
    if (!from || !['features', 'shared'].includes(from[0])) return {};

    function check(node, module, dynamic = false) {
      const specifier = literal(module);
      if (specifier === null) {
        if (dynamic) context.report({ node, messageId: 'dynamic' });
        return;
      }
      if (!specifier.startsWith('.') && !isAbsolute(specifier)) return; // No aliases in the current Studio tsconfig.
      const to = owner(resolve(dirname(filename), specifier.split(/[?#]/, 1)[0]));
      if (!to) return;

      const transport = to[0] === 'shared' &&
        (to[1] === 'api' || to[1] === 'session-api' || /^session-api\.[cm]?[jt]sx?$/.test(to[1] ?? ''));
      const presenter = (from[0] === 'shared' && from[1] === 'ui')
        || (from[0] === 'features' && from[1] === 'entity-designer');
      if (transport && presenter) {
        context.report({ node, messageId: 'transport' });
      } else if (from[0] === 'shared' && ['app', 'features'].includes(to[0])) {
        context.report({ node, messageId: 'shared' });
      } else if (from[0] === 'features') {
        if (to[0] === 'app') {
          context.report({ node, messageId: 'app' });
        } else if (to[0] === 'features' && from[1] !== to[1] &&
          !(Object.hasOwn(approvedEdges, from[1]) && approvedEdges[from[1]].includes(to[1]))) {
          context.report({ node, messageId: 'edge', data: { from: from[1], to: to[1] } });
        }
      }
    }

    return {
      ImportDeclaration: (node) => check(node, node.source),
      ExportNamedDeclaration: (node) => check(node, node.source),
      ExportAllDeclaration: (node) => check(node, node.source),
      ImportExpression: (node) => check(node, node.source, true),
      TSImportType: (node) => check(node, node.source ?? node.argument?.literal),
      TSImportEqualsDeclaration: (node) => {
        if (node.moduleReference.type === 'TSExternalModuleReference') check(node, node.moduleReference.expression);
      },
      CallExpression: (node) => {
        if (node.callee.type === 'Identifier' && node.callee.name === 'require') {
          check(node, node.arguments[0], true);
        }
      },
    };
  },
};
