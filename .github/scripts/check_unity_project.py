#!/usr/bin/env python3
"""Fast, license-free checks that catch common ways a Unity project breaks on merge.

Checks:
  1. Every file and folder under Assets/ has a .meta file, and every .meta has
     a matching file or folder (orphans usually mean a missing commit).
  2. No two .meta files share a GUID (breaks references silently).
  3. No unresolved merge-conflict markers in text assets or scripts.
  4. No file is too large for GitHub (100 MB hard limit).
  5. ProjectSettings/ProjectVersion.txt exists.

Usage: python3 .github/scripts/check_unity_project.py [project_root]
Exits non-zero and prints every problem found.
"""
import os
import re
import sys

ROOT = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else ".")
ASSETS = os.path.join(ROOT, "Assets")
MAX_BYTES = 95 * 1024 * 1024  # stay under GitHub's 100 MB limit
TEXT_EXTS = {
    ".cs", ".unity", ".prefab", ".asset", ".mat", ".meta", ".asmdef", ".asmref",
    ".json", ".inputactions", ".controller", ".anim", ".overrideController",
    ".shadergraph", ".shadersubgraph", ".uxml", ".uss", ".txt", ".md", ".yml", ".yaml",
}
CONFLICT = re.compile(r"^(<{7}|>{7}|={7})(\s|$)", re.MULTILINE)
GUID = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
# Unity skips these when importing, so they need no .meta.
def unity_ignores(name):
    return name.startswith(".") or name.endswith("~") or name.lower() in {"cvs"} or name.endswith(".tmp")

problems = []

def rel(p):
    return os.path.relpath(p, ROOT)

if not os.path.isfile(os.path.join(ROOT, "ProjectSettings", "ProjectVersion.txt")):
    problems.append("ProjectSettings/ProjectVersion.txt is missing")

guids = {}
if not os.path.isdir(ASSETS):
    problems.append("Assets/ folder not found")
else:
    for dirpath, dirnames, filenames in os.walk(ASSETS):
        dirnames[:] = [d for d in dirnames if not unity_ignores(d)]
        names = set(filenames)
        # A plugin bundle (.bundle, .framework, .plugin) is one asset to Unity: what's inside needs no metas.
        inside_bundle = [d for d in dirnames if d.endswith((".bundle", ".framework", ".plugin"))]
        for d in dirnames:
            if d + ".meta" not in names:
                problems.append(f"missing meta for folder: {rel(os.path.join(dirpath, d))}")
        folders = set(dirnames)
        dirnames[:] = [d for d in dirnames if d not in inside_bundle]
        for f in filenames:
            path = os.path.join(dirpath, f)
            if unity_ignores(f):
                continue
            if f.endswith(".meta"):
                target = f[:-5]
                if target not in names and target not in folders and not unity_ignores(target):
                    problems.append(f"orphan meta (no matching asset): {rel(path)}")
                with open(path, encoding="utf-8", errors="replace") as fh:
                    m = GUID.search(fh.read())
                if not m:
                    problems.append(f"meta without a guid: {rel(path)}")
                else:
                    guids.setdefault(m.group(1), []).append(rel(path))
            elif f + ".meta" not in names:
                problems.append(f"missing meta for file: {rel(path)}")

    for guid, paths in guids.items():
        if len(paths) > 1:
            problems.append(f"duplicate guid {guid}: " + ", ".join(sorted(paths)))

for dirpath, dirnames, filenames in os.walk(ROOT):
    dirnames[:] = [d for d in dirnames if d not in {".git", "Library", "Temp", "Logs", "obj", "bin", "UserSettings"}]
    for f in filenames:
        path = os.path.join(dirpath, f)
        try:
            size = os.path.getsize(path)
        except OSError:
            continue
        if size > MAX_BYTES:
            problems.append(f"file too large for GitHub ({size // (1024 * 1024)} MB): {rel(path)}")
        if os.path.splitext(f)[1] in TEXT_EXTS and size <= MAX_BYTES:
            with open(path, encoding="utf-8", errors="replace") as fh:
                if CONFLICT.search(fh.read()):
                    problems.append(f"merge conflict markers: {rel(path)}")

if problems:
    print(f"Unity project check found {len(problems)} problem(s):")
    for p in sorted(problems):
        print(f"  - {p}")
        if os.environ.get("GITHUB_ACTIONS"):
            print(f"::error::{p}")
    sys.exit(1)

print(f"Unity project check passed ({len(guids)} meta files).")
