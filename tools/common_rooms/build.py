# -*- coding: utf-8 -*-
# สร้างข้อมูลสิ่งของ แคตตาล็อก และข้อความ 5 ภาษาของห้องโซน 2 กับ 3 จากตารางในโฟลเดอร์นี้ (รันซ้ำได้)
import sys, re, json, os, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, items_table as T
R = sys.argv[1]
LANGS = ["th", "en", "id", "zh-TW", "fil"]
GAME, DATA, LOC = R + "/Scripts/Game", R + "/Resources/Data/RoomItems", R + "/Resources/Localization"
errs = []
def rows(s, n):
    out = []
    for i, l in enumerate(s.strip("\n").split("\n")):
        if not l.strip() or l.startswith("#") or l.startswith("//"): continue
        p = l.split("|")
        if len(p) != n: errs.append(f"cols {len(p)}!={n}: {l[:90]}"); continue
        out.append(p)
    return out
text = {}
def put(key, five):
    if key in text and text[key] != five: errs.append("dup " + key)
    if len(five) != 5 or any(not x.strip() for x in five): errs.append("empty " + key + repr(five)[:80])
    text[key] = [x.strip().replace("\\n", "\n") for x in five]
items = rows(T.ITEMS, 14 - 0) if False else rows(T.ITEMS, 14)
causes = {p[0]: p for p in rows(T.CAUSES, 11)}
repairs = rows(T.REPAIRS, 16)
shared = {p[0]: p for p in rows(T.SHARED, 10)}
uses = rows(T.USES, 11)
risky = rows(T.RISKY, 12)
ids = [p[0] for p in items]
PLACE = {"caf": "PlaceCafeteria", "cop": "PlaceCoop", "inf": "PlaceInfirmary", "toi": "PlaceToilets", "spo": "PlaceSports", "clb": "PlaceClubZone", "aud": "PlaceAuditorium"}
KIND = {"S": "Structural", "U": "Upkeep", "C": "Consumable"}
WEEK = {"S": 2, "U": 3, "C": 5}
def wear(kind, w): return {"S": (1, 3) if w >= 4 else (1, 2), "U": (2, 4), "C": (3, 5)}[kind]
cat, cl, il, rl = [], [], [], []
used_causes = set()
last = ""
for p in items:
    i, zone, kind, w, icon, wr, ex, care, use = p[:9]
    w = int(w); names = p[9:14]
    cat.append(f'            new RoomItemDef("{i}", {zone}, {KIND[kind]}, {w}, {WEEK[kind]}, 1, Maintenance, LineIconKind.{icon}, place: PlaceCatalog.{PLACE[i[:3]]}),')
    put("game.room.item." + i, names)
    if i[:3] != last: last = i[:3]; cl.append("// " + last + "_"); il.append("// " + last + "_")
    def one(spec, suffix):
        t, _, rep = spec.partition(":"); c = causes[t]; used_causes.add(t)
        if c[1] == "wear": lo, hi = wear(kind, w); ch = 100
        else: ch, lo, hi = c[2], c[3], c[4]
        cl.append(f"{i}_{suffix}|{i}|{c[1]}|{ch}|{lo}|{hi}|{rep or c[5]}|r_{t}")
    one(wr, "w"); one(ex, "x")
    def share(sid):
        s = shared[sid]
        il.append(f"{i}_{sid}|{i}|all|{s[1]}|0|{s[2]}|{s[3]}|{s[4]}|{sid}")
    for u in uses:
        if u[1] == i: il.append(f"{u[0]}|{i}|all|{u[2]}|0|{u[3]}|{u[4]}|{u[5]}|")
    if use: share("use_" + use)
    share("care_" + care)
for t in causes:
    if t not in used_causes: errs.append("unused cause " + t)
    else: put("game.room.cause.r_" + t, causes[t][6:11])
for s in shared.values(): put("game.room.int." + s[0], s[5:10])
for u in uses:
    if u[1] not in ids: errs.append("use item " + u[1])
    put("game.room.int." + u[0], u[6:11])
for r in risky:
    if r[1] not in ids: errs.append("risky item " + r[1])
    rl.append(f"{r[0]}|{r[1]}|{r[2]}|{r[3]}|{r[1]}_{r[4]}|{r[5]}|{r[6]}"); put("game.room.risky." + r[0], r[7:12])
rep = []
for r in repairs: rep.append("|".join(r[:11])); put("game.room.repair." + r[0], r[11:16])
# ข้อความทุกตาราง
for f in sorted(glob.glob(os.path.dirname(os.path.abspath(__file__)) + "/texts/*.txt")):
    prefix = ""
    for n, l in enumerate(open(f, encoding="utf-8").read().split("\n"), 1):
        if not l.strip() or l.startswith("//"): continue
        if l.startswith("@"): prefix = l[1:].strip(); continue
        if l.startswith("Z|"):
            _, zone, rest = l.split("|", 2); blocks = [b.split("|") for b in rest.split("||")]
            if len(blocks) != 5 or any(len(b) != 5 for b in blocks): errs.append(f"{os.path.basename(f)}:{n} zone {zone} " + str([len(b) for b in blocks])); continue
            for k, key in enumerate(["game.room.zone." + zone, f"game.room.pillar.{zone}.good", f"game.room.pillar.{zone}.ok", f"game.room.pillar.{zone}.bad", "game.room.impact.zone." + zone]):
                put(key, [b[k] for b in blocks])
            continue
        p = l.split("|")
        if len(p) != 6: errs.append(f"{os.path.basename(f)}:{n} cols {len(p)}: {l[:80]}"); continue
        put(prefix + p[0].strip(), p[1:])
args = lambda t: sorted(set(re.findall(r"\{\d\}", t)))
for k, v in text.items():
    for i, x in enumerate(v):
        if "\u00b7" in x or "→" in x: errs.append("dot/arrow " + k)
        if args(x) != args(v[0]): errs.append(f"args {k} [{LANGS[i]}]")
        if x.count("{") != x.count("}"): errs.append("brace " + k)
for lang in LANGS:
    g = json.load(open(f"{LOC}/{lang}/game.json", encoding="utf-8"))
    for k in text:
        if k in g: errs.append(f"already in game.json {k}"); 
    break
if errs:
    print("ERRORS", len(errs)); print("\n".join(errs[:40])); sys.exit(1)
def section(path, mark, body, comment="// "):
    t = open(path, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in t else "\n"
    a = t.find(comment + mark)
    if a >= 0: t = t[:a].rstrip("\r\n") + nl
    if not t.endswith(nl): t += nl
    t += nl + comment + mark + nl + nl.join(body) + nl
    open(path, "w", encoding="utf-8", newline="").write(t)
M = "==================== โซน 2 และโซน 3 (docs/zone2-3-rooms.md ภาคผนวก ก) ===================="
section(DATA + "/causes.txt", M, ["// คอลัมน์สุดท้ายคือข้อความที่ใช้ร่วมกัน: game.room.cause.{ข้อความ}"] + cl)
section(DATA + "/interactions.txt", M, ["// คอลัมน์สุดท้ายคือข้อความที่ใช้ร่วมกัน: game.room.int.{ข้อความ} เว้นว่าง = ใช้ id"] + il)
section(DATA + "/risky.txt", M, rl)
section(DATA + "/repairs.txt", M, rep)
p = GAME + "/RoomItemCatalog.cs"
t = open(p, encoding="utf-8", newline="").read(); nl = "\r\n" if "\r\n" in t else "\n"
a = t.find("            // ---------- โซน 2 และโซน 3")
end = t.index("        };", t.index("RoomItemDef[]"))
head = t[:a] if a >= 0 else t[:end]
t = head + "            // ---------- โซน 2 และโซน 3 (docs/zone2-3-rooms.md ภาคผนวก ก) ----------" + nl + nl.join(cat) + nl + t[end:]
open(p, "w", encoding="utf-8", newline="").write(t)
for i, lang in enumerate(LANGS):
    body = ",\n".join("  " + json.dumps(k, ensure_ascii=False) + ": " + json.dumps(v[i], ensure_ascii=False) for k, v in text.items())
    open(f"{LOC}/{lang}/rooms.json", "w", encoding="utf-8", newline="\n").write("{\n" + body + "\n}\n")
print("items", len(items), "causes", len(cl), "uses", len(il), "keys", len(text))
