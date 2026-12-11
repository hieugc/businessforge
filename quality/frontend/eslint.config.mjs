import tsParser from '@typescript-eslint/parser';
import reactHooks from 'eslint-plugin-react-hooks';
import { studioUiReuse } from './studio-ui-reuse.mjs';
import { studioBoundaries } from './studio-boundaries.mjs';

export default [
  { ignores: ['**/node_modules/**', '**/dist/**', '**/generated/**'] },
  {
    files: ['src/BusinessForge.Studio/**/*.ts', 'src/BusinessForge.Studio/**/*.tsx'],
    linterOptions: { noInlineConfig: true },
    languageOptions: { parser: tsParser, parserOptions: { ecmaFeatures: { jsx: true } } },
    plugins: { 'react-hooks': reactHooks, businessforge: { rules: { 'studio-boundaries': studioBoundaries, 'studio-ui-reuse': studioUiReuse } } },
    rules: {
      'no-debugger': 'error',
      'no-dupe-else-if': 'error',
      'no-constant-binary-expression': 'error',
      'no-unsafe-finally': 'error',
      'no-unreachable': 'error',
      'react-hooks/rules-of-hooks': 'error',
      'businessforge/studio-boundaries': 'error',
      'businessforge/studio-ui-reuse': 'error',
    },
  },
];
