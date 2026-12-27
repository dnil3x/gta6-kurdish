"""Build the release: payload.zip + setup EXE + latest.json.
usage: python release.py --setup 1.0.0 --payload 1.0.0 [--manifest-url URL] [--base-url URL]
  --manifest-url  where latest.json will be hosted (baked into the EXE; empty = no auto-update)
  --base-url      folder URL where payload.zip and the EXE will be uploaded (written into latest.json)"""
import argparse, hashlib, json, os, subprocess, sys, zipfile, shutil
sys.stdout.reconfigure(encoding='utf-8')
ap = argparse.ArgumentParser()
ap.add_argument('--setup', default='1.0.0'); ap.add_argument('--payload', default='1.0.0')
ap.add_argument('--manifest-url', default=''); ap.add_argument('--base-url', default=''); ap.add_argument('--notes', default='')
ap.add_argument('--out', default='release'); ap.add_argument('--reuse-payload', default='', help='use this existing payload.zip instead of rebuilding it'); ap.add_argument('--lite', action='store_true', help='do not embed payload.zip in the EXE (downloaded on first run)')
a = ap.parse_args()
SRC = os.path.dirname(os.path.abspath(__file__)); R = os.path.dirname(SRC)
M = os.path.expandvars(r'%LOCALAPPDATA%\VODKA\mods')
os.chdir(SRC)
def sha(p):
    h = hashlib.sha256()
    with open(p, 'rb') as f:
        for b in iter(lambda: f.read(1 << 20), b''): h.update(b)
    return h.hexdigest()
# 1. payload
if a.reuse_payload:
    shutil.copy(a.reuse_payload, 'payload.zip')
else:
  with zipfile.ZipFile('payload.zip', 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
      for root, _, fs in os.walk(R + r'\mod'):
          for f in fs: z.write(os.path.join(root, f), 'mod/' + os.path.relpath(os.path.join(root, f), R + r'\mod').replace('\\', '/'))
      z.write(R + r'\tools\vicerpf.exe', 'tools/vicerpf.exe'); z.write(R + r'\tools\names.txt', 'tools/names.txt')
      z.write(R + r'\gemini-work\plugin\000-rpf-sigoff.asi', 'plugins/000-rpf-sigoff.asi'); z.write(R + r'\gemini-work\plugin\000-rpf-sigoff.asi', 'plugins/000-kurdish-sigoff.dll'); z.write(M + r'\Kerosene.asi', 'kerosene/Kerosene.asi')
      for root, _, fs in os.walk(M + r'\Kerosene'):
          for f in fs: z.write(os.path.join(root, f), 'kerosene/Kerosene/' + os.path.relpath(os.path.join(root, f), M + r'\Kerosene').replace('\\', '/'))
# 2. version resource + compile
open('version.txt', 'w').write(f'setup={a.setup}\npayload={a.payload}\nurl={a.manifest_url}\n')
ver = '.'.join((a.setup.split('.') + ['0', '0', '0'])[:4])
open('AssemblyInfo.cs', 'w', encoding='utf-8').write('using System.Reflection;\n' + ''.join(f'[assembly: {k}("{v}")]\n' for k, v in [
    ('AssemblyTitle', 'GTA VI Kurdish Language Setup'), ('AssemblyDescription', 'Installs, switches and removes the Kurdish (Sorani) translation'), ('AssemblyCompany', 'WiNLAD & DNiLX'),
    ('AssemblyProduct', 'GTA VI Kurdish Language'), ('AssemblyCopyright', 'WiNLAD & DNiLX'), ('AssemblyVersion', ver), ('AssemblyFileVersion', ver)]))
csc = r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
cmd = [csc, '-nologo', '-codepage:65001', '-target:winexe', '-optimize+', '-win32icon:app.ico', '-out:GTA6-Kurdish-Setup.exe',
       *([] if a.lite else ['-resource:payload.zip,payload.zip']), '-resource:logo.png,logo.png', '-resource:egg.gif,egg.gif', '-resource:version.txt,version.txt',
       '-r:System.IO.Compression.FileSystem.dll', '-r:System.IO.Compression.dll', '-r:System.Windows.Forms.dll', '-r:System.Drawing.dll', '-r:Microsoft.VisualBasic.dll', 'Setup.cs', 'AssemblyInfo.cs']
r = subprocess.run(cmd, capture_output=True, text=True)
if 'error' in r.stdout.lower(): sys.exit(r.stdout)
# 3. release folder
out = os.path.join(SRC, a.out); shutil.rmtree(out, ignore_errors=True); os.makedirs(out)
shutil.copy('GTA6-Kurdish-Setup.exe', out); shutil.copy('payload.zip', out)
b = a.base_url.rstrip('/')
latest = {'setupVersion': a.setup, 'setupUrl': f'{b}/GTA6-Kurdish-Setup.exe', 'setupSha256': sha('GTA6-Kurdish-Setup.exe'),
          'payloadVersion': a.payload, 'payloadUrl': f'{b}/payload.zip', 'payloadSha256': sha('payload.zip'), 'notes': a.notes}
json.dump(latest, open(os.path.join(out, 'latest.json'), 'w', encoding='utf-8'), indent=2, ensure_ascii=False)
print('release ready:', out); print(json.dumps(latest, indent=2, ensure_ascii=False))
