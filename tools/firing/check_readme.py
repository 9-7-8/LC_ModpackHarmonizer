"""Checks that the README links to every mod we support, and matches the roster. Run it before each commit.

    python -I tools/check_readme.py [Thunderstore list .json]

1. Every mod in roster.json, and every mod this one needs, is linked.
2. How each mod was checked (in versions.json) matches the roster: it's only "In game" if every choice for it is tested, and
   "Partly in game" if only some are. Those two need real game tests, so add them by hand for mods without choices.
3. Every fix is in the fixes section, with both versions. Every mod that can be split up and every mod whose settings are sent
   to guests is in its section, and every mod whose choices are all blocked is in the section for mods that can't be used.
4. Every mod in the roster has a version in tools/versions.json, and every table row in the choices and "can't be used" sections
   shows it, and how the mod was checked. Every label is explained. The other mods in the tests are all listed with theirs, and so are the mods this one needs.
With Thunderstore's list, it also checks that every mod link is real, and that deprecated mods are marked."""
import json
import os
import re
import sys

sys.stdout.reconfigure(encoding='utf8')
# tools/<part>/this.py: the repo is three folders up
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LINK = 'https://thunderstore.io/c/lethal-company/p/'
# mods that aren't in the roster -> their pages
NEEDED = {'WhiteSpike.InteractiveTerminalAPI': 'WhiteSpike/Interactive_Terminal_API'}
OPTIONAL = {'ainavt.lc.lethalconfig': 'AinaVT/LethalConfig'}   # soft dependencies: the README links them; no tested version required
# this part's headings in the merged README (one level down)
CHOICES, FIXES, SPLIT, GUESTS, BROKEN = '### Choices', '### Fixes', '### Separate choices', '### Settings for guests', "### Mods that can't be used"
problems = []


def read(*parts):
    with open(os.path.join(ROOT, *parts), encoding='utf8') as f:
        return f.read()


def section(title, text=None):
    """That heading's text, up to the next heading of the same size (in this part, unless text is given)."""
    text = readme if text is None else text
    level = title.split(' ')[0]
    at = text.find('\n' + title)
    if at < 0:
        problems.append(f'there\'s no "{title}" heading')
        return ''
    end = text.find('\n' + level + ' ', at + 4)
    return text[at:end if end > 0 else None]


def part_of(text, name):
    """This part's slice of the merged README: between <!-- part: NAME --> and <!-- /part: NAME -->. Its own headings are
    one level down (### instead of ##)."""
    start, end = f'<!-- part: {name} -->', f'<!-- /part: {name} -->'
    if start not in text or end not in text:
        problems.append(f'the README has no {start} ... {end}')
        return ''
    return text[text.index(start):text.index(end)]


def has(text, mod):
    return f"{LINK}{mods[mod]['page']}/" in text


whole = read('DEVELOPERS.md')
readme = part_of(whole, 'firing')
roster = json.loads(read('src', 'ModpackHarmonizer', 'Firing', 'roster.json'))
mods, lines = roster['mods'], roster['lines']
linked = set(re.findall(re.escape(LINK) + r'([^/)\s]+/[^/)\s]+)/', whole))
entries = [(line, e) for line in lines for e in (line['by'] if line['kind'] == 'extras' else [e for c in line['choices'] for e in c['by']])]

# 1
for name, m in mods.items():
    if m['page'] not in linked:
        problems.append(f"{name}: the README doesn't link to {m['page']}")
plugin = read('src', 'ModpackHarmonizer', 'HarmonizerPlugin.cs')
needed = set(re.findall(r'BepInDependency\("([^"]+)"\)', plugin))
optional = set(re.findall(r'BepInDependency\("([^"]+)", BepInDependency\.DependencyFlags\.SoftDependency\)', plugin))
if needed != set(NEEDED):
    problems.append(f'the mods it needs have changed: {sorted(needed ^ set(NEEDED))}')
# the merged mod also loads after every other part's supported mods, so only LethalConfig has to be there
if not set(OPTIONAL) <= optional:
    problems.append(f'its optional mods have changed: {sorted(set(OPTIONAL) - optional)}')
for page in OPTIONAL.values():
    if page not in linked:
        problems.append(f"the README doesn't link to {page}")
for page in NEEDED.values():
    if page not in linked:
        problems.append(f"the README doesn't link to {page}")

# 2
choices = {name: [e['status'] for line, e in entries if line['kind'] == 'choice' and e['mod'] == name] for name in mods}
tested = {name for name, all_of_them in choices.items() if 'tested' in all_of_them}
versions = json.loads(read('tools', 'firing', 'versions.json'))
how = {name: versions.get(m['page'], {}).get('how') for name, m in mods.items()}
for name, statuses in choices.items():
    if statuses and all(x == 'tested' for x in statuses):
        allowed = ('game',)
    elif 'tested' in statuses:
        allowed = ('part',)
    elif statuses and all(x == 'blocked' for x in statuses):
        allowed = ('broke', 'early', 'scan', 'code')
    elif statuses and mods[name].get('off') != 'tested':
        allowed = ('installed', 'scan', 'code')  # it can't be picked or switched off
    else:
        allowed = ('part', 'installed', 'scan', 'code')
    if how[name] not in allowed:
        problems.append(f"{name}: versions.json says {how[name]!r}, but the roster only allows {', '.join(allowed)}")

# 3
fixes = section(FIXES)
for line, e in entries:
    name = e['mod']
    if 'fix' in e:
        fix = e['fix']
        for row in [[r for r in fixes.splitlines() if has(r, name) and fix['version'] in r
                     and ('with' not in fix or (has(r, fix['with']) and fix['other'] in r))]]:
            if not row:
                problems.append(f"{name}: its fix ({', '.join(str(v) for v in fix.values())}) isn't under {FIXES}, with both versions")
    if 'split' in e and not has(section(SPLIT), name):
        problems.append(f"{name}: it can be split up, but it isn't under {SPLIT}")
    if any(s.get('guests') == 'send' for s in e.get('settings', [])) and not has(section(GUESTS), name):
        problems.append(f"{name}: its settings are sent to guests, but it isn't under {GUESTS}")
for name in mods:
    if all(e['status'] == 'blocked' for _, e in entries if e['mod'] == name) and not has(section(BROKEN), name):
        problems.append(f"{name}: it's always blocked, but it isn't under {BROKEN}")

# 4
LABELS = {'game': 'In game', 'part': 'Partly in game', 'broke': 'In game (it broke)', 'installed': 'Installed only',
          'early': 'Early tests only', 'scan': 'Code and scan', 'code': 'Code only'}
for label in LABELS.values():
    if f'\n| **{label}** | ' not in section(CHOICES):
        problems.append(f'the README doesn\'t say what "{label}" means')
for name, m in mods.items():
    if how[name] not in LABELS:
        problems.append(f"{name}: versions.json doesn't say how {m['page']} was checked")
shown = set()
for title in (CHOICES, BROKEN):
    for row in section(title).splitlines():
        cells = [c.strip() for c in row.split('|')]
        pages = re.findall(re.escape(LINK) + r'([^/)\s]+/[^/)\s]+)/', cells[1]) if len(cells) > 2 else []
        if pages:
            known = [versions.get(p, {'version': '?', 'how': '?'}) for p in pages]
            want = '; '.join(dict.fromkeys(v['version'] for v in known))
            label = '; '.join(dict.fromkeys(f"**{LABELS.get(v['how'], '?')}**" for v in known))
            shown.update(pages)
            if cells[2] != want:
                problems.append(f"{pages[0]}: the README says its version is {cells[2]!r}, but it's {want!r}")
            if cells[3] != label:
                problems.append(f"{pages[0]}: the README says {cells[3]!r}, but it was checked as {label!r}")
for name, m in mods.items():
    if m['page'] not in shown:
        problems.append(f"{name}: its version isn't in a table")
others = section('### Other mods in the tests').splitlines()
for page, v in versions.items():
    if v['how'] == 'also' and not any(f'{LINK}{page}/) {v["version"]}' == row.split('](', 1)[-1] for row in others):
        problems.append(f"{page}: it isn't listed as {v['version']} under Other mods in the tests")
for page in NEEDED.values():
    if f"{LINK}{page}/) (tested with {versions[page]['version']})" not in section('## What it needs', whole):
        problems.append(f"{page}: the version we tested isn't under What it needs")

if len(sys.argv) > 1:
    with open(sys.argv[1], encoding='utf8') as f:
        real = {p['package_url'].split('/p/')[1].strip('/'): p for p in json.load(f)}
    for page in sorted(linked):
        if page not in real:
            problems.append(f"{page} isn't on Thunderstore")
            continue
        newest = real[page]['versions'][0]['version_number']
        if page in versions and versions[page]['version'] != newest:
            print(f"note: {page} {newest} is out, but we used {versions[page]['version']}")
        if real[page]['is_deprecated'] and not any(page + '/' in row and 'deprecated' in row for row in whole.splitlines()):
            problems.append(f"{page} is deprecated, but the README doesn't say so")
    print('links checked against Thunderstore:', len(linked))

for p in dict.fromkeys(problems):
    print('PROBLEM:', p)
print(f'{len(mods)} mods in the roster, {len(tested)} with tested choices, {len(linked)} linked: '
      + (f'{len(set(problems))} PROBLEM(S)' if problems else 'ALL GOOD'))
sys.exit(1 if problems else 0)
