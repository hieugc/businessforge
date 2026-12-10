import assert from 'node:assert/strict';
import test from 'node:test';
import { applyModelEdit } from '../../src/features/entity-designer/model-draft.ts';
import {
  toggleDesignerGrant,
  upsertDesignerFeature,
  upsertDesignerRule,
} from '../../src/features/business-definition/business-forms-draft.ts';

test('BF-FACTORY-BUSINESS-FORMS-01: Editor builds Book entity, relationship, query/create, rule, and grants immutably', () => {
  const base = {
    schemaVersion: '1.0',
    project: 'library',
    entities: [{ name: 'Author', fields: [{ id: 'author-id', name: 'Id', type: 'uuid', required: true }] }],
    relationships: [],
    features: [],
    rules: [],
    roles: [{ id: 'Viewer', parents: [] }, { id: 'Editor', parents: ['Viewer'] }],
    grants: [],
  };

  let nextId = 0;
  const alloc = () => `id-${++nextId}`;
  const addBook = applyModelEdit(base, { kind: 'addEntity', name: 'Book' }, alloc);
  assert.equal(addBook.ok, true);
  const addTitle = applyModelEdit(addBook.value, { kind: 'addField', entity: 'Book', name: 'Title', type: 'string', required: true }, alloc);
  assert.equal(addTitle.ok, true);
  const addAuthorId = applyModelEdit(addTitle.value, { kind: 'addField', entity: 'Book', name: 'AuthorId', type: 'uuid', required: true }, alloc);
  assert.equal(addAuthorId.ok, true);
  const addRel = applyModelEdit(addAuthorId.value, {
    kind: 'addRelationship',
    relationship: {
      name: 'Books', from: 'Author', to: 'Book',
      cardinality: 'oneToMany', foreignKey: 'AuthorId', inverseName: 'Author', onDelete: 'restrict',
    },
  }, alloc);
  assert.equal(addRel.ok, true);

  const withList = upsertDesignerFeature(addRel.value, {
    id: 'LIB.BOOKS.LIST', name: 'ListBooks', entityId: 'Book',
    kind: 'query', method: 'GET', path: '/api/books', operationId: 'lib_books_list',
  });
  assert.equal(withList.ok, true);

  const withCreate = upsertDesignerFeature(withList.value, {
    id: 'LIB.BOOKS.CREATE', name: 'CreateBook', entityId: 'Book',
    kind: 'crud', method: 'POST', path: '/api/books', operationId: 'lib_books_create',
  });
  assert.equal(withCreate.ok, true);

  const withRule = upsertDesignerRule(withCreate.value, {
    id: 'BOOK_TITLE_REQ', entityId: 'Book', fieldId: 'Title',
    kind: 'required', errorCode: 'TITLE_REQUIRED', message: 'Title is required',
  });
  assert.equal(withRule.ok, true);

  const withViewerGrant = toggleDesignerGrant(withRule.value, {
    roleId: 'Viewer', featureId: 'LIB.BOOKS.LIST', action: 'List', scopeKind: 'workspace',
  });
  assert.equal(withViewerGrant.ok, true);
  const withEditorGrant = toggleDesignerGrant(withViewerGrant.value, {
    roleId: 'Editor', featureId: 'LIB.BOOKS.CREATE', action: 'Create', scopeKind: 'workspace',
  });
  assert.equal(withEditorGrant.ok, true);

  assert.equal(withEditorGrant.value.entities.length, 2);
  assert.equal(withEditorGrant.value.relationships.length, 1);
  assert.equal(withEditorGrant.value.features.length, 2);
  assert.equal(withEditorGrant.value.rules.length, 1);
  assert.equal(withEditorGrant.value.grants.length, 2);
  assert.equal(base.entities.length, 1, 'Base manifest must remain immutable');
});
