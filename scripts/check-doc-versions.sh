#!/usr/bin/env bash
# DAPR SDK version pin consistency check — asserts that the four Dapr.*
# table cells in docs/reference/nuget-packages.md match the version
# pinned in the effective Hexalith.Builds catalog imported by the root
# Directory.Packages.props wrapper (the shared source of truth for source-owned
# Hexalith repositories).
#
# Assumptions:
#   1. The shared Builds catalog is well-formed XML (both single-line and multi-line
#      <PackageVersion> elements are supported via Python's stdlib xml.etree.ElementTree).
#   2. Each Dapr.* package appears EXACTLY once in the props file with an explicit version.
#   3. The nuget-packages.md DAPR table rows use the pipe-delimited pattern
#      `| Dapr.X | Y.Y.Y |` with any whitespace padding inside cells.
#   4. Bash 4+ (associative arrays) and Python 3. CI is ubuntu-latest (bash 5+); local-dev
#      on Windows Git Bash 3.2 is unsupported — use WSL or refactor to scalars.
set -euo pipefail
(( BASH_VERSINFO[0] >= 4 )) || { echo "ERROR: bash 4+ required (found $BASH_VERSION); use WSL or upgrade Git Bash" >&2; exit 1; }
command -v python3 >/dev/null 2>&1 || { echo "ERROR: python3 required to parse Directory.Packages.props XML" >&2; exit 1; }

resolve_effective_builds_catalog() {
  local candidate
  for candidate in \
    "references/Hexalith.Builds/Props/Directory.Packages.props" \
    "../references/Hexalith.Builds/Props/Directory.Packages.props" \
    "../../references/Hexalith.Builds/Props/Directory.Packages.props"
  do
    if [[ -f "$candidate" ]]; then
      printf '%s\n' "$candidate"
      return 0
    fi
  done

  return 1
}

if ! PROPS=$(resolve_effective_builds_catalog); then
  echo "ERROR: no supported Hexalith.Builds package catalog found (cwd=$PWD) — run from the EventStore repository root in a supported workspace layout" >&2
  exit 1
fi
DOC="docs/reference/nuget-packages.md"
[[ -f "$DOC" ]]   || { echo "ERROR: $DOC not found (cwd=$PWD) — run from repo root" >&2; exit 1; }
declare -A EXPECTED_DOC_ROWS=(
  [Dapr.Client]=2
  [Dapr.AspNetCore]=0
  [Dapr.Actors]=1
  [Dapr.Actors.AspNetCore]=1
)

# Extract the four Dapr.* versions from the props XML (handles multi-line elements and ignores XML comments).
pin_lines=$(
  python3 -B - "$PROPS" Dapr.Client Dapr.AspNetCore Dapr.Actors Dapr.Actors.AspNetCore <<'PY'
import re
import sys
import xml.etree.ElementTree as ET

props_path = sys.argv[1]
packages = sys.argv[2:]
canonical_by_lower = {pkg.casefold(): pkg for pkg in packages}
version_re = re.compile(r"^[0-9]+(?:\.[0-9]+)+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$")

try:
    tree = ET.parse(props_path)
except (ET.ParseError, OSError) as exc:
    sys.stderr.write(f"ERROR: failed to parse {props_path}: {exc}\n")
    sys.exit(1)

found = {pkg: [] for pkg in packages}

def local_name(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]

def split_items(raw: str | None) -> list[str]:
    if not raw:
        return []
    return [token.strip() for token in raw.split(";") if token.strip()]

def walk(elem: ET.Element, ancestors: list[ET.Element]) -> None:
    tag = local_name(elem.tag)
    if tag == "PackageVersion":
        for attr_name in ("Update", "Remove"):
            for item in split_items(elem.attrib.get(attr_name)):
                canonical = canonical_by_lower.get(item.casefold())
                if canonical is not None:
                    sys.stderr.write(
                        f"ERROR: unsupported <PackageVersion {attr_name}=\"{item}\"> for {canonical} in {props_path}\n"
                    )
                    sys.exit(1)

        matched = [
            canonical_by_lower[item.casefold()]
            for item in split_items(elem.attrib.get("Include"))
            if item.casefold() in canonical_by_lower
        ]
        if matched:
            for anc in (*ancestors, elem):
                anc_tag = local_name(anc.tag)
                if anc_tag == "Target":
                    sys.stderr.write(
                        f"ERROR: {', '.join(matched)} declared inside <Target> in {props_path}\n"
                    )
                    sys.exit(1)
                if anc_tag in ("PackageVersion", "ItemGroup", "Choose", "When", "Otherwise"):
                    if anc.attrib.get("Condition") is not None:
                        sys.stderr.write(
                            f"ERROR: conditional {anc_tag} for {', '.join(matched)} in {props_path} is not supported\n"
                        )
                        sys.exit(1)

            declarations: list[str] = []
            if "Version" in elem.attrib:
                declarations.append(elem.attrib["Version"])
            for child in elem:
                if local_name(child.tag) == "Version":
                    if child.attrib.get("Condition") is not None:
                        sys.stderr.write(
                            f"ERROR: conditional <Version> child for {', '.join(matched)} in {props_path} is not supported\n"
                        )
                        sys.exit(1)
                    declarations.append("" if child.text is None else child.text)

            if len(declarations) != 1:
                sys.stderr.write(
                    f"ERROR: {', '.join(matched)} must declare exactly one Version in {props_path} (found {len(declarations)})\n"
                )
                sys.exit(1)

            version = declarations[0].strip()
            if not version_re.fullmatch(version):
                sys.stderr.write(
                    f"ERROR: {', '.join(matched)} has invalid or unexpanded version '{version}' in {props_path}\n"
                )
                sys.exit(1)

            for canonical in matched:
                found[canonical].append(version)
        return

    ancestors.append(elem)
    for child in elem:
        walk(child, ancestors)
    ancestors.pop()

walk(tree.getroot(), [])

for pkg in packages:
    versions = found[pkg]
    if len(versions) == 0:
        sys.stderr.write(f"ERROR: {pkg} not found in {props_path}\n")
        sys.exit(1)
    if len(versions) > 1:
        sys.stderr.write(f"ERROR: {pkg} appears {len(versions)} times in {props_path} (expected exactly 1)\n")
        sys.exit(1)
    sys.stdout.buffer.write(f"{pkg}={versions[0]}\n".encode("utf-8"))
PY
)

declare -A PINS
declare -A DOC_ROWS
while IFS='=' read -r pkg version; do
  [[ -n "$pkg" ]] || continue
  version="${version%$'\r'}"
  PINS["$pkg"]="$version"
  DOC_ROWS["$pkg"]=0
done <<<"$pin_lines"

for pkg in Dapr.Client Dapr.AspNetCore Dapr.Actors Dapr.Actors.AspNetCore; do
  if [[ -z "${PINS["$pkg"]:-}" ]]; then
    echo "ERROR: failed to read $pkg version from $PROPS" >&2
    exit 1
  fi
done

# Internal consistency: all four Dapr.* must share the same version.
first="${PINS[Dapr.Client]}"
for pkg in "${!PINS[@]}"; do
  if [[ "${PINS[$pkg]}" != "$first" ]]; then
    echo "ERROR: $PROPS has divergent Dapr.* pins:" >&2
    for p in "${!PINS[@]}"; do echo "  $p = ${PINS[$p]}" >&2; done
    exit 1
  fi
done
EXPECTED="$first"

# Walk doc cells and assert match. Count rows to detect silent-pass on empty doc.
fail=0
rows_seen=0
while IFS= read -r line; do
  rows_seen=$((rows_seen + 1))
  ln="${line%%:*}"
  row="${line#*:}"
  pkg=$(echo "$row" | sed -E "s/^\|[[:space:]]+([A-Za-z.]+)[[:space:]]+\|.*$/\\1/")
  ver=$(echo "$row" | sed -E "s/^\|[[:space:]]+[A-Za-z.]+[[:space:]]+\|[[:space:]]+([0-9.]+)[[:space:]]+\|.*$/\\1/")
  DOC_ROWS[$pkg]=$((DOC_ROWS[$pkg] + 1))
  if [[ "$ver" != "$EXPECTED" ]]; then
    echo "MISMATCH at $DOC:$ln: '$pkg' cell shows '$ver', $PROPS pins '$EXPECTED'" >&2
    fail=1
  fi
done < <(grep -nE "^\|[[:space:]]+Dapr\.(Client|Actors|AspNetCore|Actors\.AspNetCore)[[:space:]]+\|[[:space:]]+[0-9.]+[[:space:]]+\|" "$DOC" || true)

for pkg in "${!EXPECTED_DOC_ROWS[@]}"; do
  if [[ "${DOC_ROWS[$pkg]}" -ne "${EXPECTED_DOC_ROWS[$pkg]}" ]]; then
    echo "ERROR: expected ${EXPECTED_DOC_ROWS[$pkg]} $pkg table row(s) in $DOC, found ${DOC_ROWS[$pkg]}" >&2
    fail=1
  fi
done
if [[ "$fail" -ne 0 ]]; then exit 1; fi
echo "PASSED: DAPR SDK version pin consistency ($EXPECTED, $rows_seen rows verified)"
