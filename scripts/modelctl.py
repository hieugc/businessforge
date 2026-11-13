#!/usr/bin/env python3
"""Edit project manifests without an LLM. Use MSBuild afterwards to regenerate models."""
import argparse
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCHEMA_DIR = ROOT / 'business' / 'projects'
PRIMITIVES = {'uuid', 'string', 'int', 'long', 'decimal', 'bool', 'date', 'datetime'}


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


def add_field(manifest, entity, name, field_type, required):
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
    item['fields'].append({'name': name, 'type': field_type, 'required': required})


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
    field = sub.add_parser('add-field'); field.add_argument('project'); field.add_argument('entity'); field.add_argument('name'); field.add_argument('type'); field.add_argument('--required', action='store_true')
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
        elif args.command == 'add-field': add_field(data, args.entity, args.name, args.type, args.required)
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
