import importlib.util
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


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


class RelationshipModelEditorTests(unittest.TestCase):
    def test_add_relationship_creates_one_to_many_contract(self):
        data = {'entities': [
            {'name': 'Customer', 'fields': [{'name': 'Id', 'type': 'uuid', 'required': True}]},
            {'name': 'Order', 'fields': [
                {'name': 'Id', 'type': 'uuid', 'required': True},
                {'name': 'CustomerId', 'type': 'uuid', 'required': True}
            ]}
        ], 'types': []}
        model.add_relationship(
            data, 'Orders', 'Customer', 'Order', 'oneToMany',
            foreign_key='CustomerId', inverse_name='Customer', on_delete='restrict')
        self.assertEqual(data['relationships'][0]['from'], 'Customer')
        self.assertEqual(data['relationships'][0]['to'], 'Order')
        self.assertEqual(data['relationships'][0]['foreignKey'], 'CustomerId')

    def test_add_relationship_rejects_unknown_entity(self):
        data = {'entities': [], 'types': []}
        with self.assertRaisesRegex(ValueError, 'not found'):
            model.add_relationship(data, 'Orders', 'Customer', 'Order', 'oneToMany',
                                   foreign_key='CustomerId')

    def test_add_field_accepts_extended_primitive_and_decimal_metadata(self):
        data = {'entities': [], 'types': []}
        model.add_entity(data, 'Invoice')
        model.add_field(data, 'Invoice', 'Amount', 'decimal', True,
                        precision=18, scale=2, unique=True)
        model.add_field(data, 'Invoice', 'Elapsed', 'time', False)
        self.assertEqual(data['entities'][0]['fields'][1]['precision'], 18)
        self.assertEqual(data['entities'][0]['fields'][1]['scale'], 2)
        self.assertTrue(data['entities'][0]['fields'][1]['unique'])
        self.assertEqual(data['entities'][0]['fields'][2]['type'], 'time')



class BuildConfigurationTests(unittest.TestCase):
    def test_full_build_and_api_smoke_use_release(self):
        build = (ROOT / 'BusinessForge.Build.proj').read_text()
        verify = (ROOT / 'scripts' / 'verify.sh').read_text()
        api_smoke = (ROOT / 'tests' / 'E2E' / 'api_smoke.py').read_text()

        self.assertIn('Release</Configuration>', build)
        self.assertNotIn('Debug</Configuration>', build)
        self.assertIn('-p:Configuration=Release', verify)
        self.assertIn('"--configuration", "Release"', api_smoke)


class TaskRegistryTests(unittest.TestCase):
    def test_has_all_roadmap_tasks(self):
        data = taskctl.load()
        phase_counts = {phase['id']: phase['count'] for phase in data['phases']}
        actual_counts = {
            phase_id: sum(1 for task in data['tasks'] if task['phase'] == phase_id)
            for phase_id in phase_counts
        }
        self.assertEqual(actual_counts, phase_counts)
        self.assertEqual(sum(phase_counts.values()), len(data['tasks']))
        self.assertEqual(sum(actual_counts.values()), len(data['tasks']))
        self.assertEqual(actual_counts['BOOT'], 9)
        ids = [x['id'] for x in data['tasks']]
        self.assertEqual(len(ids), len(set(ids)))

    @staticmethod
    def dependency_fixture():
        return {'tasks': [
            {'id': 'fixture-base', 'status': 'TODO', 'depends_on': []},
            {'id': 'fixture-child', 'status': 'TODO', 'depends_on': ['fixture-base']},
        ]}

    def test_blocks_completion_without_dependencies(self):
        data = self.dependency_fixture()
        with self.assertRaisesRegex(ValueError, 'Dependencies not DONE: fixture-base'):
            taskctl.set_status(data, 'fixture-child', 'DONE')
        self.assertEqual(taskctl.find_task(data, 'fixture-child')['status'], 'TODO')

    def test_accepts_in_progress(self):
        data = self.dependency_fixture()
        taskctl.set_status(data, 'fixture-child', 'IN_PROGRESS')
        self.assertEqual(taskctl.find_task(data, 'fixture-child')['status'], 'IN_PROGRESS')

    def test_allows_completion_after_dependencies_are_done(self):
        data = self.dependency_fixture()
        taskctl.set_status(data, 'fixture-base', 'DONE')
        taskctl.set_status(data, 'fixture-child', 'DONE')
        self.assertEqual(taskctl.find_task(data, 'fixture-child')['status'], 'DONE')


class ProjectSchemaTests(unittest.TestCase):
    def test_reference_project_manifests_are_distinct_and_have_entities(self):
        projects_dir = ROOT / 'business' / 'projects'
        for slug in ('crm', 'hrm', 'inventory'):
            path = projects_dir / f'{slug}.json'
            self.assertTrue(path.is_file(), f'Missing reference project: {slug}')
            data = json.loads(path.read_text())
            self.assertEqual(data['schemaVersion'], '1.0')
            self.assertEqual(data['project'], slug)
            self.assertTrue(data['entities'], f'{slug} reference project must have entities')

    def test_all_project_manifests_have_valid_entity_arrays(self):
        projects = list((ROOT / 'business' / 'projects').glob('*.json'))
        self.assertGreaterEqual(len(projects), 3)
        slugs = set()
        for path in projects:
            data = json.loads(path.read_text())
            self.assertEqual(data['schemaVersion'], '1.0')
            self.assertEqual(data['project'], path.stem)
            self.assertNotIn(data['project'], slugs)
            slugs.add(data['project'])
            self.assertIsInstance(data.get('entities'), list)

    def test_oss_architecture_decision_is_registered(self):
        data = taskctl.load()
        task = taskctl.find_task(data, 'F-07')
        self.assertIsNotNone(task)
        self.assertEqual(task['status'], 'DONE')
        self.assertTrue((ROOT / 'docs' / '12-oss-first-architecture.md').is_file())

    def test_msbuild_generator_outputs_both_languages(self):
        msbuild = (ROOT / 'BusinessForge.Build.proj').read_text()
        self.assertIn('Target Name="GenerateModels"', msbuild)
        self.assertIn('Target Name="ValidateBusiness"', msbuild)
        self.assertTrue((ROOT / "business" / "schema" / "project-manifest-v1.schema.json").is_file())
        self.assertIn('BusinessForge.GeneratedModels/Generated', msbuild)
        self.assertIn('src/BusinessForge.Studio/src/generated', msbuild)
        entry = (ROOT / 'src' / 'BusinessForge.ModelGen' / 'Program.cs').read_text()
        self.assertIn('ModelGenCommand', entry)
        self.assertNotIn('WriteIfChanged', entry)
        self.assertNotIn('JsonDocument', entry)


class FoundationScaffoldTests(unittest.TestCase):
    def test_solution_contains_all_platform_projects(self):
        import xml.etree.ElementTree as ET

        solution = ET.parse(ROOT / 'BusinessForge.slnx').getroot()
        project_paths = {node.attrib['Path'] for node in solution.iter('Project')}
        expected = {
            'src/BusinessForge.ControlApi/BusinessForge.ControlApi.csproj',
            'src/BusinessForge.Domain/BusinessForge.Domain.csproj',
            'src/BusinessForge.Application/BusinessForge.Application.csproj',
            'src/BusinessForge.Infrastructure/BusinessForge.Infrastructure.csproj',
            'src/BusinessForge.GeneratedModels/BusinessForge.GeneratedModels.csproj',
            'src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj',
        }
        self.assertEqual(project_paths, expected)
        for project in expected:
            self.assertTrue((ROOT / project).is_file(), project)

    def test_react_studio_has_entrypoint_and_build_script(self):
        package = json.loads((ROOT / 'src' / 'BusinessForge.Studio' / 'package.json').read_text())
        html = (ROOT / 'src' / 'BusinessForge.Studio' / 'index.html').read_text()
        entry = (ROOT / 'src' / 'BusinessForge.Studio' / 'src' / 'app' / 'main.tsx').read_text()

        self.assertIn('build', package['scripts'])
        self.assertIn('tsc --noEmit && vite build', package['scripts']['build'])
        self.assertIn('id="root"', html)
        self.assertIn('/src/app/main.tsx', html)
        self.assertIn('createRoot', entry)

    def test_control_api_exposes_health_and_project_catalog(self):
        project = (ROOT / 'src' / 'BusinessForge.ControlApi' / 'BusinessForge.ControlApi.csproj').read_text()
        program = (ROOT / 'src' / 'BusinessForge.ControlApi' / 'Program.cs').read_text()

        self.assertIn('<TargetFramework>net10.0</TargetFramework>', project)
        self.assertIn("MapControlApiRoutes()", program)


class StatusContractTestRegistration(unittest.TestCase):
    def test_status_representation_smoke_is_part_of_release_verification(self):
        verify = (ROOT / 'scripts' / 'verify.sh').read_text()
        self.assertIn('python3 tests/Contract/status_contract_smoke.py', verify)


class WorkflowContractTestRegistration(unittest.TestCase):
    def test_workflow_contract_smoke_is_part_of_release_verification(self):
        verify = (ROOT / 'scripts' / 'verify.sh').read_text()
        self.assertIn('python3 tests/Contract/workflow_contract_smoke.py', verify)


class ValidationContractTestRegistration(unittest.TestCase):
    def test_validation_contract_smoke_is_part_of_release_verification(self):
        verify = (ROOT / 'scripts' / 'verify.sh').read_text()
        self.assertIn('python3 tests/Contract/validation_contract_smoke.py', verify)


class PermissionContractTestRegistration(unittest.TestCase):
    def test_permission_contract_smoke_is_part_of_release_verification(self):
        verify = (ROOT / 'scripts' / 'verify.sh').read_text()
        self.assertIn('python3 tests/Contract/permission_contract_smoke.py', verify)


class DependencyPinningTests(unittest.TestCase):
    def test_direct_studio_dependencies_are_exact_and_match_lockfile(self):
        package = json.loads((ROOT / 'src' / 'BusinessForge.Studio' / 'package.json').read_text())
        lock = json.loads((ROOT / 'src' / 'BusinessForge.Studio' / 'package-lock.json').read_text())

        for section in ('dependencies', 'devDependencies'):
            for name, version in package[section].items():
                self.assertRegex(version, r'^\d+\.\d+\.\d+$', name)
                self.assertEqual(lock['packages'][''][section][name], version)
                self.assertEqual(lock['packages'][f'node_modules/{name}']['version'], version)

    def test_bootstrap_uses_clean_install_and_pinned_template(self):
        script = (ROOT / 'scripts' / 'init.sh').read_text()

        self.assertIn('npm --prefix src/BusinessForge.Studio ci', script)
        self.assertNotIn('npm --prefix src/BusinessForge.Studio install', script)
        self.assertIn('Clean.Architecture.Solution.Template@10.8.0 --force', script)
        self.assertNotIn('Clean.Architecture.Solution.Template::', script)

    def test_dotnet_sdk_is_pinned(self):
        config = json.loads((ROOT / 'global.json').read_text())

        self.assertRegex(config['sdk']['version'], r'^10\.0\.4\d\d$')
        lock = (ROOT / 'business' / 'architecture' / 'toolchain.lock').read_text()
        self.assertEqual(lock.split(';')[0], 'dotnet-sdk:' + config['sdk']['version'])
        workflow = (ROOT / '.github' / 'workflows' / 'verify.yml').read_text()
        self.assertEqual(workflow.count('global-json-file: global.json'), 2)
        self.assertEqual(config['sdk']['rollForward'], 'latestPatch')


if __name__ == '__main__':
    unittest.main()


class BusinessIrContractTestRegistration(unittest.TestCase):
    def test_business_ir_contract_smoke_is_part_of_release_verification(self):
        verify = (ROOT / 'scripts' / 'verify.sh').read_text()
        self.assertIn('python3 tests/Contract/business_ir_contract_smoke.py', verify)
