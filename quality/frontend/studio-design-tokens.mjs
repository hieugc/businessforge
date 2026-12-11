import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const tokenCss = readFileSync(new URL('../../src/BusinessForge.Studio/src/shared/design-system/tokens.css', import.meta.url), 'utf8');
const definedTokens = new Set([...tokenCss.matchAll(/(--bf-[\w-]+)\s*:/g)].map(match => match[1]));
const sourceRoot = fileURLToPath(new URL('../../src/BusinessForge.Studio/src/', import.meta.url)).replaceAll('\\', '/');
const generatedForm = 'features/template-catalog/CreateForm.tsx';
const paint = /^(?:color|background(?:Color|Image)?|border(?:Top|Right|Bottom|Left|(?:Block|Inline)(?:Start|End)?)?(?:Color)?|outline(?:Color)?|(?:text|box)Shadow|(?:fill|stroke|stopColor|caretColor|accentColor|textDecorationColor))$/;
const rawColor = /#[\da-f]{3,8}\b|(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color)\s*\(/i;
const typeWrappers = new Set(['TSAsExpression', 'TSSatisfiesExpression', 'TSNonNullExpression', 'TSTypeAssertion']);

function unwrap(node) {
  while (node && typeWrappers.has(node.type)) node = node.expression;
  return node;
}

function literal(node) {
  const value = unwrap(node);
  return value?.type === 'Literal' && typeof value.value === 'string' ? value.value : undefined;
}

function staticPieces(node) {
  node = unwrap(node);
  if (!node) return [];
  if (node.type === 'Literal' && typeof node.value === 'string') return [node.value];
  if (node.type === 'TemplateLiteral') return [
    node.quasis.map(q => q.value.cooked ?? q.value.raw).join('…'),
    ...node.expressions.flatMap(staticPieces),
  ];
  if (node.type === 'ConditionalExpression') return [...staticPieces(node.consequent), ...staticPieces(node.alternate)];
  if (node.type === 'BinaryExpression' && node.operator === '+') {
    const left = literal(node.left), right = literal(node.right);
    if (left !== undefined && right !== undefined) return [left + right];
    return [...staticPieces(node.left), ...staticPieces(node.right)];
  }
  if (node.type === 'LogicalExpression') return [...staticPieces(node.left), ...staticPieces(node.right)];
  return [];
}

function colorIssue(value) {
  const withoutUrls = value.replace(/url\([^)]*\)/gi, '');
  const unknown = [...withoutUrls.matchAll(/var\(\s*(--[\w-]+)/g)].map(m => m[1]).find(t => !definedTokens.has(t));
  if (unknown) return { messageId: 'unknownToken', data: { token: unknown } };
  const withoutTokenFallbacks = withoutUrls.replace(/var\(\s*--bf-[\w-]+(?:\s*,(?:[^()]|\([^()]*\))*)?\s*\)/g, '');
  return rawColor.test(withoutTokenFallbacks) ? { messageId: 'rawPaint' } : null;
}

export const studioDesignTokens = {
  meta: {
    type: 'problem',
    schema: [],
    messages: {
      unknownToken: 'BFUI201: Use a token declared in shared/design-system/tokens.css; {{token}} is not registered.',
      rawPaint: 'BFUI202: Replace this inline color with a semantic token from shared/design-system/tokens.css (for example var(--bf-color-text), var(--bf-color-surface), or var(--bf-color-border)).',
    },
  },
  create(context) {
    const file = resolve(context.cwd, context.filename).replaceAll('\\', '/');
    if (!file.startsWith(sourceRoot) || file.slice(sourceRoot.length) === generatedForm) return {};
    function checkPaint(node, value) {
      const issue = staticPieces(value).map(colorIssue).find(Boolean);
      if (issue) context.report({ node, ...issue });
    }
    function inspectStyleExpr(expr) {
      expr = unwrap(expr);
      if (!expr) return;
      if (expr.type === 'ObjectExpression') {
        for (const field of expr.properties) {
          if (field.type === 'SpreadElement') {
            inspectStyleExpr(field.argument);
            continue;
          }
          const key = field.key.type === 'Identifier' && !field.computed ? field.key.name : literal(field.key);
          if (key && paint.test(key)) checkPaint(field, field.value);
        }
        return;
      }
      if (expr.type === 'ConditionalExpression') {
        inspectStyleExpr(expr.consequent);
        inspectStyleExpr(expr.alternate);
      } else if (expr.type === 'LogicalExpression') {
        inspectStyleExpr(expr.left);
        inspectStyleExpr(expr.right);
      }
    }
    return {
      JSXOpeningElement(node) {
        for (const a of node.attributes) {
          if (a.type !== 'JSXAttribute' || typeof a.name.name !== 'string') continue;
          if (a.name.name === 'style' && a.value?.type === 'JSXExpressionContainer') {
            inspectStyleExpr(a.value.expression);
          } else if (paint.test(a.name.name)) {
            const value = a.value?.type === 'JSXExpressionContainer' ? a.value.expression : a.value;
            checkPaint(a, value);
          }
        }
      },
    };
  },
};
