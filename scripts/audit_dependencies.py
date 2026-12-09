#!/usr/bin/env python3
import argparse
import json
import sys
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
POLICY_PATH = ROOT / "config/dependency-policy.json"
NPM_WORKSPACES = ("src/BusinessForge.Studio", "quality/frontend")


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def package_nuget_license(package_id, version, package_folders, legacy_overrides):
    for folder in package_folders:
        nuspecs = list((Path(folder) / package_id.lower() / version.lower()).glob("*.nuspec"))
        if not nuspecs:
            continue
        root = ET.parse(nuspecs[0]).getroot()
        node = root.find(".//{*}license")
        if node is not None and node.attrib.get("type") == "expression":
            return (node.text or "").strip()
        license_url = root.findtext(".//{*}licenseUrl")
        override = legacy_overrides.get(f"{package_id}@{version}")
        if override and license_url == override.get("licenseUrl") and override.get("source"):
            return override.get("license")
        return None
    return None


def direct_dependencies():
    dependencies = {}
    central_file = ROOT / "Directory.Packages.props"
    central = {}
    if central_file.is_file():
        for node in ET.parse(central_file).getroot().findall(".//PackageVersion"):
            name, version = node.attrib["Include"], node.attrib["Version"]
            if name in central:
                raise ValueError(f"Duplicate central NuGet pin: {name}")
            central[name] = version
    for path in [*ROOT.glob("src/**/*.csproj"), *ROOT.glob("tools/**/*.csproj"), *ROOT.glob("tests/**/*.csproj")]:
        root = ET.parse(path).getroot()
        for node in root.findall(".//PackageReference"):
            name = node.attrib.get("Include")
            inline = node.attrib.get("Version") or node.findtext("Version")
            if not name:
                continue
            owned = path.parent.parent == ROOT / "src" or path.parent.parent == ROOT / "tests"
            if central and owned and path.parent.name.startswith("BusinessForge."):
                if inline or node.attrib.get("VersionOverride") or node.findtext("VersionOverride"):
                    raise ValueError(f"BusinessForge project overrides central NuGet pin: {path.name}: {name}")
                version = central.get(name)
                if not version:
                    raise ValueError(f"Missing central NuGet pin: {name}")
            else:
                version = inline
            if version:
                previous = dependencies.setdefault(("nuget", name), version)
                if previous != version:
                    raise ValueError(f"Conflicting direct NuGet versions for {name}: {previous}, {version}")
    for workspace in NPM_WORKSPACES:
        package = read_json(ROOT / workspace / "package.json")
        for scope in ("dependencies", "devDependencies", "optionalDependencies"):
            for name, version in package.get(scope, {}).items():
                previous = dependencies.setdefault(("npm", name), version)
                if previous != version:
                    raise ValueError(f"Conflicting direct npm versions for {name}: {previous}, {version}")
    return dependencies


def resolved_nuget(policy):
    found = {}
    for assets in ROOT.glob("**/obj/project.assets.json"):
        if any(part in {"node_modules", ".git"} for part in assets.parts):
            continue
        data = read_json(assets)
        folders = data.get("packageFolders", {}).keys()
        for key, metadata in data.get("libraries", {}).items():
            if metadata.get("type") != "package":
                continue
            name, version = key.rsplit("/", 1)
            found[(name, version)] = package_nuget_license(name, version, folders, policy.get("legacyNugetLicenseOverrides", {}))
    return found


def resolved_npm():
    found = {}
    for workspace in NPM_WORKSPACES:
        root = ROOT / workspace
        lock = read_json(root / "package-lock.json")
        for package_path, metadata in lock.get("packages", {}).items():
            if not package_path.startswith("node_modules/") or not metadata.get("version"):
                continue
            package_json = root / package_path / "package.json"
            if not package_json.is_file():
                if metadata.get("optional") or metadata.get("os") or metadata.get("cpu"):
                    continue
                raise ValueError(f"Installed lock entry has no metadata: {workspace}/{package_path}")
            manifest = read_json(package_json)
            key = (package_path.rsplit("node_modules/", 1)[-1], metadata["version"])
            license = manifest.get("license")
            previous = found.setdefault(key, license)
            if previous != license:
                raise ValueError(f"Conflicting resolved npm licenses for {key[0]}@{key[1]}")
    return found


def audit(policy, direct, nuget, npm):
    errors = []
    if policy.get("schemaVersion") != 1:
        errors.append("Unsupported dependency policy schema version")
    decisions = {}
    for item in policy.get("decisions", []):
        key = (item.get("ecosystem"), item.get("name"))
        if key in decisions:
            errors.append(f"Duplicate direct dependency decision: {key[0]} {key[1]}")
            continue
        decisions[key] = item
    allowed = set(policy.get("allowedLicenses", []))
    template = policy.get("template", {})
    init_script = (ROOT / "scripts/init.sh").read_text(encoding="utf-8")
    if f"Clean.Architecture.Solution.Template@{template.get('version')}" not in init_script:
        errors.append("Template policy pin does not match scripts/init.sh")
    evidence = policy.get("templateDependencyEvidence", {})
    if evidence.get("templateVersion") != template.get("version"):
        errors.append("Template dependency evidence version does not match template pin")
    for dependency in evidence.get("dependencies", []):
        if not all(dependency.get(field) for field in ("name", "version", "license", "scope", "decision", "rationale")):
            errors.append(f"Incomplete template dependency provenance: {dependency.get('name', '(unnamed)')}")
        if dependency.get("license") not in allowed:
            errors.append(f"Template dependency license is not allowed for evaluation: {dependency.get('name')} license={dependency.get('license')}")
    resolved_by_ecosystem = {
        "nuget": {name.lower(): license for (name, _), license in nuget.items()},
        "npm": {name: license for (name, _), license in npm.items()},
    }
    for key, version in sorted(direct.items()):
        decision = decisions.get(key)
        if not decision:
            errors.append(f"Missing policy decision: {key[0]} {key[1]}")
            continue
        if decision.get("decision") != "approved" or not decision.get("rationale"):
            errors.append(f"Unapproved or rationale-less direct dependency: {key[0]} {key[1]}")
        if decision.get("version") != version:
            errors.append(f"Version not pinned in policy: {key[0]} {key[1]} manifest={version} policy={decision.get('version')}")
        if decision.get("license") not in allowed:
            errors.append(f"Direct dependency license not allowed: {key[0]} {key[1]} license={decision.get('license')}")
        actual_license = resolved_by_ecosystem[key[0]].get(key[1].lower() if key[0] == "nuget" else key[1])
        if actual_license and actual_license != decision.get("license"):
            errors.append(f"Direct dependency license mismatch: {key[0]} {key[1]} policy={decision.get('license')} resolved={actual_license}")
        if not decision.get("scope"):
            errors.append(f"Dependency scope missing: {key[0]} {key[1]}")
    for key in decisions:
        if key not in direct:
            errors.append(f"Stale direct dependency decision: {key[0]} {key[1]}")
    exceptions = policy.get("resolvedLicenseExceptions", {})
    for ecosystem, packages in (("nuget", nuget), ("npm", npm)):
        for (name, version), license in sorted(packages.items()):
            exception_key = f"{ecosystem}:{name}@{version}"
            exception = exceptions.get(exception_key)
            if exception:
                if exception.get("license") != license or not exception.get("rationale") or not exception.get("source", "").startswith("https://"):
                    errors.append(f"Invalid resolved license exception: {exception_key}")
            elif not license or license not in allowed:
                errors.append(f"Unknown or disallowed resolved license: {ecosystem} {name}@{version} license={license}")
    for exception_key in exceptions:
        ecosystem, package = exception_key.split(":", 1)
        name, version = package.rsplit("@", 1)
        packages = nuget if ecosystem == "nuget" else npm if ecosystem == "npm" else {}
        if (name, version) not in packages:
            errors.append(f"Stale resolved license exception: {exception_key}")
    if template.get("license") not in allowed or template.get("decision") != "approved" or not template.get("version") or not template.get("rationale") or not template.get("scope"):
        errors.append("Template decision must pin an approved version, scope, rationale and allowed license")
    return errors


def make_report(policy, direct, nuget, npm):
    decisions = {(item["ecosystem"], item["name"]): item for item in policy.get("decisions", [])}
    direct_rows = []
    for (ecosystem, name), version in sorted(direct.items()):
        decision = decisions.get((ecosystem, name), {})
        direct_rows.append({
            "ecosystem": ecosystem,
            "name": name,
            "version": version,
            "scope": decision.get("scope"),
            "decision": decision.get("decision"),
            "license": decision.get("license"),
            "rationale": decision.get("rationale"),
        })
    resolved_rows = [
        {"ecosystem": ecosystem, "name": name, "version": version, "license": license}
        for ecosystem, packages in (("nuget", nuget), ("npm", npm))
        for (name, version), license in sorted(packages.items())
    ]
    return {
        "policySchemaVersion": policy.get("schemaVersion"),
        "template": policy.get("template"),
        "directDependencies": direct_rows,
        "resolvedDependencies": resolved_rows,
        "resolvedLicenseCounts": dict(sorted(Counter(row["license"] or "UNKNOWN" for row in resolved_rows).items())),
    }


def main():
    parser = argparse.ArgumentParser(description="Audit pinned direct and resolved dependency licenses against policy.")
    parser.add_argument("--report", action="store_true", help="print the audited inventory as JSON")
    args = parser.parse_args()
    try:
        policy = read_json(POLICY_PATH)
        direct = direct_dependencies()
        nuget = resolved_nuget(policy)
        npm = resolved_npm()
        errors = audit(policy, direct, nuget, npm)
    except (OSError, ValueError, ET.ParseError, KeyError) as exc:
        print(f"Dependency audit could not complete: {exc}", file=sys.stderr)
        return 2
    if errors:
        print("Dependency policy audit failed:")
        for error in errors:
            print(f"- {error}")
        return 1
    report = make_report(policy, direct, nuget, npm)
    if args.report:
        print(json.dumps(report, indent=2, sort_keys=True))
    else:
        print(f"Dependency policy audit passed: {len(direct)} direct decisions; {len(nuget)} resolved NuGet and {len(npm)} resolved npm licenses reviewed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
