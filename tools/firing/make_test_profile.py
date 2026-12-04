"""Makes a test profile: FTWP-All, with the reviewed conflicting mods that can run together, FTWP-NoInsurance, the same without Scrap Insurance, or FTWP-Alone, with only what this mod needs. It never changes another profile, and it
won't replace a profile that's already there. Nothing is run.

    python -I make_test_profile.py <Thunderstore list .json> <folder of reviewed DLLs> <source profile> <core profile> all|alone|noinsurance

Mods come from the source profile if it has them (it's only read from). The rest are downloaded, and each of their DLLs has
to match the reviewed one exactly. BepInEx itself comes from the core profile."""
import hashlib
import io
import json
import os
import re
import shutil
import sys
import urllib.request
import zipfile

sys.stdout.reconfigure(encoding='utf8')
listing, reviewed, source, core = sys.argv[1:5]
kind = sys.argv[5]
if kind not in ('all', 'alone', 'noinsurance'):
    sys.exit('use all, alone or noinsurance')
profiles = os.path.join(os.environ['APPDATA'], 'Thunderstore Mod Manager', 'DataFolder', 'LethalCompany', 'profiles')
target = os.path.join(profiles, {'all': 'FTWP-All', 'alone': 'FTWP-Alone', 'noinsurance': 'FTWP-NoInsurance'}[kind])
if os.path.exists(target):
    sys.exit('the profile already exists, so nothing was changed: ' + os.path.basename(target))
src, out = os.path.join(profiles, source, 'BepInEx'), os.path.join(target, 'BepInEx')

mods = {p['full_name']: p for p in json.load(open(listing, encoding='utf8'))}
LEFT_OUT = {
    'Kirpichyov-SaveShipItemsOnDeath',  # may write to the wrong place in the game's memory
    'Bob123-Keep_Scrap',  # it calls a game method that's gone, and has the same plugin ID as Dammsugare's
    'TheBeeTeam-PersistentPurchases',  # it breaks a method KeepUnlocks needs, so it's tested by itself
}
OURS = {'9_7_8-CompanyRnD'}
if kind == 'noinsurance':
    LEFT_OUT.add('WhiteSpike-Scrap_Insurance')
todo = ['WhiteSpike-Interactive_Terminal_API'] if kind == 'alone' else [n for n in os.listdir(reviewed) if n not in LEFT_OUT] + [
    'malco-Lategame_Upgrades', 'ShaosilGaming-GeneralImprovements', 'ScienceBird-ScienceBird_Tweaks', 'Zigzag-SelfSortingStorage',
    'ButteryStancakes-ButteryFixes', 'WhiteSpike-Interactive_Terminal_API', *OURS]
needed = set()
while todo:
    name = todo.pop()
    if name in needed or name.startswith('BepInEx-BepInExPack'):
        continue
    needed.add(name)
    if name not in mods:
        sys.exit('not on Thunderstore: ' + name)
    todo += [re.sub(r'-\d+\.\d+\.\d+$', '', d) for d in mods[name]['versions'][0]['dependencies']]


def sha(data):
    return hashlib.sha256(data).hexdigest()


def download(name):
    """Checks every DLL against the reviewed ones before anything is written."""
    v = mods[name]['versions'][0]
    req = urllib.request.Request(v['download_url'], headers={'User-Agent': 'Mozilla/5.0'})
    z = zipfile.ZipFile(io.BytesIO(urllib.request.urlopen(req, timeout=120).read()))
    folder = os.path.join(reviewed, name)
    ok = {n.lower(): sha(open(os.path.join(folder, n), 'rb').read()) for n in os.listdir(folder)}
    files = []
    for i in z.infolist():
        parts = [p for p in re.split(r'[/\\]', i.filename) if p]
        if i.is_dir() or not parts:
            continue
        if '..' in parts or ':' in i.filename or i.filename.startswith(('/', '\\')):
            sys.exit(f'{name}: unsafe path {i.filename}')
        data = z.read(i)
        base = parts[-1].lower()
        if base.endswith(('.dll', '.exe')) and ok.get(base) != sha(data):
            sys.exit(f"{name}: {i.filename} isn't the file that was reviewed")
        files.append((parts, data))
    for parts, data in files:
        if parts[0].lower() == 'bepinex':
            parts = parts[1:]
        kind = parts[0].lower() if len(parts) > 1 else ''
        if kind == 'config':
            path = os.path.join(out, 'config', *parts[1:])
        elif kind in ('plugins', 'patchers', 'core', 'monomod'):
            path = os.path.join(out, kind, name, *parts[1:])
        else:
            path = os.path.join(out, 'plugins', name, *parts)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'wb') as f:
            f.write(data)
    return f"downloaded {v['version_number']}, and its DLLs match the reviewed ones"


core_from = os.path.join(profiles, core, 'BepInEx', 'core')
if not os.path.isfile(os.path.join(core_from, 'BepInEx.Preloader.dll')):
    sys.exit('BepInEx is missing from ' + core)
shutil.copytree(core_from, os.path.join(out, 'core'))
os.makedirs(os.path.join(out, 'config'))  # empty, so every mod starts with its default settings
copied = 0
for name in sorted(needed):
    found = [k for k in ('plugins', 'patchers', 'monomod') if os.path.isdir(os.path.join(src, k, name))]
    if os.path.isdir(os.path.join(reviewed, name)):
        print(name, '|', download(name))
        continue
    # some libraries are only in core, which has already been copied
    if os.path.isdir(os.path.join(src, 'core', name)) and not os.path.isdir(os.path.join(out, 'core', name)):
        shutil.copytree(os.path.join(src, 'core', name), os.path.join(out, 'core', name))
    if not found and not os.path.isdir(os.path.join(out, 'core', name)):
        sys.exit(f"{name}: it isn't in {source}, and it hasn't been reviewed")
    for k in found:
        shutil.copytree(os.path.join(src, k, name), os.path.join(out, k, name))
    copied += 1
    print(name, '| copied from', source)
dlls = sum(n.lower().endswith('.dll') for _, _, names in os.walk(os.path.join(out, 'plugins')) for n in names)
print(f'made {os.path.basename(target)}: {len(needed)} mods ({copied} copied), {dlls} plugin DLLs. Left out on purpose: {", ".join(sorted(LEFT_OUT)) if kind != "alone" else "every other mod"}')
