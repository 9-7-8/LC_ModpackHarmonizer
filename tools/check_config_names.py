"""Fail if any BepInEx setting key in the source uses a character BepInEx refuses.

BepInEx's ConfigDefinition throws for = \\n \\t \\ " ' [ ] in section and key names, and the part
that binds it then fails to start (0.1.20's Quota part: an apostrophe in "quota's").
Sections already go through Part.SectionName, which strips those characters; keys don't, so this
checks the key (second argument) of every .Bind(...) / new ConfigDefinition(...) call.

    python -I tools/check_config_names.py        # exit 1 and list offenders if any
"""
import pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent / "src"
BAD = set('=\n\t\\"\'[]')
CALL = re.compile(r'\.Bind(?:<[^>()]*>)?\(|new\s+ConfigDefinition\(')
STR = re.compile(r'@?"((?:[^"\\]|\\.)*)"')


def args_of(text, start):
    """Top-level comma-separated arguments of the call whose '(' is at text[start-1]."""
    depth, cur, out, i, in_str = 1, [], [], start, False
    while i < len(text) and depth:
        c = text[i]
        if in_str:
            cur.append(c)
            if c == "\\":
                cur.append(text[i + 1]); i += 1
            elif c == '"':
                in_str = False
        elif c == '"':
            in_str = True; cur.append(c)
        elif c in "([{":
            depth += 1; cur.append(c)
        elif c in ")]}":
            depth -= 1
            if depth: cur.append(c)
        elif c == "," and depth == 1:
            out.append("".join(cur)); cur = []
        else:
            cur.append(c)
        i += 1
    out.append("".join(cur))
    return out


def unescape(s):
    return s.encode("utf-8").decode("unicode_escape") if "\\" in s else s


def main():
    bad = []
    for f in ROOT.rglob("*.cs"):
        if "obj" in f.parts or "bin" in f.parts:
            continue
        text = f.read_text(encoding="utf-8")
        for m in CALL.finditer(text):
            a = args_of(text, m.end())
            if len(a) < 2:
                continue
            key = a[1].strip()
            lit = STR.fullmatch(key)
            if not lit:
                continue  # key built at runtime: checked by Part.SectionName-style code, not here
            val = unescape(lit.group(1))
            hit = sorted(set(val) & BAD)
            if hit:
                line = text.count("\n", 0, m.start()) + 1
                bad.append(f"{f.relative_to(ROOT)}:{line}: key {val!r} has {hit!r}")
    for b in bad:
        print(b)
    print(f"config key check: {'FAILED, ' + str(len(bad)) + ' bad key(s)' if bad else 'ok'}")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
