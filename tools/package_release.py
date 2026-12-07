"""python -I tools/package_release.py [--check]
Builds release/Modpack_Harmonizer-<version>.zip, laid out like a Thunderstore package so mod managers can import it. It holds the
plugin (BepInEx/plugins) and the startup part's preloader (BepInEx/patchers), which must be the same version.
It's only for a GitHub release (the owner's decision, 2026-12-02: "Merge, GitHub only"; nothing goes to Thunderstore). It never
posts anything. Build the mod first:
dotnet build -c Release src/ModpackHarmonizer
dotnet build -c Release src/ModpackHarmonizer.Preloader
and package the DLL that passed the checks (don't build again after them). The Release DLL must hold no test code: this checks
its types and decompiled code with ilspycmd. With --check it stops before making the zip.

The page in the zip is release/README.md (the player page), with badges added. The root README.md is the developer documentation."""
import glob
import json
import os
import re
import struct
import subprocess
import sys
import zipfile

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NAME = 'Modpack_Harmonizer'
# the public GitHub repo
REPO = 'https://github.com/9-7-8/LC_ModpackHarmonizer'
WARNING = "**This hasn't been tested with more than one player.**"
# test code that must never be in a release build. Class names first (Runner is each part's own coroutine host, not test code)...
TEST_CLASSES = r'Test|Driver|Harness|Smoke'
# ...then the decompiled code: the firing part's game test (its flags, messages and the helpers only it uses, all #if DEBUG),
# and the Modpack Builder smoke test's flags, which the other parts' game checks used
TEST_CODE = r'SelfTest|TestLog|self-test|--ftwp-|ForgetLikeACrash|IsChange|\bDifference\(|\bGuestSettings\.Count\b|--mb-|mb-kill|mb-smoke'


def at(*parts):
    return os.path.join(R, *parts)


def read(*parts):
    with open(at(*parts), encoding='utf8') as f:
        return f.read()


def need(ok, why):
    if not ok:
        sys.exit('NOT PACKAGED: ' + why)


src = at('src', 'ModpackHarmonizer')
version = re.search(r'<Version>([0-9.]+)</Version>', read('src', 'ModpackHarmonizer', 'ModpackHarmonizer.csproj')).group(1)
need(f'Version = "{version}"' in read('src', 'ModpackHarmonizer', 'HarmonizerPlugin.cs'), 'HarmonizerPlugin.cs has another version')
need(re.search(rf'^## {re.escape(version)}$', read('release', 'CHANGELOG.md'), re.M), 'no changelog entry for ' + version)
# on by default (her rule: a mod must do something once installed)
need('c.Bind(Plugin.Section("General"), "Enabled", true,' in read('src', 'ModpackHarmonizer', 'Firing', 'Settings.cs'), "the firing part is off by default")
need('c.Bind(Plugin.Section("General"), "Enabled", true,' in read('src', 'ModpackHarmonizer', 'Kills', 'Settings.cs'), "the kills part is off by default")
for check in (('tools', 'firing', 'check_readme.py'), ('tools', 'kills', 'check_readme.py')):
    r = subprocess.run([sys.executable, '-I', at(*check)], capture_output=True, text=True, encoding='utf8')
    need(r.returncode == 0, '/'.join(check) + ' failed:\n' + r.stdout)

readme = read('README.md')
need(WARNING in readme[:2500], 'the multiplayer warning has to be near the top of the README')
# the zip gets the player page, release/README.md; the root README is the developer documentation on GitHub
store = read('release', 'README.md')
need(store.startswith('# Modpack Harmonizer\n\n'), 'release/README.md starts differently')
need("hasn't been tested with more than one player" in store and 'automated' in store, 'release/README.md needs its honest Testing note (not tested by players; only automated runs)')
style = 'style=flat-square&labelColor=1d1f24'
badges = '\n'.join((
    f'![Lethal Company: v81](https://img.shields.io/badge/Lethal%20Company-v81-3f9b57?{style})',
    f'![players: not tested by hand yet](https://img.shields.io/badge/players-not%20tested%20by%20hand%20yet-c9822b?{style})',
    f'[![needs: BepInEx 5](https://img.shields.io/badge/needs-BepInEx%205-3f9b57?{style})](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/)',
    f'[![licence: GPL-3.0](https://img.shields.io/badge/licence-GPL--3.0-3f9b57?{style})](https://www.gnu.org/licenses/gpl-3.0.html)'))
page = store.replace('# Modpack Harmonizer\n\n', f'# Modpack Harmonizer\n\n{badges}\n\n', 1)

manifest = {
    'name': NAME,
    'version_number': version,
    'website_url': REPO,
    'description': "For modpacks: makes firing and team-wipe mods, kill-enemy mods and small tweak mods work together, and gives everyone the same suit IDs with More Suits. Does nothing on its own. Replaces our three older harmonizers.",
    'dependencies': ['BepInEx-BepInExPack-5.4.2305', 'WhiteSpike-Interactive_Terminal_API-1.3.3'],
}
need(len(manifest['description']) <= 250, f"the description has {len(manifest['description'])} characters")
with open(at('release', 'icon.png'), 'rb') as f:
    need(struct.unpack('>II', f.read(24)[16:24]) == (256, 256), 'the icon must be 256x256')

dll = os.path.join(src, 'bin', 'Release', 'netstandard2.1', 'ModpackHarmonizer.dll')
given = '--dll' in sys.argv  # --dll <path>: check that DLL for test code instead (with --check; never packaged)
if given:
    dll = sys.argv[sys.argv.index('--dll') + 1]
    need('--check' in sys.argv, '--dll only works with --check')
need(os.path.exists(dll), 'build it first: dotnet build -c Release src/ModpackHarmonizer')
pre_src = at('src', 'ModpackHarmonizer.Preloader')
pre_dll = os.path.join(pre_src, 'bin', 'Release', 'netstandard2.1', 'ModpackHarmonizer.Preloader.dll')
need(f'<Version>{version}</Version>' in read('src', 'ModpackHarmonizer.Preloader', 'ModpackHarmonizer.Preloader.csproj'), 'the preloader has another version')
need(given or os.path.exists(pre_dll), 'build it first: dotnet build -c Release src/ModpackHarmonizer.Preloader')
for f in ([] if given else glob.glob(os.path.join(pre_src, '*.cs')) + [os.path.join(pre_src, 'ModpackHarmonizer.Preloader.csproj')]):
    need(os.path.getmtime(pre_dll) >= os.path.getmtime(f), f'build the preloader again: {os.path.basename(f)} is newer than its DLL')
for f in ([] if given else glob.glob(os.path.join(src, '**', '*.cs'), recursive=True) + glob.glob(os.path.join(src, '**', '*.json'), recursive=True) + [os.path.join(src, 'ModpackHarmonizer.csproj')]):
    if os.sep + 'bin' + os.sep in f or os.sep + 'obj' + os.sep in f:
        continue
    need(os.path.getmtime(dll) >= os.path.getmtime(f), f'build again: {os.path.relpath(f, src)} is newer than the DLL')

# no test harness, self-test or test-driver code in a release (her rule, 2026-12-02)
types = subprocess.run(['ilspycmd', '-l', 'c', dll], capture_output=True, text=True, encoding='utf8')
need(types.returncode == 0, 'ilspycmd failed: ' + types.stderr[-300:])
classes = [t[6:] for t in types.stdout.splitlines() if t.startswith('Class ')]
need(len(classes) > 10 and 'ModpackHarmonizer.HarmonizerPlugin' in classes, 'ilspycmd listed no classes')
test_types = [t for t in classes if re.search(TEST_CLASSES, t)]
need(not test_types, 'test code in the release DLL: ' + ', '.join(test_types))
code = subprocess.run(['ilspycmd', dll], capture_output=True, text=True, encoding='utf8', errors='replace')   # ilspycmd writes some string literals in the console code page (Lethal Casino's bet text)
need(code.returncode == 0 and 'class HarmonizerPlugin' in code.stdout, 'ilspycmd could not decompile the DLL: ' + code.stderr[-300:])
found = sorted(set(re.findall(TEST_CODE, code.stdout)))
need(not found, 'test code in the release DLL: ' + ', '.join(found))
if not given:
    pre = subprocess.run(['ilspycmd', pre_dll], capture_output=True, text=True, encoding='utf8')
    need(pre.returncode == 0 and 'class StartupFix' in pre.stdout, 'ilspycmd could not decompile the preloader: ' + pre.stderr[-300:])
    found = sorted(set(re.findall(TEST_CLASSES + '|' + TEST_CODE, pre.stdout)))
    need(not found, 'test code in the preloader DLL: ' + ', '.join(found))
print(f'  {len(classes)} classes in the DLL, none for tests, and no test code in its decompiled code')
# every setting key must be one BepInEx accepts, or its part never starts (0.1.20's Quota part: an apostrophe)
names = subprocess.run([sys.executable, '-I', at('tools', 'check_config_names.py')], capture_output=True, text=True, encoding='utf8')
need(names.returncode == 0, 'a setting name BepInEx refuses: ' + names.stdout[-500:])
print('  every setting key is one BepInEx accepts')
if '--check' in sys.argv:  # stop before making the zip
    sys.exit(0)

out = at('release', f'{NAME}-{version}.zip')
inside = 'BepInEx/plugins/ModpackHarmonizer/ModpackHarmonizer.dll'
inside_pre = 'BepInEx/patchers/ModpackHarmonizer/ModpackHarmonizer.Preloader.dll'
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('manifest.json', json.dumps(manifest, indent=2))
    z.writestr('README.md', page)
    z.write(at('release', 'icon.png'), 'icon.png')
    z.write(at('release', 'CHANGELOG.md'), 'CHANGELOG.md')
    z.write(at('LICENSE'), 'LICENSE')
    z.write(dll, inside)
    z.write(pre_dll, inside_pre)
problems = []
with zipfile.ZipFile(out) as z:
    if set(z.namelist()) != {'manifest.json', 'README.md', 'icon.png', 'CHANGELOG.md', 'LICENSE', inside, inside_pre}:
        problems.append(f'the wrong files are in it: {z.namelist()}')  # nothing from the game or other mods
    for i in z.infolist():
        data = z.read(i).lower()
        for word in ('is' + 'abe', 'ix' + 'ora'):
            if word.encode() in data or word.encode('utf-16-le') in data:
                problems.append(f'{i.filename} has a private name in it')
        print('  ', i.filename, i.file_size)
if problems:
    os.remove(out)
    need(False, '; '.join(problems))
print(f"PACKAGE {out} ({os.path.getsize(out) // 1024} KB). The description has {len(manifest['description'])} characters, and there are no private names")
