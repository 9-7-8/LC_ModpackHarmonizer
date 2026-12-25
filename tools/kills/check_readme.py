"""Checks the README against roster.json and tools/versions.json. Run it before each commit.

    python -I tools/check_readme.py

1. Every mod in roster.json has a row in the "Supported mods" table, linked to its Thunderstore page, with the exact version and
   "how it was checked" from versions.json, and every label used is explained.
2. "Our game check" is only allowed for mods versions.json says were in one of our automated game runs (it names the run).
   Nothing is called "tested": that word is kept for human play with two clients over LAN, which hasn't happened yet.
3. LethalConfig (optional) is linked, the multiplayer warning is near the top, and 0.2.0's plans are listed.
4. No private names."""
import json
import os
import re
import sys

sys.stdout.reconfigure(encoding='utf8')
# tools/<part>/this.py: the repo is three folders up
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LINK = 'https://thunderstore.io/c/lethal-company/p/'
LABELS = {'auto': 'Our game check', 'code': 'Code only'}
problems = []


def read(*parts):
    with open(os.path.join(ROOT, *parts), encoding='utf8') as f:
        return f.read()


roster = json.loads(read('src', 'ModpackHarmonizer', 'Kills', 'roster.json'))
versions = json.loads(read('tools', 'kills', 'versions.json'))


def section(title):
    at = readme.find('\n' + title)
    if at < 0:
        problems.append(f'there\'s no "{title}" heading')
        return ''
    end = readme.find('\n### ', at + 4)
    return readme[at:end if end > 0 else None]


def part_of(text, name):
    """This part's slice of the merged README: between <!-- part: NAME --> and <!-- /part: NAME -->. Its own headings are
    one level down (### instead of ##)."""
    start, end = f'<!-- part: {name} -->', f'<!-- /part: {name} -->'
    if start not in text or end not in text:
        problems.append(f'the README has no {start} ... {end}')
        return ''
    return text[text.index(start):text.index(end)]


whole = read('DEVELOPERS.md')
readme = part_of(whole, 'kills')
table = section('### Supported mods')
for label in LABELS.values():
    if f'**{label}**' not in table:
        problems.append(f'"{label}" isn\'t explained under Supported mods')
for key, mod in roster['mods'].items():
    page = mod['page']
    v = versions.get(page)
    if not v:
        problems.append(f'{key}: {page} isn\'t in versions.json')
        continue
    if v['how'] not in LABELS:
        problems.append(f'{page}: versions.json says {v["how"]!r}')
    if v['how'] == 'auto' and not v.get('run'):
        problems.append(f'{page}: "Our game check" needs the run in versions.json')
    rows = [r for r in table.splitlines() if f'{LINK}{page}/)' in r]
    if len(rows) != 1:
        problems.append(f'{key}: {len(rows)} rows for {page} under Supported mods')
        continue
    cells = [c.strip() for c in rows[0].split('|')]
    if cells[2] != v['version']:
        problems.append(f'{page}: the README says version {cells[2]!r}, versions.json {v["version"]!r}')
    if cells[3] != f'**{LABELS.get(v["how"], "?")}**':
        problems.append(f'{page}: the README says {cells[3]!r}, versions.json {v["how"]!r}')
if f'{LINK}AinaVT/LethalConfig/' not in whole:
    problems.append("LethalConfig isn't linked")
if "**This hasn't been tested with more than one player.**" not in whole[:2500]:
    problems.append('the multiplayer warning has to be near the top')
if '0.2.0' not in section('### Planned'):
    problems.append('the plans for 0.2.0 are missing')
for word in ('is' + 'abe', 'ix' + 'ora'):
    for name in ('README.md', 'release/CHANGELOG.md'):
        if word in read(name).lower():
            problems.append(f'{name} has a private name in it')
for p in dict.fromkeys(problems):
    print('PROBLEM:', p)
print(f"{len(roster['mods'])} mods in the roster: " + (f'{len(set(problems))} PROBLEM(S)' if problems else 'ALL GOOD'))
sys.exit(1 if problems else 0)
