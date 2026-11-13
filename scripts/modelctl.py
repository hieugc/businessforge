#!/usr/bin/env python3
"""Edit project manifests without an LLM. Use MSBuild afterwards to regenerate models."""
import argparse
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCHEMA_DIR = ROOT / 'business' / 'projects'
PRIMITIVES = {'uuid', 'string', 'short', 'int', 'long', 'byte', 'float', 'double', 'decimal', 'bool', 'date', 'time', 'datetime', 'binary'}


def identifier(name):
    if not re.fullmatch(r'[A-Za-z_][A-Za-z_0-9]*', name):
        raise ValueError(f'Invalid identifier: {name}')
    return name


def load(project):
    identifier(project)
    path = SCHEMA_DIR / f'{project}.json'
    if not path.exists():
        raise ValueError(f'Project {project} not found; run init-project')
    return path, json.loads(path.read_text())


def save(path, manifest):
    path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + '\n')


def add_entity(manifest, name):
    identifier(name)
    if any(e['name'] == name for e in manifest['entities']):
        raise ValueError(f'Entity already exists: {name}')
    manifest['entities'].append({'name': name, 'fields': [{'name': 'Id', 'type': 'uuid', 'required': True}]})


def add_field(manifest, entity, name, field_type, required, *, unique=False, precision=None, scale=None):
    identifier(entity)
    identifier(name)
    item = next((x for x in manifest['entities'] if x['name'] == entity), None)
    if item is None:
        raise ValueError(f'Entity not found: {entity}')
    custom_types = {t['name'] for t in manifest.get('types', [])}
    if field_type not in PRIMITIVES and field_type not in custom_types:
        raise ValueError(f'Unknown field type: {field_type}')
    if any(x['name'] == name for x in item['fields']):
        raise ValueError(f'Field already exists: {entity}.{name}')
    if precision is not None or scale is not None:
        if field_type != 'decimal':
            raise ValueError('Precision and scale are only valid for decimal fields')
        if precision is None or scale is None or not 1 <= precision <= 38 or not 0 <= scale <= precision:
            raise ValueError('Decimal precision must be 1..38 and scale must be 0..precision')
    field = {'name': name, 'type': field_type, 'required': required}
    if unique:
        field['unique'] = True
    if precision is not None:
        field['precision'] = precision
        field['scale'] = scale
    item['fields'].append(field)


def add_relationship(manifest, name, from_entity, to_entity, cardinality, *,
                     foreign_key=None, inverse_name=None, join_table=None, on_delete='restrict'):
    identifier(name)
    identifier(from_entity)
    identifier(to_entity)
    allowed = {'oneToOne', 'oneToMany', 'manyToOne', 'manyToMany'}
    if cardinality not in allowed:
        raise ValueError(f'Unsupported relationship cardinality: {cardinality}')
    entities = {entity['name']: entity for entity in manifest.get('entities', [])}
    if from_entity not in entities:
        raise ValueError(f'Source entity not found: {from_entity}')
    if to_entity not in entities:
        raise ValueError(f'Target entity not found: {to_entity}')
    if cardinality == 'manyToMany':
        if not join_table or not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*', join_table):
            raise ValueError('manyToMany requires a valid join_table')
        if foreign_key:
            raise ValueError('manyToMany does not use a foreign_key')
    elif not foreign_key:
        raise ValueError(f'{cardinality} requires a foreign_key')
    else:
        identifier(foreign_key)
    if inverse_name:
        identifier(inverse_name)
    if on_delete not in {'restrict', 'cascade', 'setNull', 'noAction'}:
        raise ValueError(f'Unsupported on_delete rule: {on_delete}')
    relationships = manifest.setdefault('relationships', [])
    if any(item['from'] == from_entity and item['name'] == name for item in relationships):
        raise ValueError(f'Relationship already exists: {from_entity}.{name}')
    if any(item.get('joinTable') == join_table for item in relationships if join_table):
        raise ValueError(f'Join table already exists: {join_table}')
    if any(field['name'] == name for field in entities[from_entity]['fields']):
        raise ValueError(f'Navigation name collides with field: {from_entity}.{name}')
    if inverse_name and any(field['name'] == inverse_name for field in entities[to_entity]['fields']):
        raise ValueError(f'Inverse navigation name collides with field: {to_entity}.{inverse_name}')

    relationship = {
        'name': name, 'from': from_entity, 'to': to_entity,
        'cardinality': cardinality
    }
    if foreign_key:
        relationship['foreignKey'] = foreign_key
    if inverse_name:
        relationship['inverseName'] = inverse_name
    if join_table:
        relationship['joinTable'] = join_table
    if on_delete and cardinality != 'manyToMany':
        relationship['onDelete'] = on_delete
    relationships.append(relationship)


def add_enum(manifest, name, values, kind):
    identifier(name)
    if any(t['name'] == name for t in manifest.get('types', [])):
        raise ValueError('Type already exists: ' + name)
    if not values or len(values) != len(set(values)):
        raise ValueError('Values must be non-empty and unique')
    for value in values:
        identifier(value)
    manifest.setdefault('types', []).append({'name': name, 'kind': kind, 'values': values})


def add_value_type(manifest, name, base_type):
    identifier(name)
    if base_type not in {'uuid', 'string', 'int'}:
        raise ValueError('Value type base must be uuid, string, or int')
    if any(t['name'] == name for t in manifest.get('types', [])):
        raise ValueError('Type already exists: ' + name)
    manifest.setdefault('types', []).append({'name': name, 'kind': 'recordStruct', 'baseType': base_type})


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest='command', required=True)
    init = sub.add_parser('init-project'); init.add_argument('project')
    ent = sub.add_parser('add-entity'); ent.add_argument('project'); ent.add_argument('name')
    field = sub.add_parser('add-field'); field.add_argument('project'); field.add_argument('entity'); field.add_argument('name'); field.add_argument('type'); field.add_argument('--required', action='store_true'); field.add_argument('--unique', action='store_true'); field.add_argument('--precision', type=int); field.add_argument('--scale', type=int)
    rel = sub.add_parser('add-relationship'); rel.add_argument('project'); rel.add_argument('name'); rel.add_argument('from_entity'); rel.add_argument('to_entity'); rel.add_argument('cardinality', choices=['oneToOne','oneToMany','manyToOne','manyToMany']); rel.add_argument('--foreign-key'); rel.add_argument('--inverse-name'); rel.add_argument('--join-table'); rel.add_argument('--on-delete', choices=['restrict','cascade','setNull','noAction'], default='restrict')
    enum = sub.add_parser('add-enum'); enum.add_argument('project'); enum.add_argument('name'); enum.add_argument('values', nargs='+'); enum.add_argument('--kind', choices=['enum','constants'], default='enum')
    value_type = sub.add_parser('add-value-type'); value_type.add_argument('project'); value_type.add_argument('name'); value_type.add_argument('base_type', choices=['uuid', 'string', 'int'])
    view = sub.add_parser('show'); view.add_argument('project')
    args = parser.parse_args()
    if args.command == 'init-project':
        identifier(args.project); SCHEMA_DIR.mkdir(parents=True, exist_ok=True)
        path = SCHEMA_DIR / f'{args.project}.json'
        if path.exists(): raise ValueError(f'Project already exists: {args.project}')
        save(path, {'schemaVersion': '1.0', 'project': args.project, 'types': [], 'entities': []})
    else:
        path, data = load(args.project)
        if args.command == 'add-entity': add_entity(data, args.name)
        elif args.command == 'add-field': add_field(data, args.entity, args.name, args.type, args.required, unique=args.unique, precision=args.precision, scale=args.scale)
        elif args.command == 'add-relationship': add_relationship(data, args.name, args.from_entity, args.to_entity, args.cardinality, foreign_key=args.foreign_key, inverse_name=args.inverse_name, join_table=args.join_table, on_delete=args.on_delete)
        elif args.command == 'add-enum': add_enum(data, args.name, args.values, args.kind)
        elif args.command == 'add-value-type': add_value_type(data, args.name, args.base_type)
        elif args.command == 'show': print(json.dumps(data, indent=2, ensure_ascii=False)); return
        save(path, data)
    print('Updated:', path)


if __name__ == '__main__':
    try:
        main()
    except ValueError as error:
        raise SystemExit(str(error))
