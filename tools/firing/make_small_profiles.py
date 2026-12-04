"""python -I tools/firing/make_small_profiles.py
Makes the three test profiles make_test_profile.py doesn't: FTWP-More (FTWP-All plus Lethal Company Enhancer, ConfigurableWipe and
DontLoseAllScrap), FTWP-One (NoDeathDespawn and KeepFurniture) and FTWP-Two (NoDeathDespawn, Lethal Company Enhancer, KeepUnlocks,
and CSync with FixPluginTypesSerialization, which Enhancer needs). Mods come from FTWP-All and FTWP-Alone (make those first) and
from work/firing/ext (the read copies fetch_mods.py made). Never replaces a profile that's already there."""
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
EXT = os.path.join(HERE, '..', '..', 'work', 'firing', 'ext')
ROOT = os.path.join(os.environ['APPDATA'], 'Thunderstore Mod Manager', 'DataFolder', 'LethalCompany', 'profiles')
ALL, ALONE = os.path.join(ROOT, 'FTWP-All', 'BepInEx'), os.path.join(ROOT, 'FTWP-Alone', 'BepInEx')
NEW_THREE = ['Mom_Llama-Lethal_Company_Enhancer', 'Exund-ConfigurableWipe', 'Jacobmpp-DontLoseAllScrap']


def from_ext(out, name):
    """Lays a downloaded mod out as the mod manager does: plugins/<name>/..., its DLLs and nothing to run besides."""
    dst = os.path.join(out, 'plugins', name)
    src = os.path.join(EXT, name)
    for root, _, files in os.walk(src):
        rel = os.path.relpath(root, src)
        parts = [] if rel == '.' else rel.split(os.sep)
        if parts and parts[0].lower() == 'plugins':
            parts = parts[1:]
        os.makedirs(os.path.join(dst, *parts), exist_ok=True)
        for f in files:
            shutil.copy2(os.path.join(root, f), os.path.join(dst, *parts, f))


def from_profile(out, base, name):
    for kind in ('plugins', 'patchers'):
        s = os.path.join(base, kind, name)
        if os.path.isdir(s):
            shutil.copytree(s, os.path.join(out, kind, name))


def make(profile, base, from_all, extra):
    target = os.path.join(ROOT, profile)
    if os.path.exists(target):
        print(profile, 'already exists: not changed')
        return
    out = os.path.join(target, 'BepInEx')
    shutil.copytree(base, out, ignore=shutil.ignore_patterns('config', 'LogOutput.log*', 'FiringTeamWipe-selftest.txt'))
    os.makedirs(os.path.join(out, 'config'), exist_ok=True)
    for n in from_all:
        from_profile(out, ALL, n)
    for n in extra:
        from_ext(out, n)
    print('made', profile, '|', ', '.join(sorted(os.listdir(os.path.join(out, 'plugins')))))


for p in (ALL, ALONE):
    if not os.path.isdir(p):
        sys.exit('make FTWP-All and FTWP-Alone first')
make('FTWP-More', ALL, [], NEW_THREE)
make('FTWP-One', ALONE, ['RaspberryProgramming-NoDeathDespawn', 'PixL-KeepFurniture'], [])
make('FTWP-Two', ALONE, ['RaspberryProgramming-NoDeathDespawn', 'ButteryStancakes-KeepUnlocks', 'Sigurd-CSync', 'Evaisa-FixPluginTypesSerialization'],
     ['Mom_Llama-Lethal_Company_Enhancer'])
