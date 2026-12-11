import { resolve } from 'node:path';
import { fixupPluginRules } from '@eslint/compat';
import tsPlugin from '@typescript-eslint/eslint-plugin';
import tsParser from '@typescript-eslint/parser';
import jsxA11y from 'eslint-plugin-jsx-a11y';
import reactHooks from 'eslint-plugin-react-hooks';
import { studioBoundaries } from './studio-boundaries.mjs';
import { studioControlLabel } from './studio-control-label.mjs';
import { studioDesignTokens } from './studio-design-tokens.mjs';
import { studioUiReuse } from './studio-ui-reuse.mjs';

const studioDir = resolve(import.meta.dirname, '../../src/BusinessForge.Studio');

export default [
  {
    ignores: [
      '**/node_modules/**',
      '**/dist/**',
      'src/BusinessForge.Studio/src/features/template-catalog/CreateForm.tsx',
      'src/BusinessForge.Studio/src/features/template-catalog/generated/api-client.ts',
      'src/BusinessForge.Studio/src/features/template-catalog/generated/creates.ts',
      'src/BusinessForge.Studio/src/features/template-catalog/generated/queries.ts',
    ],
  },
  {
    files: [
      'src/BusinessForge.Studio/src/**/*.ts',
      'src/BusinessForge.Studio/src/**/*.tsx',
      'src/BusinessForge.Studio/vite.config.ts',
    ],
    linterOptions: { noInlineConfig: true },
    languageOptions: {
      parser: tsParser,
      parserOptions: {
        ecmaFeatures: { jsx: true },
        projectService: true,
        tsconfigRootDir: studioDir,
      },
    },
    plugins: {
      '@typescript-eslint': tsPlugin,
      'jsx-a11y': fixupPluginRules(jsxA11y),
      'react-hooks': reactHooks,
      businessforge: {
        rules: {
          'studio-boundaries': studioBoundaries,
          'studio-control-label': studioControlLabel,
          'studio-ui-reuse': studioUiReuse,
          'studio-design-tokens': studioDesignTokens,
        },
      },
    },
    rules: {
      // Group A — React & correctness (8)
      'no-debugger': 'error',
      'no-dupe-else-if': 'error',
      'no-constant-binary-expression': 'error',
      'no-unsafe-finally': 'error',
      'no-unreachable': 'error',
      'no-fallthrough': 'error',
      'react-hooks/rules-of-hooks': 'error',
      'react-hooks/exhaustive-deps': 'error',
      // Group B — TypeScript type-aware (5)
      '@typescript-eslint/no-unused-vars': ['error', { argsIgnorePattern: '^_', varsIgnorePattern: '^_' }],
      '@typescript-eslint/no-explicit-any': 'error',
      '@typescript-eslint/consistent-type-imports': 'error',
      '@typescript-eslint/no-floating-promises': 'error',
      '@typescript-eslint/no-misused-promises': ['error', { checksVoidReturn: { attributes: false } }],
      // Group C — Accessibility (8)
      'jsx-a11y/alt-text': 'error',
      'jsx-a11y/aria-props': 'error',
      'jsx-a11y/aria-unsupported-elements': 'error',
      'jsx-a11y/click-events-have-key-events': 'error',
      'jsx-a11y/interactive-supports-focus': 'error',
      'jsx-a11y/label-has-associated-control': ['error', { assert: 'either' }],
      'jsx-a11y/control-has-associated-label': ['error', { ignoreElements: ['audio', 'canvas', 'embed', 'input', 'textarea', 'select', 'tr', 'video'] }],
      'jsx-a11y/no-static-element-interactions': 'error',
      // Group D — BusinessForge custom rules
      'businessforge/studio-boundaries': 'error',
      'businessforge/studio-control-label': 'error',
      'businessforge/studio-ui-reuse': 'error',
      'businessforge/studio-design-tokens': 'error',
    },
  },
];
