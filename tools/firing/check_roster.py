"""Checks roster.json, so a wrong name can't hide a line or change the wrong setting. Run it after every change to the roster.

    python -I tools/check_roster.py <Thunderstore list .json> <folder of config files> <folders of decompiled mods...>

1. The structure: IDs aren't used twice, every mod and line it mentions exists, and every entry has what it needs.
2. Every mod's page is on Thunderstore, and its plugin ID and Harmony name are in its own code or config file.
3. Every setting it uses is in that mod's real config file, with a value it can be set to. If there's no config file, the
   setting's name (and section, if it's known) has to be text in that mod's own code. "?" means the section isn't known yet.
It doesn't check what a setting does. Only reading the code and testing it in the game can do that."""
import json
import os
import re
import sys

sys.stdout.reconfigure(encoding='utf8')
if len(sys.argv) < 4:
    sys.exit(__doc__)
# tools/<part>/this.py: the repo is three folders up
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
listing, config_dir, code_dirs = sys.argv[1], sys.argv[2], sys.argv[3:]
STATUS = {'tested', 'seen', 'read', 'failed', 'blocked'}
# anything else is a typo, and the mod would ignore it without saying so
ALLOWED = {
    'line': {'id', 'when', 'label', 'kind', 'choices', 'by'}, 'choice': {'id', 'text', 'by', 'normal_game'},
    'entry': {'mod', 'status', 'text', 'value', 'unit', 'start', 'set', 'settings', 'and', 'also', 'fix', 'split', 'why'},
    'setting': {'at', 'unit', 'label', 'note', 'guests', 'again', 'needs', 'live', 'rebuild'}, 'and': {'at', 'is', 'not', 'unit', 'text'},
    'mod': {'plugin', 'harmony', 'page', 'off', 'guests'}}
problems, notes, counts = [], [], {'config': 0, 'code': 0}


def no_repeats(pairs):
    keys = [k for k, _ in pairs]
    for k in {k for k in keys if keys.count(k) > 1}:
        problems.append(f'"{k}" is written twice in one place, so the first one is ignored')
    return dict(pairs)


with open(os.path.join(ROOT, 'src', 'ModpackHarmonizer', 'Firing', 'roster.json'), encoding='utf8') as f:
    roster = json.load(f, object_pairs_hook=no_repeats)
mods, lines = roster['mods'], roster['lines']


# ---------------- 1. structure
def entries(line):
    """Every (choice or None, entry) on a line."""
    if line['kind'] == 'choice':
        return [(c, e) for c in line['choices'] for e in c['by']]
    return [(None, e) for e in line['by']]


def only(kind, thing, spot):
    for k in set(thing) - ALLOWED[kind]:
        problems.append(f"{spot}: the mod doesn't use \"{k}\" here")
    if thing.get('guests', 'host') not in ('host', 'synced', 'send') or (kind == 'mod' and thing.get('guests') == 'send'):
        problems.append(f"{spot}: unknown 'guests' {thing['guests']!r}")
    if thing.get('unit', 'percent') not in ('percent', 'fraction'):
        problems.append(f"{spot}: unknown unit {thing['unit']!r}")


for when in ('wipe', 'fired'):
    if roster['normal_game'].get(when) not in ('read', 'seen', 'tested'):
        problems.append(f'normal_game: {when} needs a status')
ids = [x['id'] for x in lines]
for i in {i for i in ids if ids.count(i) > 1}:
    problems.append(f'{i}: this ID is used twice')
choices = {}
used = set()
for line in lines:
    where = line['id']
    only('line', line, where)
    if line['when'] not in ('wipe', 'fired') or not where.startswith(line['when'] + '.'):
        problems.append(f"{where}: 'when' doesn't match its ID")
    if line['kind'] not in ('choice', 'extras') or ('choices' in line) != (line['kind'] == 'choice'):
        problems.append(f"{where}: its kind doesn't match what's in it")
        continue
    if line['kind'] == 'choice':
        names = [c['id'] for c in line['choices']]
        choices[where] = set(names)
        if len(names) != len(set(names)):
            problems.append(f'{where}: a choice ID is used twice')
        if sum(bool(c.get('normal_game')) for c in line['choices']) != 1:
            problems.append(f'{where}: exactly one choice has to be what the normal game does')
        for c in line['choices']:
            only('choice', c, f"{where}.{c['id']}")
            if '{value}' in c['text'] and any(e['status'] != 'blocked' and 'value' not in e and 'why' not in e for e in c['by']):
                problems.append(f"{where}.{c['id']}: {{value}} needs a setting, or a reason it can't have one")
    if not entries(line):
        problems.append(f'{where}: no mod affects it, so it would never be shown')
    for choice, e in entries(line):
        spot = where + (f".{choice['id']}" if choice else '') + ' / ' + e['mod']
        used.add(e['mod'])
        only('entry', e, spot)
        for x in e.get('settings', []):
            only('setting', x, spot)
        for x in e.get('and', []):
            only('and', x, spot)
            if not x.get('text') or ('at' not in x and ({'is', 'not', 'unit'} & set(x) or '{value}' in x['text'])):
                problems.append(f"{spot}: 'and' needs text, and 'at' if it depends on a setting")
        if 'start' in e and 'value' not in e:
            problems.append(f"{spot}: 'start' needs 'value'")
        if e['mod'] not in mods:
            problems.append(f"{spot}: that mod isn't in the list of mods")
        if e.get('status') not in STATUS:
            problems.append(f"{spot}: unknown status {e.get('status')!r}")
        if e.get('status') in ('failed', 'blocked') and not e.get('why'):
            problems.append(f"{spot}: it has to say why it's {e['status']}")
for line in lines:
    for choice, e in entries(line):
        for other, value in e.get('also', {}).items():
            if value not in choices.get(other, set()) or other == line['id']:
                problems.append(f"{line['id']} / {e['mod']}: it says it also affects {other} = {value}, which isn't another line's choice")
            # if one choice also sets another line, that line has to say so too
            elif not any(x['mod'] == e['mod'] and line['id'] in x.get('also', {}) and c['id'] == value
                         for o in lines if o['id'] == other for c, x in entries(o) if c):
                problems.append(f"{line['id']} / {e['mod']}: {other} doesn't say it affects {line['id']} too")
for m in sorted(set(mods) - used):
    problems.append(f"{m}: it's in the list of mods, but no line uses it")
plugins = [m['plugin'] for m in mods.values()]
for p in {p for p in plugins if plugins.count(p) > 1}:
    problems.append(f'{p}: two mods have this plugin ID')

# the mod has to be able to tell a mod's choices apart from its settings
for line in lines:
    if line['kind'] == 'choice':
        seen = {}
        for c, e in entries(line):
            if e['status'] == 'blocked':
                continue
            key = (e['mod'], json.dumps(e.get('set', {}), sort_keys=True))
            if key in seen:
                problems.append(f"{line['id']} / {e['mod']}: {seen[key]} and {c['id']} have the same settings")
            seen[key] = c['id']

# Deciders.cs has to use the same names, and have every mod with a choice that can be used
with open(os.path.join(ROOT, 'src', 'ModpackHarmonizer', 'Firing', 'Deciders.cs'), encoding='utf8') as f:
    deciders = {(w, m): o for w, o, m in re.findall(r'^ +(Died|Fired)\("([^"]+)", "([^"]+)",', f.read(), re.M)}
if len(deciders) < 10:
    problems.append('found too few mods in Deciders.cs: the code has changed, so this check needs updating')
for (w, m), owner in deciders.items():
    if m not in mods or mods[m].get('harmony', mods[m]['plugin']) != owner:
        problems.append(f"Deciders.cs: {m} ({owner}) doesn't match the roster")
for line in lines:
    for c, e in entries(line):
        if c and e['status'] == 'tested' and mods[e['mod']].get('off') != 'tested':
            problems.append(f"{line['id']} / {e['mod']}: it's tested, but switching it off isn't, so it can't be used")
        if c and e['status'] in ('tested', 'seen') and ({'wipe': 'Died', 'fired': 'Fired'}[line['when']], e['mod']) not in deciders:
            problems.append(f"{line['id']} / {e['mod']}: it isn't in Deciders.cs, so it can't be used")

# fixes: the roster and Connections.cs have to list the same ones
with open(os.path.join(ROOT, 'src', 'ModpackHarmonizer', 'Firing', 'Connections.cs'), encoding='utf8') as f:
    connections = f.read()
consts = dict(re.findall(r'const string (\w+) = "([^"]+)"', connections))
in_code = {(o, v, consts.get(b, b), bv) for o, v, b, bv in re.findall(
    r'new RunFirst \{ Owner = "([^"]+)", Version = "([^"]+)", Before = "?([\w.]+)"?, BeforeVersion = "([^"]+)"', connections)}
washing, washing_version = consts.get('Washing'), re.search(r'WashingVersion = "([^"]+)"', connections)
for mod, version in re.findall(r'new LosesGear \{ Mod = "([^"]+)", Version = "([^"]+)"', connections):
    m = mods.get(mod, {})
    in_code.add((m.get('harmony', m.get('plugin')), version, washing, washing_version and washing_version[1]))
if place := re.search(r'const string Rebuyer = "([^"]+)", RebuyerVersion = "([^"]+)"', connections):
    in_code.add((place[1], place[2], None, None))
if not in_code:
    problems.append('found no fixes in Connections.cs: the code has changed, so this check needs updating')
in_roster = set()
for line in lines:
    for choice, e in entries(line):
        if 'fix' in e and e['mod'] in mods:
            fix = e['fix']
            if set(fix) == {'version'}:
                m = mods[e['mod']]
                in_roster.add((m.get('harmony', m['plugin']), fix['version'], None, None))
                continue
            if fix.get('with') not in mods or not fix.get('version') or not fix.get('other'):
                problems.append(f"{line['id']} / {e['mod']}: its fix needs the other mod and both versions")
                continue
            m = mods[e['mod']]
            in_roster.add((m.get('harmony', m['plugin']), fix['version'], mods[fix['with']]['plugin'], fix['other']))
for x in sorted(in_roster - in_code, key=str):
    problems.append(f"the roster has a fix that isn't in Connections.cs: {x}")
for x in sorted(in_code - in_roster, key=str):
    problems.append(f"Connections.cs has a fix that isn't in the roster: {x}")

# what can be chosen separately has to match Splitting.cs
with open(os.path.join(ROOT, 'src', 'ModpackHarmonizer', 'Firing', 'Splitting.cs'), encoding='utf8') as f:
    splitting = f.read()
owner = re.search(r'const string Owner = "([^"]+)", Version = "([^"]+)"', splitting)
in_code = {(x, owner[1], owner[2]) for x in re.findall(r'(?:Scrap|Gear|Furniture|Suits|Upgrades) = "(fired\.\w+)"', splitting)} if owner else set()
if len(in_code) != 5:
    problems.append('found the wrong number of lines in Splitting.cs: the code has changed, so this check needs updating')
in_roster = set()
for line in lines:
    for choice, e in entries(line):
        if 'split' in e:
            m = mods[e['mod']]
            in_roster.add((line['id'], m.get('harmony', m['plugin']), e['split'].get('version')))
            if not {c['id'] for c in line['choices']} >= {'kept', 'lost'} or choice['id'] != 'kept' or ('only' in e['split']) == (line['id'] in ('fired.scrap', 'fired.gear')):
                problems.append(f"{line['id']}: Splitting.cs only knows 'kept' and 'lost', and only furniture, suits and upgrades need 'only'")
            for t in set(e['split'].get('tested', [])) - {'normal game'} - {d for w, d in deciders if w == 'Fired'}:
                problems.append(f"{line['id']}: {t} can't decide this event")
for x in sorted(in_roster ^ in_code):
    problems.append(f'what can be chosen separately is different in the roster and Splitting.cs: {x}')

# ---------------- 2. names and pages
with open(listing, encoding='utf8') as f:
    pages = {p['package_url'].split('/p/')[1].strip('/') for p in json.load(f)}


def read(path):
    with open(path, encoding='utf8', errors='replace') as f:
        return f.read()


configs = {}
for root, dirs, names in os.walk(config_dir):
    dirs[:] = [d for d in dirs if 'backups' not in d.lower()]
    for n in names:
        if n.lower().endswith('.cfg'):
            configs[n[:-4].lower()] = os.path.join(root, n)

code = {}
for d in code_dirs:
    for n in os.listdir(d):
        if n.endswith('.cs'):
            text = read(os.path.join(d, n))
            for guid in set(re.findall(r'BepInPlugin\("([^"]+)"', text)):
                code.setdefault(guid, []).append((n[:-3], text))


def code_for(m):
    """The mod's own code. Some mods share a plugin ID, so its Thunderstore name decides if there's more than one."""
    found = code.get(m['plugin'], [])
    want = m['page'].replace('/', '-').lower()
    return [t for n, t in found if n.lower() == want] if len(found) > 1 else [t for _, t in found]


for name, m in mods.items():
    only('mod', m, name)
    if set(m) - {'plugin', 'harmony', 'page', 'off', 'guests'} or m.get('off', 'tested') != 'tested':
        problems.append(f"{name}: the mod doesn't use something in its list")
    if 'off' in m and not any(d == name for _, d in deciders):
        problems.append(f"{name}: it has 'off', but it isn't in Deciders.cs")
    if m['page'] not in pages:
        problems.append(f"{name}: {m['page']} isn't on Thunderstore")
    has_config = m['plugin'].lower() in configs
    texts = code_for(m)
    if not has_config and not texts:
        problems.append(f"{name}: no config file or code with the plugin ID {m['plugin']}")
    if 'harmony' in m and not any(f'"{m["harmony"]}"' in t for t in texts):
        problems.append(f"{name}: its Harmony name {m['harmony']} isn't in its code")


# ---------------- 3. settings
def settings(path):
    section, kind, allowed, out = '', '', '', {}
    for line in read(path).splitlines():
        line = line.strip()
        if m := re.match(r'\[(.+)\]$', line):
            section = m.group(1)
        elif line.startswith('# Setting type:'):
            kind = line.split(':', 1)[1].strip()
        elif line.startswith('# Acceptable value'):
            allowed = line.split(':', 1)[1].strip()
        elif not line.startswith('#') and ' =' in line:
            out[(section, line.partition(' =')[0].strip())] = (kind, allowed)
            kind = allowed = ''
    return out


def can_be(value, kind, allowed):
    if kind == 'Boolean':
        return value in ('true', 'false')
    if kind in ('Int32', 'Single', 'Double'):
        try:
            n = float(value)
        except ValueError:
            return False
        if kind == 'Int32' and n != int(n):
            return False
        limits = re.match(r'From (\S+) to (\S+)', allowed)
        return not limits or float(limits.group(1)) <= n <= float(limits.group(2))
    return not allowed or value in [x.strip() for x in allowed.split(',')]


cache = {}


def check(spot, mod, at, value=None):
    if at.count('|') != 1:
        problems.append(f'{spot}: "{at}" has to be section|setting')
        return
    section, key = at.split('|')
    m = mods[mod]
    path = configs.get(m['plugin'].lower())
    if path:
        real = cache.setdefault(path, settings(path))
        found = [k for k in real if k[1] == key and section in ('?', k[0])]
        if len(found) != 1:
            problems.append(f'{spot}: "{at}" is in its config file {len(found)} times, not once')
            return
        if section == '?':
            problems.append(f'{spot}: the section for "{key}" is known now: {found[0][0]}')
        kind, allowed = real[found[0]]
        if value is not None and not can_be(value, kind, allowed):
            problems.append(f'{spot}: {key} ({kind} {allowed}) can\'t be "{value}"')
        counts['config'] += 1
        return
    texts = code_for(m)
    if not any(f'"{key}"' in t and (section == '?' or f'"{section}"' in t) for t in texts):
        problems.append(f'{spot}: "{at}" isn\'t in its code')
        return
    if section == '?':
        notes.append(f'{mod}: the section for "{key}" isn\'t known yet')
    if value is not None and value not in ('true', 'false') and not re.fullmatch(r'-?\d+(\.\d+)?', value) \
            and not any(re.search(rf'\b{re.escape(value)}\b', t) for t in texts):
        problems.append(f'{spot}: "{value}" isn\'t in its code')
    counts['code'] += 1


for line in lines:
    for choice, e in entries(line):
        if e['mod'] not in mods:
            continue
        spot = line['id'] + (f".{choice['id']}" if choice else '') + ' / ' + e['mod']
        for at, value in e.get('set', {}).items():
            check(spot, e['mod'], at, value)
        for x in e.get('and', []):
            if 'at' in x:
                check(spot, e['mod'], x['at'], x.get('is', x.get('not')))
        if 'start' in e:
            check(spot, e['mod'], e['value'], e['start'])
        for s in e.get('settings', []):
            check(spot, e['mod'], s['at'])
            for part in s.get('again', '').split('|') if 'again' in s else []:
                if not any(re.search(rf'\b{re.escape(part)}\b', t) for t in code_for(mods[e['mod']])):
                    problems.append(f"{spot}: {part} isn't in its code")
        if 'value' in e:
            check(spot, e['mod'], e['value'])

for n in sorted(set(notes)):
    print('note:', n)
for p in problems:
    print('PROBLEM:', p)
by_when = {w: sum(x['when'] == w for x in lines) for w in ('wipe', 'fired')}
by_status = {s: sum(e['status'] == s for x in lines for _, e in entries(x)) for s in ('tested', 'seen', 'read', 'failed', 'blocked')}
print(f"{len(lines)} lines ({by_when['wipe']} team wipe, {by_when['fired']} fired), {sum(len(c) for c in choices.values())} choices, {len(mods)} mods. Entries: "
      + ', '.join(f'{n} {s}' for s, n in by_status.items()))
print(f"setting names checked: {counts['config']} against real config files, {counts['code']} against code")
print(f'{len(problems)} PROBLEM(S)' if problems else 'ALL GOOD')
sys.exit(1 if problems else 0)
