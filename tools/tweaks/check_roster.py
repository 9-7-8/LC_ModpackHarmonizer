"""Checks roster.json against the decompiled mods in work/src (run tools/list_settings.py first):
every setting it names exists with that section and key, every NicheTweaks patch class, InputUtils action and cached
field exists, and every line has 2+ ways. Exit 1 on any problem."""
import json, os, re, sys, glob

here = os.path.dirname(os.path.abspath(__file__))
# tools/tweaks/this.py: the repo is two folders up. The downloaded and decompiled mods stay in the old Tweaks Harmonizer
# folder next to it (70 MB, not copied); settings.tsv (from list_settings.py) is in our own work/tweaks.
root = os.path.normpath(os.path.join(here, "..", ".."))  # normpath: some paths are near Windows' 260-character limit
old = os.path.normpath(os.path.join(root, "..", "tweaks-harmonizer"))
roster = json.load(open(os.path.join(root, "src", "ModpackHarmonizer", "Tweaks", "roster.json"), encoding="utf-8"))
folder = {"GI": "GeneralImprovements", "NT": "NicheTweaks", "BF": "ButteryFixes", "SB": "ScienceBird_Tweaks", "LF": "LethalFixes",
          "LL": "LCLocalFixes", "MF": "Matty_Fixes", "QC": "QualityCompany",
          "LH": "s1ckboy-LethalHUD", "GIS": "TestAccount666-GoodItemScan", "CQ": "seechela-Configurable_Quota",
          "CDP": "SillySquad-CustomDeathPenalty", "BS": "Hypick-BetterShotgun"}
settings = set()
for line in open(os.path.join(root, "work", "tweaks", "settings.tsv"), encoding="utf-8"):
    mod, sec, key = line.split("\t")[:3]
    settings.add((mod, sec, key))
code = {m: "\n".join(open(f, encoding="utf-8", errors="replace").read() for f in glob.glob(os.path.join(old, "work", "src" if os.path.isdir(os.path.join(old, "work", "src", m)) else "wsrc", m, "**", "*.cs"), recursive=True))
        for m in set(folder.values())}

def has_setting(mod, at):
    sec, key = at.split("|")
    if (mod, sec, key) in settings: return True
    # settings bound through a helper (LethalFixes, Scandals): look for both strings near each other
    return re.search(re.escape('"' + sec + '"') + r'[^;]{0,80}' + re.escape('"' + key + '"'), code[mod]) is not None

problems = 0
def bad(msg):
    global problems; problems += 1; print("PROBLEM:", msg)

ids = set()
for line in roster["lines"]:
    if line["id"] in ids: bad(f"{line['id']}: id used twice")
    ids.add(line["id"])
    if len(line["ways"]) < 2: bad(f"{line['id']}: fewer than 2 ways")
    for w in line["ways"]:
        mod = folder.get(w["mod"])
        if mod is None: bad(f"{line['id']}: unknown mod {w['mod']}"); continue
        for k in ("setting", "enable", "value"):
            if k in w and not has_setting(mod, w[k]): bad(f"{line['id']}: {mod} has no setting {w[k]}")
        if not w.get("builtin") and not any(k in w for k in ("setting", "enable", "value")): bad(f"{line['id']}: {mod} way has no setting and isn't builtin")
        for cls in w.get("patch", []):
            ns, name = cls.rsplit(".", 1)
            if not re.search(r"namespace " + re.escape(ns) + r";[\s\S]*?class " + re.escape(name) + r"\b", code[mod]): bad(f"{line['id']}: {mod} has no class {cls}")
        if "inputAction" in w:
            t, action = w["inputAction"].split("|")
            if f'WithActionId("{action}")' not in code[mod]: bad(f"{line['id']}: {mod} has no input action {action}")
        if "cache" in w:
            field = w["cache"].rsplit(".", 1)[1]
            if not re.search(r"static ButtonControl " + re.escape(field) + ";", code[mod]): bad(f"{line['id']}: {mod} has no field {w['cache']}")

# ---- play nice with our other harmonizers (her words, 2026-12-02) ----
# Kill Enemies Harmonizer: its mods are its own. Firing & Team Wipe Patcher: the settings it lists are its own, and so are
# its single-purpose mods; GeneralImprovements, ScienceBird Tweaks, MoreShipUpgrades and Company R&D do many things,
# so only their listed settings are reserved.
SHARED = {"ShaosilGaming.GeneralImprovements", "ScienceBird.ScienceBirdTweaks", "com.malco.lethalcompany.moreshipupgrades", "nine78.companyrnd"}
reserved_mods, reserved_settings = set(), set()
# the other parts of this mod (they were the other harmonizers)
keh = os.path.join(root, "src", "ModpackHarmonizer", "Kills", "roster.json")
ftwp = os.path.join(root, "src", "ModpackHarmonizer", "Firing", "roster.json")
if os.path.exists(keh):
    for m in json.load(open(keh, encoding="utf-8"))["mods"].values(): reserved_mods.add(m["plugin"])
if os.path.exists(ftwp):
    f = json.load(open(ftwp, encoding="utf-8"))
    plugin_of = {n: m["plugin"] for n, m in f["mods"].items()}
    for m in f["mods"].values():
        if m["plugin"] not in SHARED: reserved_mods.add(m["plugin"])
    def walk(o):
        if isinstance(o, dict):
            if "mod" in o and "settings" in o:
                for st in o["settings"]:
                    if "at" in st: reserved_settings.add((plugin_of.get(o["mod"], o["mod"]), st["at"]))
            for v in o.values(): walk(v)
        elif isinstance(o, list):
            for v in o: walk(v)
    walk(f)
print(f"other harmonizers: {len(reserved_mods)} mods and {len(reserved_settings)} settings are theirs")
for line in roster["lines"]:
    for w in line["ways"]:
        plugin = roster["mods"][w["mod"]]["plugin"]
        if plugin in reserved_mods: bad(f"{line['id']}: {plugin} belongs to another harmonizer")
        for k in ("setting", "enable", "value"):
            if k in w and (plugin, w[k]) in reserved_settings: bad(f"{line['id']}: {plugin} {w[k]} is managed by the Firing & Team Wipe Patcher")

# ---- picks and clashes: every plugin ID, Harmony ID, hook holder and setting they name exists in the decompiled mods ----
guids, harmony_ids, hook_holders = {}, set(), set()
for base in ("src", "wsrc"):
    for m in os.listdir(os.path.join(old, "work", base)):
        for f in glob.glob(os.path.join(old, "work", base, m, "**", "*.cs"), recursive=True):
            t = open(f, encoding="utf-8", errors="replace").read()
            for g in re.findall(r'BepInPlugin\("([^"]+)"', t): guids[g] = (base, m)
            harmony_ids.update(re.findall(r'new Harmony\("([^"]+)"\)', t))
            harmony_ids.update(re.findall(r'CreateAndPatchAll\([^;]*?"([^"]+)"\)', t))
            for ns, cls in re.findall(r'namespace ([\w.]+);[\s\S]*?class (\w+)', t): hook_holders.add(ns + "." + cls)
def known(g, where):
    if g not in guids: bad(f"{where}: no mod has the plugin ID {g}")
for pk in roster.get("picks", []):
    for g in pk.get("when", []) + pk.get("whenAny", []): known(g, "pick " + pk["id"])
    ids = [o["id"] for o in pk["options"]]
    if pk["default"] not in ids: bad(f"pick {pk['id']}: default {pk['default']} isn't an option")
    for o in pk["options"]:
        if "needs" in o: known(o["needs"], "pick " + pk["id"])
        for off in o["off"]:
            if off["owner"] not in harmony_ids: bad(f"pick {pk['id']}: no mod uses the Harmony ID {off['owner']}")
            if "hooks" in off and off["hooks"].split(":")[0] not in hook_holders: bad(f"pick {pk['id']}: no class {off['hooks']}")
for c in roster.get("clashes", []):
    for g in c["of"] + c.get("any", []): known(g, "clash " + c["id"])
    if "unlessPick" in c:
        pid, oid = c["unlessPick"].split("=")
        pk = next((x for x in roster.get("picks", []) if x["id"] == pid), None)
        if pk is None or oid not in [o["id"] for o in pk["options"]]: bad(f"clash {c['id']}: no pick option {c['unlessPick']}")
    if "setting" in c:
        g, sec, key = c["setting"].split("|")
        base, m = guids.get(g, (None, None))
        if m and (m, sec, key) not in settings: bad(f"clash {c['id']}: {m} has no setting {sec}|{key}")
print(f"{len(roster.get('picks', []))} picks and {len(roster.get('clashes', []))} clashes checked")
print(f"{len(roster['lines'])} lines checked, {problems} problem(s)")
sys.exit(1 if problems else 0)
