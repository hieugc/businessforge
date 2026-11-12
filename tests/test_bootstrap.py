import importlib.util
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def load_module(file, name):
    spec = importlib.util.spec_from_file_location(name, ROOT / 'scripts' / file)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


model = load_module('modelctl.py', 'modelctl')
taskctl = load_module('taskctl.py', 'taskctl')


class ModelEditorTests(unittest.TestCase):
    def test_add_entity_creates_required_uuid_id(self):
        data = {'entities': [], 'types': []}
        model.add_entity(data, 'Customer')
        self.assertEqual(data['entities'][0]['fields'], [{'name': 'Id', 'type': 'uuid', 'required': True}])

    def test_duplicate_entity_fails(self):
        data = {'entities': [], 'types': []}
        model.add_entity(data, 'Customer')
        with self.assertRaisesRegex(ValueError, 'already exists'):
            model.add_entity(data, 'Customer')

    def test_field_custom_type_and_duplicate(self):
        data = {'entities': [], 'types': []}
        model.add_entity(data, 'Customer')
        model.add_enum(data, 'CustomerStatus', ['New', 'Active'], 'enum')
        model.add_field(data, 'Customer', 'Status', 'CustomerStatus', True)
        self.assertEqual(data['entities'][0]['fields'][1]['type'], 'CustomerStatus')
        with self.assertRaisesRegex(ValueError, 'already exists'):
            model.add_field(data, 'Customer', 'Status', 'string', False)

    def test_record_struct_value_type(self):
        data = {'entities': [], 'types': []}
        model.add_value_type(data, 'CustomerCode', 'string')
        self.assertEqual(data['types'][0]['kind'], 'recordStruct')

    def test_unsafe_model_identifier_fails(self):
        data = {'entities': [], 'types': []}
        with self.assertRaises(ValueError):
            model.add_entity(data, '../etc/passwd')

    def test_undefined_type_fails(self):
        data = {'entities': [], 'types': []}
        model.add_entity(data, 'Lead')
        with self.assertRaisesRegex(ValueError, 'Unknown field type'):
            model.add_field(data, 'Lead', 'Unknown', 'UnmappedStatus', True)


class TaskRegistryTests(unittest.TestCase):
    def test_has_all_roadmap_tasks(self):
        data = taskctl.load()
        self.assertEqual(len([x for x in data['tasks'] if x['phase'] != 'BOOT']), 68)
        self.assertEqual(len([x for x in data['tasks'] if x['phase'] == 'BOOT']), 9)
        ids = [x['id'] for x in data['tasks']]
        self.assertEqual(len(ids), len(set(ids)))

    def test_blocks_completion_without_dependencies(self):
        data = taskctl.load()
        with self.assertRaisesRegex(ValueError, 'Dependencies not DONE'):
            taskctl.set_status(data, 'D-03', 'DONE')

    def test_accepts_in_progress(self):
        data = taskctl.load()
        taskctl.set_status(data, 'D-03', 'IN_PROGRESS')
        self.assertEqual(taskctl.find_task(data, 'D-03')['status'], 'IN_PROGRESS')


class ProjectSchemaTests(unittest.TestCase):
    def test_project_manifests_are_distinct_and_have_entities(self):
        projects = list((ROOT/'business'/'projects').glob('*.json'))
        self.assertGreaterEqual(len(projects), 3)
        slugs = set()
        for path in projects:
            data = json.loads(path.read_text())
            self.assertEqual(data['schemaVersion'], '1.0')
            self.assertNotIn(data['project'], slugs)
            slugs.add(data['project'])
            self.assertTrue(data['entities'])

    def test_msbuild_generator_outputs_both_languages(self):
        msbuild = (ROOT / 'BusinessForge.Build.proj').read_text()
        self.assertIn('Target Name="GenerateModels"', msbuild)
        self.assertIn('BusinessForge.GeneratedModels/Generated', msbuild)
        self.assertIn('studio/src/generated', msbuild)
        cs = (ROOT/'tools'/'BusinessForge.ModelGen'/'Program.cs').read_text()
        self.assertIn('WriteIfChanged', cs)
        self.assertIn('CsFieldType', cs)
        self.assertIn('TsFieldType', cs)


if __name__ == '__main__':
    unittest.main()
