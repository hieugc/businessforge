import tsParser from '@typescript-eslint/parser';
import reactHooks from 'eslint-plugin-react-hooks';
import { studioBoundaries } from './studio-boundaries.mjs';

export default [
  { ignores: ['**/node_modules/**', '**/dist/**', '**/generated/**'] },
  {
    files: ['src/BusinessForge.Studio/**/*.ts', 'src/BusinessForge.Studio/**/*.tsx'],
    languageOptions: { parser: tsParser, parserOptions: { ecmaFeatures: { jsx: true } } },
    plugins: { 'react-hooks': reactHooks, businessforge: { rules: { 'studio-boundaries': studioBoundaries } } },
    rules: {
      'no-debugger': 'error',
      'no-dupe-else-if': 'error',
      'no-constant-binary-expression': 'error',
      'no-unsafe-finally': 'error',
      'no-unreachable': 'error',
      'react-hooks/rules-of-hooks': 'error',
      'businessforge/studio-boundaries': 'error',
    },
  },
];
