"""Lists every config setting a tweak mod binds, from its decompiled code in ../tweaks-harmonizer/work/src/<mod> and wsrc/<mod>
(the old Tweaks Harmonizer folder; 70 MB, so not copied). Output: work/tweaks/settings.tsv (mod, section, key, type, default, description). Sections or keys that are
variables are shown as {name}; read those by hand."""
import re, os, sys, glob

HERE = os.path.dirname(os.path.abspath(__file__))
ROOTS = [os.path.normpath(os.path.join(HERE, "..", "..", "..", "tweaks-harmonizer", "work", d)) for d in ("src", "wsrc")]  # normpath: some paths are near Windows' 260-character limit
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "work", "tweaks"))
BIND = re.compile(r'\.Bind(?:<([\w\.\[\]]+)>)?\(\s*(?:new ConfigDefinition\()?\s*("(?:[^"\\]|\\.)*"|[\w\.]+)\s*,\s*("(?:[^"\\]|\\.)*"|[\w\.]+)\)?\s*,\s*([^,]+?)\s*,\s*(?:new ConfigDescription\()?\s*("(?:[^"\\]|\\.)*"|[\w\.]+)?', re.S)

def consts(text):
    return dict(re.findall(r'const string (\w+) = ("(?:[^"\\]|\\.)*");', text))

out = []
for base, mod in sorted((r, m) for r in ROOTS if os.path.isdir(r) for m in os.listdir(r)):
    files = glob.glob(os.path.join(base, mod, "**", "*.cs"), recursive=True)
    allc = {}
    texts = []
    for f in files:
        t = open(f, encoding="utf-8", errors="replace").read(); texts.append(t); allc.update(consts(t))
    for t in texts:
        for m in BIND.finditer(t):
            typ, sec, key, default, desc = m.groups()
            fix = lambda s: (allc.get(s.split(".")[-1], "{" + s + "}") if s and not s.startswith('"') else s or "").strip('"')
            out.append([mod, fix(sec), fix(key), typ or "?", default.strip()[:60], fix(desc)[:160].replace("\t", " ").replace("\n", " ")])
os.makedirs(OUT, exist_ok=True)
with open(os.path.join(OUT, "settings.tsv"), "w", encoding="utf-8") as f:
    for r in out: f.write("\t".join(r) + "\n")
import collections
for k, v in collections.Counter(r[0] for r in out).items(): print(v, k)
