"""PROTOTYPE: local SDK build/package only, never launches or installs Rider."""
import os, sys, json, subprocess, zipfile, shutil, hashlib
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
RIDER = Path(os.environ.get('RIDER_HOME', str(Path(os.environ['LOCALAPPDATA']) / 'Programs/Rider')))
LOGS = ROOT / 'logs'
LOGS.mkdir(exist_ok=True)
info = json.loads((RIDER / 'product-info.json').read_text(encoding='utf-8'))
if (info['version'], info['buildNumber']) != ('2026.2.3.1', '262.10968.170'):
    sys.exit('This disposable prototype is pinned to Rider 2026.2.3.1 / 262.10968.170')

def run(name, args):
    with (LOGS / name).open('w', encoding='utf-8') as log:
        log.write('COMMAND ' + subprocess.list2cmdline([str(a) for a in args]) + '\n'); log.flush()
        result = subprocess.run([str(a) for a in args], cwd=ROOT, stdout=log, stderr=subprocess.STDOUT, timeout=110)
    if result.returncode:
        sys.exit(f'FAILED: {name}; see {LOGS / name}')
    print(f'OK {name}')

run('backend-build.log', ['dotnet', 'build', ROOT / 'backend', '-c', 'Release', '-p:RiderHome=' + str(RIDER)])
run('fixture-build.log', ['dotnet', 'build', ROOT / 'fixture/WayfinderPrototype.sln', '-c', 'Release'])
classes = ROOT / 'build/classes'
classes.mkdir(parents=True, exist_ok=True)
run('frontend-build.log', [RIDER / 'jbr/bin/javac.exe', '-encoding', 'UTF-8', '-proc:none', '--release', '21',
    '-classpath', str(RIDER / 'lib/*'), '-d', classes, ROOT / 'frontend/src/Wayfinder.java'])
package = ROOT / 'build/package/wayfinder-prototype'
if package.exists(): shutil.rmtree(package)
(package / 'lib').mkdir(parents=True)
(package / 'dotnet').mkdir()
with zipfile.ZipFile(package / 'lib/wayfinder-prototype.jar', 'w', zipfile.ZIP_DEFLATED) as jar:
    for directory in (classes, ROOT / 'frontend/resources'):
        for f in sorted(directory.rglob('*')):
            if f.is_file(): jar.write(f, f.relative_to(directory).as_posix())
for ext in ('dll', 'pdb'):
    shutil.copy2(ROOT / f'backend/bin/Release/net8.0/ReSharperPlugin.WayfinderPrototype.{ext}', package / 'dotnet')
out = ROOT / 'build/wayfinder-prototype-0.0.1.zip'
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as z:
    for f in sorted(package.rglob('*')):
        if f.is_file(): z.write(f, f.relative_to(package.parent).as_posix())
with (LOGS / 'package.txt').open('w', encoding='utf-8') as log:
    log.write(f'{out.name}\nsha256={hashlib.sha256(out.read_bytes()).hexdigest()}\n')
    with zipfile.ZipFile(out) as z: log.write('\n'.join(z.namelist()) + '\n')
print('PACKAGED', out)
print('Not installed, not loaded, not IDE-validated.')
