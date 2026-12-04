"""Protects the player's real saves during a game test. Every mod profile shares the game's save folder, and some of what's in
it (XP, landings, other mods' files) isn't tied to one save slot, so using a separate test save isn't enough.

    python -I save_guard.py before <snapshot folder>    copies the whole save folder and checks the copy
    python -I save_guard.py after <snapshot folder>     puts back every file that the test changed or deleted, and checks them
    python -I save_guard.py selftest                    tests this script in a temporary folder

Only use it while the game is closed. New files are listed, but never deleted. The game's logs are left alone."""
import hashlib
import os
import shutil
import sys
import tempfile

LOGS = {'Player.log', 'Player-prev.log'}


def real_saves():
    return os.path.join(os.path.dirname(os.environ['LOCALAPPDATA']), 'LocalLow', 'ZeekerssRBLX', 'Lethal Company')


def hashes(folder):
    found = {}
    for root, _, names in os.walk(folder):
        for n in names:
            path = os.path.join(root, n)
            rel = os.path.relpath(path, folder)
            if rel in LOGS:
                continue
            with open(path, 'rb') as f:
                found[rel] = hashlib.sha256(f.read()).hexdigest()
    return found


def before(saves, snap):
    if not os.path.isdir(saves):
        return 'the save folder is missing'
    if os.path.exists(snap):
        return 'the snapshot folder already exists, so nothing was copied'
    shutil.copytree(saves, snap)
    a, b = hashes(saves), hashes(snap)
    if not a or a != b:
        return "the copy doesn't match"
    print(f'save folder copied: {len(a)} files, all matching')
    return None


def after(saves, snap):
    if not os.path.isdir(snap):
        return 'there is no snapshot'
    was, now = hashes(snap), hashes(saves)
    if not was:
        return 'the snapshot is empty'
    changed = sorted(n for n in was if now.get(n) != was[n])
    for n in changed:
        print('putting back:', n, '(deleted)' if n not in now else '(changed)')
        target = os.path.join(saves, n)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        shutil.copy2(os.path.join(snap, n), target)
    for n in sorted(set(now) - set(was)):
        print('new, left there:', n)
    end = hashes(saves)
    wrong = [n for n in was if end.get(n) != was[n]]
    if wrong:
        return 'these still do not match: ' + ', '.join(wrong)
    print(f"all {len(was)} of the player's files match the snapshot ({len(changed)} put back)")
    return None


def selftest():
    top = tempfile.mkdtemp()
    failed = 0

    def check(name, ok):
        nonlocal failed
        print('pass' if ok else 'FAIL', name)
        failed += not ok

    def write(path, text):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'w') as f:
            f.write(text)

    def read(path):
        with open(path) as f:
            return f.read()

    try:
        saves, snap = os.path.join(top, 'saves'), os.path.join(top, 'snap')
        for name, text in (('LCGeneralSaveData', 'xp 100'), ('LCSaveFile1', 'one'), (os.path.join('Mod', 'a.json'), 'mod'), ('Player.log', 'old log')):
            write(os.path.join(saves, name), text)
        check('copies the folder', before(saves, snap) is None)
        check("won't replace a snapshot", before(saves, snap) is not None)
        write(os.path.join(saves, 'LCGeneralSaveData'), 'xp 3')
        os.remove(os.path.join(saves, 'Mod', 'a.json'))
        write(os.path.join(saves, 'New'), 'new')
        write(os.path.join(saves, 'Player.log'), 'new log')
        check('puts files back without an error', after(saves, snap) is None)
        check('a changed file is put back', read(os.path.join(saves, 'LCGeneralSaveData')) == 'xp 100')
        check('a deleted file is put back', read(os.path.join(saves, 'Mod', 'a.json')) == 'mod')
        check("a file that didn't change is the same", read(os.path.join(saves, 'LCSaveFile1')) == 'one')
        check('a new file is left there', read(os.path.join(saves, 'New')) == 'new')
        check("the game's log isn't put back", read(os.path.join(saves, 'Player.log')) == 'new log')
        check('a missing snapshot is an error', after(saves, os.path.join(top, 'none')) is not None)
    finally:
        shutil.rmtree(top)
    print('ALL PASSED' if not failed else f'{failed} FAILED')
    return 'its own tests failed' if failed else None


if __name__ == '__main__':
    what = sys.argv[1] if len(sys.argv) > 1 else ''
    if what == 'selftest':
        problem = selftest()
    elif what in ('before', 'after') and len(sys.argv) == 3:
        problem = (before if what == 'before' else after)(real_saves(), os.path.abspath(sys.argv[2]))
    else:
        problem = 'use before <folder>, after <folder> or selftest'
    if problem:
        print('FAILED:', problem)
        sys.exit(1)
