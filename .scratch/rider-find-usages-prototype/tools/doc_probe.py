"""Disposable frontend-only build/route probe. Never writes to or starts the sandbox."""
import json
import os
from pathlib import Path
import subprocess
import sys
import argparse

ROOT = Path(__file__).resolve().parents[1]
RIDER = Path(os.environ.get('RIDER_HOME', str(Path(os.environ['LOCALAPPDATA']) / 'Programs/Rider')))
info = json.loads((RIDER / 'product-info.json').read_text(encoding='utf-8'))
assert (info['version'], info['buildNumber']) == ('2026.2.3.1', '262.10968.170')
classes = ROOT / 'build/doc-probe'
classes.mkdir(parents=True, exist_ok=True)
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('label', nargs='?', default='latest')
parser.add_argument('--baseline', action='store_true', help='compile frontend from 90d79ce, without changing working sources')
args = parser.parse_args()
assert args.label.replace('-', '').isalnum()
source = ROOT / 'frontend/src/Wayfinder.java'
plugin = ROOT / 'frontend/resources/META-INF/plugin.xml'
if args.baseline:
    baseline = ROOT / 'build/doc-probe-baseline'
    baseline.mkdir(parents=True, exist_ok=True)
    for original in (source, plugin):
        repo_path = '.scratch/rider-find-usages-prototype/' + original.relative_to(ROOT).as_posix()
        data = subprocess.run(['git', 'show', '90d79ce:' + repo_path], cwd=ROOT,
                              capture_output=True, check=True, timeout=15).stdout
        (baseline / original.name).write_bytes(data)
    source, plugin = baseline / source.name, baseline / plugin.name
log = ROOT / f'logs/doc-probe-{args.label}.log'
with log.open('w', encoding='utf-8') as out:
    commands = [
        [RIDER / 'jbr/bin/javac.exe', '-encoding', 'UTF-8', '-proc:none', '--release', '21',
         '-cp', RIDER / 'lib/*', '-d', classes, source, ROOT / 'tools/DocRouteProbe.java'],
        [RIDER / 'jbr/bin/java.exe', '--add-exports=java.base/sun.nio.fs=ALL-UNNAMED',
         '-Djava.awt.headless=true', '-Didea.home.path=' + str(RIDER),
         *['-Didea.' + kind + '.path=' + str(ROOT / 'build/doc-probe-environment' / kind)
           for kind in ('config', 'system', 'plugins', 'log')],
         '-cp', str(classes) + ';' + str(RIDER / 'lib/*'), 'prototype.DocRouteProbe',
         plugin, ROOT / 'fixture'],
    ]
    for cmd in commands:
        cmd = [str(a) for a in cmd]
        out.write('COMMAND ' + subprocess.list2cmdline(cmd) + '\n')
        out.flush()
        result = subprocess.run(cmd, cwd=ROOT, stdout=out, stderr=subprocess.STDOUT, timeout=45)
        if result.returncode:
            break
print(f'exit={result.returncode}; {log}')
sys.exit(result.returncode)
