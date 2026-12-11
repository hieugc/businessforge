const controls = new Set(['input', 'select', 'textarea']);
const labelable = new Set([...controls, 'button', 'meter', 'output', 'progress']);
const nonText = new Set([...controls, 'option', 'optgroup', 'script', 'style', 'template']);
const renderBoundaries = new Set([
  'ArrowFunctionExpression', 'FunctionDeclaration', 'FunctionExpression', 'JSXAttribute', 'JSXSpreadAttribute',
]);

function tag(node) {
  return node.name.type === 'JSXIdentifier' ? node.name.name : null;
}

function attribute(node, name) {
  return node.attributes.find(attr => attr.type === 'JSXAttribute' && attr.name.name === name);
}

function value(attr) {
  return attr?.value?.type === 'JSXExpressionContainer' ? attr.value.expression : attr?.value;
}

function string(node) {
  return node?.type === 'Literal' && typeof node.value === 'string' ? node.value.trim() : '';
}

function inputType(node) {
  return tag(node) === 'input' ? string(value(attribute(node, 'type'))).toLowerCase() : '';
}

function hasText(node) {
  switch (node?.type) {
    case 'JSXText': return Boolean(node.value.trim());
    case 'Literal': return Boolean(string(node)) || typeof node.value === 'number';
    case 'JSXExpressionContainer': return hasText(node.expression);
    case 'JSXFragment': return node.children.some(hasText);
    case 'JSXElement': return !isHidden(node.openingElement) &&
      !labelable.has(tag(node.openingElement)) && hasElementText(node.openingElement);
    case 'ConditionalExpression': return hasText(node.consequent) || hasText(node.alternate);
    case 'LogicalExpression': return hasText(node.right) || (node.operator !== '&&' && hasText(node.left));
    case 'TemplateLiteral': return node.quasis.some(part => part.value.cooked?.trim()) || node.expressions.some(hasText);
    case 'Identifier': return node.name !== 'undefined';
    case 'CallExpression':
    case 'MemberExpression': return true;
    default: return false;
  }
}

function isHidden(node) {
  const hidden = attribute(node, 'hidden');
  const hiddenValue = value(hidden);
  const ariaHidden = value(attribute(node, 'aria-hidden'));
  return (hidden && (!hiddenValue || hiddenValue.value === true || typeof hiddenValue.value === 'string')) ||
    ariaHidden?.value === true || ariaHidden?.value === 'true';
}

function hasElementText(node) {
  const name = tag(node);
  if (hasText(value(attribute(node, 'aria-label')))) return true;
  if (name === 'img') return hasText(value(attribute(node, 'alt')));
  return !nonText.has(name) && node.parent.children.some(hasText);
}

function renderRoot(node) {
  let root = node.parent;
  for (let parent = root.parent; parent && !renderBoundaries.has(parent.type); parent = parent.parent) {
    if (parent.type === 'JSXElement' || parent.type === 'JSXFragment') root = parent;
  }
  return root;
}

function branches(node, root) {
  const path = new Map();
  for (let child = node; child !== root && child.parent; child = child.parent) {
    const parent = child.parent;
    if ((parent.type === 'ConditionalExpression' && parent.test !== child) || parent.type === 'LogicalExpression') {
      path.set(parent, child);
    }
  }
  return path;
}

function rendersWith(target, controlBranches, root) {
  for (const [expression, branch] of branches(target, root)) {
    if (controlBranches.get(expression) !== branch) return false;
  }
  return true;
}

function firstLabelable(nodes) {
  for (const node of nodes) {
    if (node.type === 'JSXElement' && labelable.has(tag(node.openingElement)) &&
        inputType(node.openingElement) !== 'hidden') return node.openingElement;
    if (node.type === 'JSXElement' || node.type === 'JSXFragment') {
      const match = firstLabelable(node.children);
      if (match) return match;
    }
  }
  return null;
}

export const studioControlLabel = {
  meta: {
    type: 'problem',
    schema: [],
    messages: {
      name: 'BFUI102: Give this <{{tag}}> a visible label or an accessible name. A placeholder is not a label. Use alt for an image input.',
      idref: 'BFUI102: aria-labelledby must point to a named element rendered with this control.',
    },
  },
  create(context) {
    const trees = new Map();
    function binding(identifier) {
      for (let scope = context.sourceCode.getScope(identifier); scope; scope = scope.upper) {
        const variable = scope.set.get(identifier.name);
        if (variable) return variable;
      }
      return null;
    }

    function callsReactUseId(node) {
      if (node?.type !== 'CallExpression') return false;
      const callee = node.callee;
      const direct = callee.type === 'Identifier';
      const object = direct ? callee : callee.object;
      if (object?.type !== 'Identifier') return false;
      const definition = binding(object)?.defs[0];
      if (definition?.type !== 'ImportBinding' || definition.parent.source.value !== 'react') return false;
      return direct ? definition.node.imported?.name === 'useId' :
        callee.type === 'MemberExpression' && !callee.computed && callee.property.name === 'useId' &&
        ['ImportDefaultSpecifier', 'ImportNamespaceSpecifier'].includes(definition.node.type);
    }

    function idValue(attr, wrapped = false) {
      const expression = value(attr);
      if (expression?.type === 'Literal') return expression.value;
      if (expression?.type !== 'Identifier') return null;
      const variable = binding(expression);
      const definition = variable?.defs[0];
      // A wrapping label can share the field's explicit ID prop, as FormField does.
      if (wrapped && definition?.type === 'Parameter') return variable;
      if (definition?.type !== 'Variable' || definition.parent.kind !== 'const') return null;
      const initializer = definition.node.init;
      if (initializer?.type === 'Literal') return initializer.value;
      return callsReactUseId(initializer) ? variable : null;
    }

    function idKey(attr, wrapped) {
      const id = idValue(attr, wrapped);
      if (typeof id === 'string') return id && !/\s/.test(id) ? id : null;
      return id && typeof id === 'object' ? id : null;
    }

    function hasLabel(control, tree, controlBranches, root) {
      return tree.labels.some(label => {
        if (!rendersWith(label, controlBranches, root)) return false;
        const target = attribute(label, 'htmlFor');
        const wrapsControl = firstLabelable(label.parent.children) === control;
        if (!target) return wrapsControl;
        const id = idKey(attribute(control, 'id'), wrapsControl);
        return id !== null && idKey(target, wrapsControl) === id;
      });
    }

    function check(control, tree, root) {
      const type = inputType(control);
      if (type === 'hidden' || isHidden(control)) return;

      const ref = attribute(control, 'aria-labelledby');
      const reference = idValue(ref);
      const referenceIds = typeof reference === 'string' ? reference.split(/\s+/).filter(Boolean)
        : reference && typeof reference === 'object' ? [reference] : [];
      const controlBranches = branches(control, root);
      if (referenceIds.some(id => tree.targets.get(id)?.some(node =>
        node !== control && rendersWith(node, controlBranches, root)))) return;
      if (referenceIds.length) {
        context.report({ node: ref, messageId: 'idref' });
        return;
      }

      if (hasText(value(attribute(control, 'aria-label'))) ||
          hasLabel(control, tree, controlBranches, root) ||
          type === 'submit' || type === 'reset' ||
          (type === 'button' && hasText(value(attribute(control, 'value')))) ||
          (type === 'image' && hasText(value(attribute(control, 'alt'))))) return;
      context.report({ node: control, messageId: 'name', data: { tag: tag(control) } });
    }

    return {
      JSXOpeningElement(node) {
        const name = tag(node);
        const isControl = controls.has(name);
        const namedLabel = name === 'label' && !isHidden(node) && hasElementText(node);
        const id = idKey(attribute(node, 'id'));
        const isTarget = id !== null && name && /^[a-z]/.test(name) && hasElementText(node);
        if (!isControl && !namedLabel && !isTarget) return;
        const root = renderRoot(node);
        if (!trees.has(root)) trees.set(root, { controls: [], labels: [], targets: new Map() });
        const tree = trees.get(root);
        if (isControl) tree.controls.push(node);
        if (namedLabel) tree.labels.push(node);
        if (isTarget) {
          if (!tree.targets.has(id)) tree.targets.set(id, []);
          tree.targets.get(id).push(node);
        }
      },
      'Program:exit'() {
        for (const [root, tree] of trees) {
          for (const control of tree.controls) check(control, tree, root);
        }
      },
    };
  },
};
