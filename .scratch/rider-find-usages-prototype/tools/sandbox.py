"""PROTOTYPE sandbox-only launcher. prepare does not start Java. run is a USER action."""
import os, sys, json, shutil, subprocess
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
BOX = ROOT / '.sandbox'
RIDER = Path(os.environ.get('RIDER_HOME', str(Path(os.environ['LOCALAPPDATA']) / 'Programs/Rider')))
action = sys.argv[1] if len(sys.argv) == 2 else ''
if action not in ('prepare', 'run', 'uninstall'):
    sys.exit('Usage: python tools/sandbox.py prepare|run|uninstall')
if action == 'uninstall':
    # Intentionally remove only our plugin. Keep user observations, logs and fixture edits.
    target = BOX / 'plugins/wayfinder-prototype'
    if target.exists(): shutil.rmtree(target)
    print('Removed sandbox plugin only. Close sandbox before uninstall/rebuild. Daily Rider untouched.')
    sys.exit(0)
info = json.loads((RIDER / 'product-info.json').read_text(encoding='utf-8'))
if info['version'] != '2026.2.3.1' or info['buildNumber'] != '262.10968.170':
    sys.exit('Wrong Rider version; refusing to launch')
launch = next(x for x in info['launch'] if x['os'] == 'Windows' and x['arch'] == 'amd64')
if action == 'prepare':
    source = ROOT / 'build/package/wayfinder-prototype'
    if not source.exists(): sys.exit('Build first: python tools/build.py')
    for name in ('config','system','plugins','log'):
        (BOX / name).mkdir(parents=True, exist_ok=True)
    shutil.copytree(source, BOX / 'plugins/wayfinder-prototype', dirs_exist_ok=True)
    if not (BOX / 'fixture').exists():
        shutil.copytree(ROOT / 'fixture', BOX / 'fixture', ignore=shutil.ignore_patterns('bin','obj','.idea'))
    vm = [s.strip() for s in (RIDER / launch['vmOptionsFilePath']).read_text().splitlines() if s.strip() and not s.startswith('#')]
    vm += [s.replace('%IDE_HOME%', RIDER.as_posix()).replace('\\', '/') for s in launch['additionalJvmArguments']]
    # Replace, don't merely append, daily path selectors. No daily config/plugins/system is read or copied.
    vm = [s for s in vm if not s.startswith(('-Didea.paths.selector=', '-Didea.config.path=', '-Didea.system.path=', '-Didea.plugins.path=', '-Didea.log.path='))]
    vm += ['-Didea.paths.selector=WayfinderPrototype30-262', '-Didea.home.path=' + RIDER.as_posix(),
           '-Didea.initially.ask.config=false', '-Didea.config.import.enabled=false',
           '-XX:HeapDumpPath=' + (BOX / 'log').as_posix(), '-XX:ErrorFile=' + (BOX / 'log/hs_err_pid%p.log').as_posix()]
    vm += [f'-Didea.{name}.path={(BOX / folder).as_posix()}' for name,folder in
           (('config','config'),('system','system'),('plugins','plugins'),('log','log'))]
    vm += ['-cp', ';'.join((RIDER / 'lib' / jar).as_posix() for jar in launch['bootClassPathJarNames']),
           launch['mainClass'], (BOX / 'fixture/WayfinderPrototype.sln').as_posix()]
    # Java argfile avoids Windows command length limits. All filesystem paths here use forward slashes.
    (BOX / 'launch.args').write_text('\n'.join('"' + arg.replace('"','\\"') + '"' for arg in vm) + '\n', encoding='utf-8')
    print('Prepared only:', BOX)
    print('USER: close any previous sandbox; run python tools/sandbox.py run. Do not import settings or enable Settings Sync.')
else:
    if not (BOX / 'launch.args').exists(): sys.exit('Prepare sandbox first')
    env = os.environ.copy()
    # Avoid injected JVM flags from the invoking environment. No global environment changes.
    for key in ('JAVA_TOOL_OPTIONS', '_JAVA_OPTIONS', 'JDK_JAVA_OPTIONS', 'RIDER_PROPERTIES', 'RIDER_VM_OPTIONS'):
        env.pop(key, None)
    with (BOX / 'log/launcher.log').open('a', encoding='utf-8') as log:
        process = subprocess.Popen([str(RIDER / launch['javaExecutablePath']), '@' + str(BOX / 'launch.args')],
            cwd=BOX, env=env, stdout=log, stderr=subprocess.STDOUT)
    (BOX / 'launcher.pid').write_text(str(process.pid), encoding='ascii')
    print(f'Sandbox started PID={process.pid}; logs={BOX / "log"}. Close its own window to exit.')
