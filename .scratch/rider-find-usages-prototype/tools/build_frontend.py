"""PROTOTYPE: rebuild only frontend; repackage existing backend bytes. No sandbox writes/launch."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[1]
RIDER = Path(os.environ.get('RIDER_HOME', str(Path(os.environ['LOCALAPPDATA']) / 'Programs/Rider')))
info = json.loads((RIDER / 'product-info.json').read_text(encoding='utf-8'))
assert (info['version'], info['buildNumber']) == ('2026.2.3.1', '262.10968.170')
package = ROOT / 'build/package/wayfinder-prototype'
backend = sorted((package / 'dotnet').glob('*'))
assert any(p.suffix == '.dll' for p in backend), 'Existing backend package required; this tool never builds backend'
backend_hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in backend}
classes = ROOT / 'build/frontend-doc-classes'
if classes.exists():
    shutil.rmtree(classes)
classes.mkdir(parents=True)
log = ROOT / 'logs/frontend-doc-build.log'
with log.open('w', encoding='utf-8') as out:
    cmd = [str(a) for a in [RIDER / 'jbr/bin/javac.exe', '-encoding', 'UTF-8', '-proc:none',
           '--release', '21', '-classpath', RIDER / 'lib/*', '-d', classes, ROOT / 'frontend/src/Wayfinder.java']]
    out.write('COMMAND ' + subprocess.list2cmdline(cmd) + '\n')
    out.flush()
    result = subprocess.run(cmd, cwd=ROOT, stdout=out, stderr=subprocess.STDOUT, timeout=60)
    if result.returncode:
        sys.exit(f'FAILED: {log}')
    jar_path = package / 'lib/wayfinder-prototype.jar'
    with zipfile.ZipFile(jar_path, 'w', zipfile.ZIP_DEFLATED) as jar:
        for directory in (classes, ROOT / 'frontend/resources'):
            for f in sorted(directory.rglob('*')):
                if f.is_file():
                    jar.write(f, f.relative_to(directory).as_posix())
    archive = ROOT / 'build/wayfinder-prototype-0.0.1.zip'
    with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED) as z:
        for f in sorted(package.rglob('*')):
            if f.is_file():
                z.write(f, f.relative_to(package.parent).as_posix())
    assert backend_hashes == {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in backend}
    out.write('javac exit=0; package backend bytes unchanged\n')
    for f in [jar_path, archive, *backend]:
        out.write(f'{f.relative_to(ROOT).as_posix()} sha256={hashlib.sha256(f.read_bytes()).hexdigest()}\n')
    out.write('Not installed, not loaded, not GUI-validated.\n')
print(f'OK frontend-only build/package: {log}')
