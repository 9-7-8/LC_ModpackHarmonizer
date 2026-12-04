"""python -I tools/firing/add_reviewed.py <Thunderstore list .json> <reviewed folder> Team-Name [...]
Puts the DLLs of each mod's latest version (as in the list) into <reviewed folder>/Team-Name, for make_test_profile.py, when a
dependency isn't in the source profile. Only for mods that have been read before (the 2026-11-30 Firing & Team Wipe Patcher
tests used them: SnowyLib 1.28.0, Configurable Company 3.7.0, DestroyItemInSlotFix, PersistentShipObjects). Prints each version."""
import io
import json
import os
import sys
import urllib.request
import zipfile

listing, reviewed, names = sys.argv[1], sys.argv[2], sys.argv[3:]
mods = {p['full_name']: p for p in json.load(open(listing, encoding='utf8'))}
for n in names:
    v = mods[n]['versions'][0]
    z = zipfile.ZipFile(io.BytesIO(urllib.request.urlopen(urllib.request.Request(v['download_url'], headers={'User-Agent': 'Mozilla/5.0'}), timeout=120).read()))
    d = os.path.join(reviewed, n)
    os.makedirs(d, exist_ok=True)
    dlls = [i for i in z.infolist() if i.filename.lower().endswith(('.dll', '.exe'))]
    for i in dlls:
        with open(os.path.join(d, os.path.basename(i.filename)), 'wb') as f:
            f.write(z.read(i))
    print(n, v['version_number'], len(dlls), 'DLLs', v['dependencies'])
