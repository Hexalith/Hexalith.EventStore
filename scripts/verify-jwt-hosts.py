#!/usr/bin/env python3
"""Discover .NET receiver projects and check their versioned JWT registrations and startup reports."""

import argparse
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INVENTORY = ROOT / "src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtHosts.json"
BINDING = re.compile(r"\b(?:WebApplication\s*\.\s*Create\w*|ConfigureWebHost(?:Defaults)?|UseKestrel|UseHttpSys|AddJwtBearer|AddEventStoreJwtInventory|"
                     r"AddEventStoreHumanBearer|AddEventStoreWorkloadScheme|AddEventStoreRouteCatalog|AddEventStoreDomainService(?:Security)?|ValidateToken(?:Async)?)\s*\(")
CHECK = re.compile(r"\b(?:AddEventStoreHumanBearer|AddEventStoreJwtInventory|AddEventStoreWorkloadScheme|AddEventStoreRouteCatalog|AddEventStoreDomainService(?:Security)?)\s*\(")
VALIDATOR = re.compile(r"\.\s*ValidateToken(?:Async)?\s*\(|\bnew\s+TokenValidationParameters\b|\.TokenValidationParameters\s*=(?!=)")
# Only these implementations may create validation parameters or invoke a JWT reader directly.
VALIDATORS = {
    "src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtBearerAuthenticationContract.cs": "Remember",
    "src/Hexalith.EventStore.ServiceDefaults/Authentication/ConfigureWorkloadJwtBearerOptions.cs": "JwtBearerAuthenticationContract.Configure",
    "src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadAssertionValidator.cs": "ConfigureWorkloadJwtBearerOptions.IsConfigured",
    "src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtWorkloadAssertionIssuer.ResourceBindings.cs": "JwtBearerAuthenticationContract.CreateResourceValidationParameters",
    "src/Hexalith.EventStore/Authentication/JwtTrustedEffectDelegationVerifier.cs": "JwtBearerAuthenticationContract.CreateResourceValidationParameters",
}
SKIP = {".git", ".vs", "artifacts", "bin", "obj", "references", "node_modules", "_bmad", "_bmad-output", "tests"}


def source(path):
    text = path.read_text(encoding="utf-8-sig")
    return re.sub(r'/\*.*?\*/|//[^\n]*|""".*?"""|"(?:\\.|[^"\\])*"', " ", text, flags=re.S)


def discover(root):
    """Scan all project roots, including executable projects without the Web SDK."""
    hosts, failures = set(), []
    for directory, folders, files in root.walk():
        folders[:] = [name for name in folders if name not in SKIP and not name.startswith(".")]
        for project in sorted(directory / file for file in files if file.endswith(".csproj")):
            xml = ET.parse(project).getroot()
            if any((item.text or "").lower() == "true" for item in xml.iter("IsTestProject")):
                continue
            web = any("Microsoft.NET.Sdk.Web" in node.get("Sdk", node.get("Name", "")) for node in xml.iter())
            executable = any((item.text or "").lower() in {"exe", "winexe"} for item in xml.iter("OutputType"))
            parts = []
            for folder, children, names in directory.walk():
                children[:] = [name for name in children if name not in SKIP and not list((folder / name).glob("*.csproj"))]
                for name in names:
                    if not name.endswith(".cs"):
                        continue
                    file = folder / name
                    code = source(file)
                    parts.append(code)
                    if VALIDATOR.search(code):
                        path = file.relative_to(root).as_posix()
                        if path not in VALIDATORS or VALIDATORS[path] not in code:
                            failures.append(f"{path} contains an unregistered JWT validator")
            code = "\n".join(parts)
            if not (web or (executable or "Program.cs" in files) and BINDING.search(code)):
                continue
            if project.stem in hosts:
                failures.append(f"duplicate host {project.stem}")
            hosts.add(project.stem)
            if not CHECK.search(code):
                failures.append(f"{project.stem} has no shared JWT registration")
    return hosts, failures


def generated_fixtures(root):
    """Include runnable generated controller fixtures as well as shipped web applications."""
    hosts, failures = set(), []
    for project in (root / "tests").rglob("*.csproj"):
        if {"obj", "bin", "references"}.intersection(project.relative_to(root).parts):
            continue
        for file in project.parent.rglob("*.cs"):
            if {"obj", "bin"}.intersection(file.relative_to(project.parent).parts):
                continue
            if "AddApplicationPart" not in file.read_text(encoding="utf-8-sig"):
                continue
            code = source(file)
            if not re.search(r"\.StartAsync\s*\(", code) or not re.search(r"\.AddApplicationPart\s*\(", code):
                continue
            if ("Generat" not in file.name
                    and not re.search(r"\.AddApplicationPart\s*\(\s*(?!typeof\s*\()\w+", code)
                    and not re.search(r"\.AddApplicationPart\s*\(\s*typeof\s*\([^)]*Generat", code)):
                continue
            hosts.add(project.stem)
            if not CHECK.search(code) and "CatalogFixtureAuthenticationHandler.CreateBuilder(" not in code:
                failures.append(f"{file.name} does not install the shared JWT receiver")
    return hosts, failures


def verify_reports(lines, inventory, pins):
    """Compare every host, mode, scheme and profile to independently supplied deployment pins."""
    seen, failures = {}, []
    pattern = re.compile(r"JWT host (\S+) mode (\S+) contract v(\S+) (\S+) scheme/profile ([^/ ]+)/(\S+) profile/config (\w+)(?:/(\w+))?")
    for line in lines:
        match = pattern.search(line)
        if not match:
            continue
        host, mode, version, digest, scheme, profile, policy, config = match.groups()
        key = "/".join((host, mode, scheme, profile))
        if (profile not in inventory["hosts"].get(host, []) or version != inventory["version"]
                or digest != inventory["contract"] or inventory["profiles"].get(profile) != policy
                or not re.fullmatch("[0-9a-f]{64}", config or "") or pins.get(key) != config):
            failures.append(f"{key} has an unknown or mismatched report")
            continue
        seen[key] = (host, profile)
    for key in pins.keys() - seen.keys():
        failures.append(f"{key} missing pinned report")
    for host, profiles in inventory["hosts"].items():
        for profile in profiles:
            if (host, profile) not in seen.values():
                failures.append(f"{host}/{profile} missing startup evidence")
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tenants", type=Path, default=ROOT / "references/Hexalith.Tenants")
    parser.add_argument("--pins", type=Path, help="reviewed JSON map of host/mode/scheme/profile to configuration hash")
    parser.add_argument("logs", nargs="+", type=Path, help="host startup logs from the release under test")
    args = parser.parse_args()
    inventory = json.loads(INVENTORY.read_text())
    hosts, failures = discover(ROOT)
    tenants, issues = discover(args.tenants)
    hosts.update(tenants)
    failures.extend(issues)
    fixtures, issues = generated_fixtures(ROOT)
    hosts.update(fixtures)
    failures.extend(issues)
    pins = json.loads(args.pins.read_text()) if args.pins else {}
    if not pins:
        failures.append("No reviewed deployment configuration fingerprints supplied")
    for host in sorted(hosts.symmetric_difference(inventory["hosts"])):
        failures.append(f"{host} differs from the ServiceDefaults inventory")
    for host in sorted(hosts):
        print(host)
    failures.extend(verify_reports((line for path in args.logs for line in path.read_text().splitlines()), inventory, pins))
    for failure in sorted(set(failures)):
        print(failure, file=sys.stderr)
    return int(bool(failures))


if __name__ == "__main__":
    sys.exit(main())
