import assert from 'node:assert/strict';
import { test } from 'node:test';
import { Linter } from 'eslint';
import parser from '@typescript-eslint/parser';
import { studioBoundaries } from './studio-boundaries.mjs';

const config = [{
  files: ['**/*.ts'],
  languageOptions: { parser },
  plugins: { businessforge: { rules: { 'studio-boundaries': studioBoundaries } } },
  rules: { 'businessforge/studio-boundaries': 'error' },
}];

const examples = [
  ['app composes features', 'app/sample.ts', 'import "../features/generation/generation-explorer";', []],
  ['approved cross-feature direction', 'features/business-definition/sample.ts', 'import "../entity-designer/model-draft";', []],
  ['same feature', 'features/generation/sample.ts', 'export * from "./generation-explorer";', []],
  ['shared can use other shared modules', 'shared/ui/sample.ts', 'import "../contracts/studio-authoring";', []],
  ['presenter is allowed to use UI primitives', 'features/entity-designer/sample.ts', 'import "../../shared/ui/StatusMessage";', []],
  ['shared cannot re-export a feature', 'shared/ui/sample.ts', 'export * from "../../features/generation/generation-explorer";', ['shared']],
  ['reverse type import', 'features/entity-designer/sample.ts', 'import type { A } from "../business-definition/sample";', ['edge']],
  ['related but unapproved feature', 'features/generation/sample.ts', 'import "../graph/GraphViews";', ['edge']],
  ['feature cannot import app', 'features/generation/sample.ts', 'export { App } from "../../app/App";', ['app']],
  ['relative path traversal is normalized', 'shared/ui/sample.ts', 'import "../../features/../app/App";', ['shared']],
  ['dynamic literal', 'shared/ui/sample.ts', 'void import("../../app/App");', ['shared']],
  ['computed dynamic path', 'shared/ui/sample.ts', 'void import(moduleName);', ['dynamic']],
  ['inline import type', 'shared/ui/sample.ts', 'type A = import("../../app/App").A;', ['shared']],
  ['TypeScript require declaration', 'shared/ui/sample.ts', 'import A = require("../../app/App");', ['shared']],
  ['CommonJS require', 'shared/ui/sample.ts', 'const A = require("../../app/App");', ['shared']],
  ['entity presenter cannot import the grouped API', 'features/entity-designer/sample.ts', 'import "../../shared/api/session-api.ts";', ['transport']],
  ['shared UI cannot import the grouped API', 'shared/ui/sample.ts', 'import "../api/session-api";', ['transport']],
  ['shared UI can import tokens', 'shared/ui/sample.ts', 'import "../styles/tokens.css";', []],
  ['feature gateway can use shared transport', 'features/business-definition/sample.ts', 'import "../../shared/api/session-api";', []],
  ['presenter cannot import API', 'features/entity-designer/sample.ts', 'import "../../shared/session-api.ts";', ['transport']],
];

for (const [name, file, source, violations] of examples) {
  test(name, () => {
    const actual = new Linter().verify(source, config, { filename: 'src/BusinessForge.Studio/src/' + file });
    assert.deepEqual(actual.map((entry) => entry.messageId ?? entry.message), violations);
  });
}
