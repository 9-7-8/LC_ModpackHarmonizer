"""python -I tools/firing/fetch_mods.py
Downloads every mod in the Firing part's roster, at the version in tools/firing/versions.json, from Thunderstore into
work/firing/dl, unpacks it to work/firing/ext/<Team-Name>/ and decompiles its DLLs with ilspycmd into one file,
work/firing/code/<Team-Name>.cs. Those are what check_roster.py and health_test read. It only reads Thunderstore;
nothing is installed anywhere. work/ is gitignored: delete it when the checks are done (the disk is small)."""
import json
import os
import subprocess
import sys
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
WORK = os.path.join(ROOT, 'work', 'firing')
with open(os.path.join(ROOT, 'src', 'ModpackHarmonizer', 'Firing', 'roster.json'), encoding='utf8') as f:
    roster = json.load(f)
with open(os.path.join(HERE, 'versions.json'), encoding='utf8') as f:
    versions = json.load(f)



def bundle_strings(folder):
    """Every text value in the mod's asset bundles' scripts. DawnLib (Dusk) names a bundle's settings section
    configName + " Options" (ConfigManager.CreateConfigSectionForBundleData), so that's added for each configName."""
    try:
        import UnityPy
    except ImportError:
        print('  (UnityPy is not installed: asset bundles not read)')
        return set()
    found = set()

    def walk(o, key=''):
        if isinstance(o, str):
            found.add(o)
            if key == 'configName':
                found.add(o + ' Options')
        elif isinstance(o, dict):
            for k, v in o.items():
                walk(v, k)
        elif isinstance(o, list):
            for v in o:
                walk(v, key)

    for d, _, names in os.walk(folder):
        for n in names:
            path = os.path.join(d, n)
            with open(path, 'rb') as f:
                if f.read(7) != b'UnityFS':
                    continue
            for obj in UnityPy.load(path).objects:
                if obj.type.name == 'MonoBehaviour':
                    try:
                        walk(obj.read_typetree())
                    except Exception:
                        pass  # a script whose layout isn't in the bundle
    return {s for s in found if 0 < len(s) < 200 and '\n' not in s}


failed = []
for name, m in roster['mods'].items():
    page = m['page']
    version = versions.get(page, {}).get('version')
    if not version:
        failed.append(f'{page}: no version in versions.json')
        continue
    folder = page.replace('/', '-')
    zip_path = os.path.join(WORK, 'dl', f'{folder}-{version}.zip')
    ext = os.path.join(WORK, 'ext', folder)
    code = os.path.join(WORK, 'code', folder + '.cs')
    if not os.path.exists(zip_path):
        os.makedirs(os.path.dirname(zip_path), exist_ok=True)
        url = f'https://thunderstore.io/package/download/{page}/{version}/'
        try:
            req = urllib.request.Request(url, headers={'User-Agent': 'mod-checks'})
            with urllib.request.urlopen(req, timeout=120) as r, open(zip_path + '.part', 'wb') as out:
                out.write(r.read())
            os.replace(zip_path + '.part', zip_path)
        except Exception as e:
            failed.append(f'{page} {version}: {e}')
            continue
    if not os.path.isdir(ext):
        with zipfile.ZipFile(zip_path) as z:
            z.extractall(ext)
    if not os.path.exists(code):
        os.makedirs(os.path.dirname(code), exist_ok=True)
        dlls = [os.path.join(d, n) for d, _, ns in os.walk(ext) for n in ns if n.lower().endswith('.dll')]
        parts = []
        for dll in sorted(dlls):
            r = subprocess.run(['ilspycmd', dll], capture_output=True, text=True, encoding='utf8', errors='replace')
            if r.returncode == 0:
                parts.append(f'// ---- {os.path.relpath(dll, ext)}\n' + r.stdout)
        strings = bundle_strings(ext)
        if strings:
            parts.append('// ---- strings in its Unity asset bundles (settings made by DawnLib are named there, not in its code)\n'
                         + '\n'.join(json.dumps(s) for s in sorted(strings)))
        with open(code, 'w', encoding='utf8') as out:
            out.write('\n'.join(parts))
    print(f'{name:28} {page} {version}')
for f in failed:
    print('FAILED:', f)
sys.exit(1 if failed else 0)
