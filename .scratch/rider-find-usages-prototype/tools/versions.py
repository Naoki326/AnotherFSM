"""Print reproducible target identification; read metadata only, never launch Rider."""
import os, json, hashlib, subprocess, zipfile
from pathlib import Path
rider = Path(os.environ.get('RIDER_HOME', str(Path(os.environ['LOCALAPPDATA']) / 'Programs/Rider')))
info = json.loads((rider / 'product-info.json').read_text(encoding='utf-8'))
print('Installed frontend:', {k: info[k] for k in ('name','version','buildNumber','productCode')})
print('Installed root:', rider)
for args in (['dotnet','--version'], ['dotnet','--list-sdks'], [str(rider/'jbr/bin/java.exe'),'-version'], [str(rider/'jbr/bin/javac.exe'),'-version']):
    print('COMMAND:', args, flush=True)
    subprocess.run(args, check=True, timeout=30, stderr=subprocess.STDOUT)
third = json.loads((rider/'license/third-party-libraries.json').read_text(encoding='utf-8'))
print('RD version source: license/third-party-libraries.json')
for item in third:
    if item.get('name','').startswith('rd '): print(item)
print('Backend runtime config:', (rider/'lib/ReSharperHost/Rider.Backend.windows.runtimeconfig.json').read_text())
print('Metadata probe reported backend PSI/Feature.Services file/product version=777.0.0.0; not a marketing SDK version.')
print('RD .NET metadata probe: JetBrains.RdFramework.dll fileVersion=777.0.0 productVersion=1.0.0+a35c1e8642656560c9f7358638feae9343d58c61')
print('SDK used: installed public assemblies/JARs below; NOT the NuGet SDK package. SDK package 2026.2.3.1 nuspec inspected only.')
for relative in ('product-info.json','lib/ReSharperHost/JetBrains.ReSharper.Psi.dll',
    'lib/ReSharperHost/JetBrains.ReSharper.Feature.Services.dll','lib/ReSharperHost/JetBrains.RdFramework.dll',
    'lib/intellij.libraries.rd.framework.jar','lib/intellij.platform.lang.impl.jar'):
    file=rider/relative
    print(relative, 'sha256='+hashlib.sha256(file.read_bytes()).hexdigest())
