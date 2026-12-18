# -*- coding: utf-8 -*-
"""
ตรวจไฟล์เหตุการณ์ชุมนุมปี 1–6 (ClubStories/th/{club}[_yN].txt) ก่อนเอาเข้าเกม
ใช้กับไฟล์ที่เขียนจาก docs/club-stories-writer-prompt.txt

วิธีใช้ (จากโฟลเดอร์โปรเจกต์):
    python tools/check_club_story.py ไฟล์1.txt [ไฟล์2.txt ...]
    python tools/check_club_story.py --all          ตรวจทุกไฟล์ใน unity/Assets/Resources/Data/ClubStories/th

ผ่าน = ไม่มีบรรทัด ERROR (WARN คือควรแก้แต่เกมยังเล่นได้)
"""
import os, re, sys, glob, io

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CLUBS_TXT = os.path.join(ROOT, 'unity', 'Assets', 'Resources', 'Data', 'Clubs', 'clubs.txt')
STORY_DIR = os.path.join(ROOT, 'unity', 'Assets', 'Resources', 'Data', 'ClubStories', 'th')
WRITER_CLUBS = os.path.join(ROOT, 'docs', 'club-stories-writer-clubs.txt')

SKILLS = {'speech', 'leadership', 'sports', 'arts', 'cunning'}
ROLES = {'advisor', 'captain', 'buddy', 'senior'}
PLACEHOLDERS = {'{advisor}', '{captain}', '{buddy}', '{senior}', '{club}'}
SKIPPABLE = {3, 5, 11, 13}
FX_LIMIT = {'skill': (1, 3), 'study': (-2, 2), 'hap': (-3, 3), 'pop': (-3, 3),
            'health': (-3, 3), 'bond': (-8, 8), 'rel': (-6, 8)}
BIG_EVENTS = ['วันวิชาการ', 'ค่ายลูกเสือ', 'ศิลปหัตถกรรม', 'ระหว่างโรงเรียน', 'ระดับเขต',
              'ระดับประเทศ', 'กีฬาสี', 'ไหว้ครู']
OFF_CAMPUS_OK = {'so_scout', 'so_volunteer', 'so_guide', 'so_geo', 'sc_env'}
OFF_CAMPUS_WORDS = ['ชุมชน', 'นอกโรงเรียน']
SYSTEM_WORDS = ['เทิร์น', 'ภารกิจ', 'ค่าสถานะ', 'เลเวล', 'หมดเขต']


# ---------- ตรวจแม่แบบข้ามชุมนุม ----------
# เขียนแยกจริง: ประโยคยาว ๆ แทบไม่ซ้ำกับชุมนุมอื่น
# แม่แบบที่สลับแค่คำนาม: ชิ้นส่วนยาว 12 ตัวอักษรส่วนใหญ่ของบรรทัดไปโผล่ในชุมนุมอื่นอีกหลายชุมนุม
CROSS_N = 12                 # ความยาวชิ้นส่วน (ตัวอักษร)
CROSS_STEP = 2
CROSS_OTHER_CLUBS = 3        # ชิ้นส่วนที่โผล่ในชุมนุมอื่นตั้งแต่ 3 ชุมนุมขึ้นไปถือว่าใช้ร่วมกัน
CROSS_LINE_RATIO = 0.5       # บรรทัดที่ชิ้นส่วนใช้ร่วมกันตั้งแต่ครึ่งหนึ่ง = บรรทัดแบบแม่แบบ
CROSS_ERROR_PCT = 15         # บรรทัดแบบแม่แบบเกิน 15% ของไฟล์ = ERROR
CROSS_WARN_PCT = 5           # เกิน 5% = WARN
_PH_RE = re.compile(r'\{[a-z]+\}')
_cross_cache = None


def _text_lines(raw):
    out = []
    for line in raw.splitlines():
        p = line.split('|')
        if p[0] in ('SCENE', 'SPEECH', 'TITLE', 'SPEECH_IF'):
            out.append((p[0], p[-1]))
        elif p[0] == 'ABSENT':
            out.append(('ABSENT', p[1].replace('ระหว่างที่คุณไม่อยู่', '')))
        elif p[0] == 'CHOICE':
            out.append(('label', next((y[6:] for y in p if y.startswith('label=')), '')))
        elif p[0] in ('PASS', 'FAIL'):
            out.append(('npc', next((y[4:] for y in p if y.startswith('npc=')), '')))
    return out


def _grams(s):
    s = _PH_RE.sub('@', s).replace(' ', '').replace('"', '')
    return {hash(s[i:i + CROSS_N]) for i in range(0, max(0, len(s) - CROSS_N + 1), CROSS_STEP)}


def _cross_index():
    """ชิ้นส่วนของทุกชุมนุมในเกม: club -> set ของชิ้นส่วน และนับว่าแต่ละชิ้นอยู่ในกี่ชุมนุม"""
    global _cross_cache
    if _cross_cache is None:
        per_club, df = {}, {}
        for f in glob.glob(os.path.join(STORY_DIR, '*.txt')):
            club = os.path.splitext(os.path.basename(f))[0]
            if re.search(r'_y\d+$', club): continue
            gs = set()
            for _, s in _text_lines(io.open(f, encoding='utf-8-sig').read()):
                gs |= _grams(s)
            per_club[club] = gs
            for g in gs:
                df[g] = df.get(g, 0) + 1
        _cross_cache = (per_club, df)
    return _cross_cache


def check_cross(club, raw):
    """คืน (เปอร์เซ็นต์บรรทัดแบบแม่แบบ, ตัวอย่างบรรทัด)"""
    per_club, df = _cross_index()
    own = per_club.get(club, set())
    total = hits = 0
    sample = []
    for kind, s in _text_lines(raw):
        g = _grams(s)
        if len(g) < 4:
            continue
        total += 1
        shared = sum(1 for x in g if df.get(x, 0) - (1 if x in own else 0) >= CROSS_OTHER_CLUBS)
        if shared / len(g) >= CROSS_LINE_RATIO:
            hits += 1
            if len(sample) < 3:
                sample.append('%s: %s' % (kind, s[:60]))
    pct = 100.0 * hits / total if total else 0.0
    return pct, sample


def req_range(i):
    if i == 1: return (10, 12)
    if i <= 4: return (12, 16)
    if i <= 8: return (16, 22)
    if i <= 12: return (20, 28)
    return (26, 34)


def load_route_skills():
    """ทักษะหลักของแต่ละเส้นตามแผน จาก docs/club-stories-writer-clubs.txt"""
    res = {}
    if not os.path.exists(WRITER_CLUBS):
        return res
    cur = None
    for line in io.open(WRITER_CLUBS, encoding='utf-8'):
        m = re.match(r'=== CLUB (\S+) ===', line)
        if m:
            cur = m.group(1); res[cur] = {}; continue
        m = re.match(r'เส้น ([ABC]) .*ทักษะหลักของเส้น: (\w+)', line)
        if m and cur:
            res[cur][m.group(1)] = m.group(2)
    return res


# Continuations use one shared standing section per club/year, plus the three routes.
STANDINGS = {'captain': 'leadership', 'core': 'main', 'regular': 'speech', 'drifting': 'cunning'}
LEVELS = [(32, 40), (46, 54), (60, 66), (70, 76), (80, 86)]


def club_limits():
    with io.open(CLUBS_TXT, encoding='utf-8-sig') as catalog:
        return {row[0].strip(): 6 if row[2].strip() == 'all' else 3
                for line in catalog if '|' in line and not line.lstrip().startswith('//')
                for row in [line.split('|')]}


def check_year(path, club, year):
    errors = []
    limit = club_limits().get(club, 0)
    if not 2 <= year <= limit:
        return ['Invalid club/year'], []
    work = {3, 7, 11} if year == 2 else {3, 6, 11, 15}
    people = {5, 13, 15} if year == 2 else {5, 7, 13}
    expected = set()
    for route in 'ABC':
        expected.update((route, i, '') for i in range(1, 16) if i not in work)
        expected.add((route, 16, 'farewell'))
        if year < limit: expected.add((route, 16, 'close'))
        if year == 2: expected.add((route, 1, 'return'))
    expected.update(('*', i, s) for i in work for s in STANDINGS)
    flags = {r: {'returned', 'junior_left'} for r in 'ABC*'}
    skills = {}
    for y in range(1, year + 1):
        source = path if y == year else os.path.join(os.path.dirname(path), club + ('' if y == 1 else '_y%d' % y) + '.txt')
        if not os.path.isfile(source):
            errors.append('Missing ' + source)
            continue
        raw = io.open(source, encoding='utf-8-sig').read()
        for r, body in re.findall(r'^ROUTE\|([ABC*])(.*?)(?=^ROUTE\||\Z)', raw, re.M | re.S):
            flags[r].update(re.findall(r'\|flag=([^\s|]+)', body))
            if y == 1: skills[r] = body.splitlines()[0].split('skill=')[-1]
    if '·' in raw: errors.append('Forbidden dot')
    def kv(line):
        return dict(part.split('=', 1) for part in line.split('|') if '=' in part)
    def require(ok, msg):
        if not ok: errors.append(f'{where}: {msg}')
    def number(s):
        return int(s) if s.isdecimal() else -1
    sections = re.split(r'^ROUTE\|', raw, flags=re.M)[1:]
    if sorted(s.splitlines()[0].split('|')[0] for s in sections) != list('*ABC'):
        return errors + ['Expected routes A/B/C/*'], []
    for section in sections:
        head, *events = re.split(r'^EVENT\|', section, flags=re.M)
        r = head.split('|')[0].strip()
        where = r
        main = skills.get(r, 'main')
        if r != '*':
            require(kv(head.splitlines()[0]).get('skill') == main, 'Year-one skill mismatch')
            require(sorted(re.findall(r'^SUMMARY\|(\d)\|(\w+)\|.+', head, re.M)) ==
                    [(t, tier) for t in '12' for tier in ['high', 'low', 'mid']], 'Summaries')
        for flag in re.findall(r'^(?:SPEECH_IF(?:_FALLBACK)?|FLAG_SUMMARY)\|([^|]+)\|', section, re.M):
            require(flag in flags[r] or flag in {'standing:' + s for s in STANDINGS}, 'Unknown flag ' + flag)
        checks = other = 0
        for block in events:
            info, *choices = re.split(r'^(?:CHOICE|RESERVE)\|', block, flags=re.M)
            first = info.splitlines()[0]
            i = number(first.split('|')[0])
            opts = kv(first)
            fields = dict(l.split('|', 1) for l in info.splitlines()[1:] if '|' in l)
            stand = fields.get('STANDING', '')
            variant = fields.get('VARIANT', '')
            where = str((r, i, stand or variant))
            key = (r, i, stand or variant)
            require(key in expected and not (stand and variant), 'Unexpected or duplicate event')
            expected.discard(key)
            slot = 'standing' if i in work else 'people' if i in people else 'anchor' if i in (1, 8, 9, 16) else 'legacy'
            require(fields.get('SLOT') == slot and bool(stand) == (slot == 'standing'), 'Slot')
            require(opts.get('skippable', '0') == str(int(i in SKIPPABLE)), 'Skippable')
            require(all(fields.get(k) for k in ['TITLE', 'SCENE', 'SPEECH', 'ABSENT']), 'Missing narration')
            speaker = opts.get('speaker')
            require(speaker in ROLES | {'junior'} | ({'alumni','hallway'} if slot == 'people' else set()), 'Speaker')
            require(speaker == 'advisor' or fields.get('SPEECH_FALLBACK'), 'Fallback')
            if stand == 'captain': require('{captain}' not in block and speaker != 'captain', 'Self reference')
            if variant == 'close':
                require(all('|flag=' + f in block for f in ('offer_captain', 'decline_captain')), 'Election')
            if variant == 'farewell':
                require(set(re.findall(r'\|successor=(\w+)', block)) == {'junior','buddy'}, 'Successors')
            require(3 <= block.count('\nCHOICE|') <= 4, 'Choice count')
            require(block.count('\nRESERVE|') <= 1, 'Reserve choice count')
            if slot == 'anchor':
                require(all(f'SPEECH_IF|standing:{s}|' in block for s in STANDINGS), 'Standing dialogue')
            special = 0
            has_work_check = False
            for choice in choices:
                line, *results = choice.strip().splitlines()
                c = kv(line)
                skill, req = c.get('skill',''), c.get('req','0')
                extra = c.get('extra','0')
                require(extra in ('0','1') and c.get('label'), 'Choice')
                if skill:
                    checks += 1
                    other += skill != main
                    lo = LEVELS[year-2][int(i > 8)]
                    require(skill in SKILLS | {main} and lo <= number(req) <= lo + (10 if year <= 3 else 8), 'Skill threshold')
                    if stand:
                        has_work_check = True
                        require(skill == STANDINGS.get(stand), 'Standing skill')
                elif req != '0':
                    special += 1
                    parts = req.split(':')
                    val = number(parts[-1])
                    require((len(parts)==2 and parts[0]=='bond' and 40<=val<=80) or
                            (len(parts)==3 and parts[0]=='rel' and parts[1] in ROLES | {'junior'} and 20<=val<=60), 'Requirement')
                require([l.split('|')[0] for l in results] == (['PASS','FAIL'] if req != '0' else ['PASS']), 'Outcomes')
                for result in results:
                    outcome = kv(result)
                    require(outcome.get('npc'), 'Reaction')
                    gains = {}
                    for fx in outcome.get('fx','').split(','):
                        m = re.fullmatch(r'(\w+)(?::(\w+))?([+-]\d+)', fx)
                        if not m:
                            require(False, 'Malformed effect ' + fx)
                            continue
                        kind, target, delta = m.groups()
                        delta = int(delta)
                        lo, hi = {'skill':(1,4),'hap':(-4,4)}.get(kind, FX_LIMIT.get(kind,(0,0)))
                        require(lo <= delta <= hi and delta != 0, 'Range ' + fx)
                        if kind == 'rel': require(target in ROLES | {'junior'} and abs(delta)>=2, 'Relation')
                        if kind == 'skill':
                            require(target in SKILLS | {main}, 'Skill')
                            gains[target] = gains.get(target, 0) + delta
                    require(gains and max(gains.values()) <= 4, 'Skill gain')
                    cap = 1 if result.startswith('FAIL') else 3 if extra=='1' else 2 if req!='0' else 1
                    require(gains.get(main, 0) <= cap, 'Main skill cap')
            if stand: require(has_work_check, 'Missing standing check')
            require(special <= 1, 'Too many bond/relationship checks')
        if year >= 3 and r != '*': require(checks > 0 and other * 2 >= checks, 'Secondary skill ratio')
    if expected: errors.append('Missing events ' + str(sorted(expected)))
    return errors, []


def check_file(path, route_skills):
    errs, warns = [], []
    club = os.path.splitext(os.path.basename(path))[0]
    sequel = re.fullmatch(r'(.+)_y(\d+)', club)
    if sequel: return check_year(path, sequel[1], int(sequel[2]))
    E = lambda msg: errs.append(msg)
    W = lambda msg: warns.append(msg)
    raw = io.open(path, encoding='utf-8-sig').read()
    if '```' in raw: E('มี ``` (markdown) อยู่ในไฟล์')
    if '·' in raw: E('มีเครื่องหมาย · ในไฟล์')
    for w in BIG_EVENTS:
        if w in raw: E('มีงานใหญ่ของโรงเรียน: ' + w)
    if club not in OFF_CAMPUS_OK:
        for w in OFF_CAMPUS_WORDS:
            if w in raw: W('มีคำว่า "%s" ทั้งที่ชุมนุมนี้ไม่ออกนอกโรงเรียน' % w)
    for w in SYSTEM_WORDS:
        if w in raw: W('มีภาษาระบบ: ' + w)
    for m in set(re.findall(r'\{[^{}]*\}', raw)):
        if m not in PLACEHOLDERS: E('ตัวแทนที่ไม่รู้จัก: ' + m)
    if 'ชุมนุม{club}' in raw: W('เขียน "ชุมนุม{club}" ชื่อจะซ้ำคำว่าชุมนุม')

    routes = {}
    route = ev = ch = None
    labels, titles, scenes = {}, {}, {}
    for n, line in enumerate(raw.splitlines(), 1):
        s = line.strip()
        if not s or s.startswith('//'): continue
        if '|' not in s:
            E('บรรทัด %d ไม่มีป้าย: %s' % (n, s[:40])); continue
        tag, rest = s.split('|', 1)
        p = s.split('|')
        if tag == 'ROUTE':
            rid = p[1].strip()
            kv = dict(x.split('=', 1) for x in p[2:] if '=' in x)
            route = routes.setdefault(rid, {'skill': kv.get('skill', ''), 'events': [], 'sum': set(),
                                           'fsum': set(), 'set': set(), 'read': {}})
            ev = ch = None
        elif route is None:
            E('บรรทัด %d อยู่ก่อน ROUTE' % n)
        elif tag == 'SUMMARY':
            if len(p) < 4 or not p[3].strip(): E('บรรทัด %d SUMMARY ไม่ครบ' % n)
            else: route['sum'].add(p[1] + '_' + p[2])
        elif tag == 'FLAG_SUMMARY':
            route['fsum'].add(p[1]); route['read'].setdefault(p[1], 'FLAG_SUMMARY')
        elif tag == 'EVENT':
            kv = dict(x.split('=', 1) for x in p[2:] if '=' in x)
            try: idx = int(p[1])
            except ValueError: E('บรรทัด %d เลข EVENT ผิด' % n); continue
            ev = {'i': idx, 'skip': kv.get('skippable', '0'), 'speaker': kv.get('speaker', ''),
                  'title': 0, 'scene': 0, 'speech': 0, 'absent': 0, 'choices': [], 'line': n}
            route['events'].append(ev); ch = None
        elif ev is None:
            E('บรรทัด %d (%s) อยู่นอก EVENT' % (n, tag))
        elif tag == 'TITLE':
            ev['title'] = 1; titles.setdefault(rest.strip(), []).append(n)
        elif tag == 'SCENE':
            ev['scene'] = 1; scenes.setdefault(rest.strip(), []).append(n)
        elif tag == 'SPEECH':
            ev['speech'] = 1
            if '"' not in rest and '“' not in rest: W('บรรทัด %d SPEECH ไม่มีเครื่องหมายคำพูด' % n)
        elif tag == 'SPEECH_IF':
            route['read'].setdefault(p[1], 'SPEECH_IF บรรทัด %d' % n)
        elif tag == 'SPEECH_FALLBACK' or tag == 'SPEECH_IF_FALLBACK':
            pass
        elif tag == 'ABSENT':
            ev['absent'] = 1
            if not rest.strip().startswith('ระหว่างที่คุณไม่อยู่'): W('บรรทัด %d ABSENT ไม่ขึ้นต้นด้วย "ระหว่างที่คุณไม่อยู่"' % n)
        elif tag == 'CHOICE':
            kv = dict(x.split('=', 1) for x in p[2:] if '=' in x)
            ch = {'skill': kv.get('skill', ''), 'req': kv.get('req', ''), 'extra': kv.get('extra', '0'),
                  'label': kv.get('label', ''), 'pass': None, 'fail': None, 'line': n}
            ev['choices'].append(ch)
            labels.setdefault(ch['label'], []).append(n)
        elif tag in ('PASS', 'FAIL'):
            if ch is None: E('บรรทัด %d %s อยู่ก่อน CHOICE' % (n, tag)); continue
            kv = dict(x.split('=', 1) for x in p[1:] if '=' in x)
            if not kv.get('npc'): E('บรรทัด %d %s ไม่มี npc=' % (n, tag))
            fx = kv.get('fx', '')
            items = [x for x in fx.split(',') if x]
            parsed = []
            for it in items:
                m = re.match(r'^([a-z]+)(?::([a-z]+))?([+-]\d+)$', it)
                if not m: E('บรรทัด %d fx ผิดรูปแบบ: %s' % (n, it)); continue
                k, tg, d = m.group(1), m.group(2), int(m.group(3))
                if k not in FX_LIMIT: E('บรรทัด %d fx ชนิดไม่รู้จัก: %s' % (n, k)); continue
                if k == 'skill' and tg not in SKILLS: E('บรรทัด %d ทักษะไม่รู้จัก: %s' % (n, tg))
                if k == 'rel' and tg not in ROLES: E('บรรทัด %d rel ไม่รู้จัก: %s' % (n, tg))
                lo, hi = FX_LIMIT[k]
                if d == 0: E('บรรทัด %d fx เป็น 0' % n)
                elif not lo <= d <= hi: E('บรรทัด %d fx เกินช่วง %s (%d ถึง %d): %s' % (n, k, lo, hi, it))
                parsed.append((k, tg, d))
            if not any(k == 'skill' for k, _, _ in parsed): E('บรรทัด %d %s ไม่มี skill' % (n, tag))
            if not 2 <= len(parsed) <= 4:
                E('บรรทัด %d fx ต้องมี 2 ถึง 4 ค่า (มี %d)' % (n, len(parsed)))
            if 'flag' in kv and kv['flag']: route['set'].add(kv['flag'])
            ch['pass' if tag == 'PASS' else 'fail'] = parsed
        else:
            E('บรรทัด %d ป้ายไม่รู้จัก: %s' % (n, tag))

    if set(routes) != {'A', 'B', 'C'}: E('ต้องมี ROUTE A, B, C ครบ (มี %s)' % sorted(routes))
    for rid, r in sorted(routes.items()):
        P = '[%s] ' % rid
        if r['skill'] not in SKILLS: E(P + 'ROUTE ไม่มี skill= หรือชื่อทักษะผิด')
        want = route_skills.get(club, {}).get(rid)
        if want and r['skill'] != want: W(P + 'ทักษะหลักของเส้นเป็น %s แต่แผนกำหนด %s' % (r['skill'], want))
        need_sum = {'%d_%s' % (t, l) for t in (1, 2) for l in ('low', 'mid', 'high')}
        if r['sum'] != need_sum: E(P + 'SUMMARY ไม่ครบ 6 บรรทัด ขาด %s' % sorted(need_sum - r['sum']))
        idxs = [e['i'] for e in r['events']]
        if idxs != list(range(1, 17)): E(P + 'EVENT ต้องเป็น 1 ถึง 16 เรียงกัน (มี %s)' % idxs)
        speakers = set()
        for e in r['events']:
            Q = P + 'EVENT %d: ' % e['i']
            speakers.add(e['speaker'])
            if e['speaker'] not in ROLES: E(Q + 'speaker ผิด: ' + e['speaker'])
            should = '1' if e['i'] in SKIPPABLE else '0'
            if e['skip'] != should: E(Q + 'skippable ต้องเป็น ' + should)
            for f in ('title', 'scene', 'speech', 'absent'):
                if not e[f]: E(Q + 'ไม่มี ' + f.upper())
            if not 3 <= len(e['choices']) <= 4: E(Q + 'ตัวเลือกต้องมี 3 ถึง 4 ตัว (มี %d)' % len(e['choices']))
            extras = sum(1 for c in e['choices'] if c['extra'] == '1')
            if extras > 1: E(Q + 'มี extra=1 เกิน 1 ตัว')
            has_safe = False
            for c in e['choices']:
                C = Q + 'ตัวเลือกบรรทัด %d: ' % c['line']
                if not c['label']: E(C + 'ไม่มี label')
                if c['extra'] not in ('0', '1'): E(C + 'extra ต้องเป็น 0 หรือ 1')
                if c['skill']:
                    if c['skill'] not in SKILLS: E(C + 'ทักษะไม่รู้จัก ' + c['skill'])
                    try: rq = int(c['req'])
                    except ValueError: E(C + 'req ไม่ใช่ตัวเลข'); rq = 0
                    lo, hi = req_range(e['i'])
                    if not lo <= rq <= hi: E(C + 'req=%d ต้องอยู่ %d ถึง %d' % (rq, lo, hi))
                    if c['pass'] is None or c['fail'] is None: E(C + 'ใช้ทักษะ ต้องมีทั้ง PASS และ FAIL')
                    if c['pass'] is not None:
                        got = [d for k, tg, d in c['pass'] if k == 'skill' and tg == c['skill']]
                        if not got or max(got) < 2: E(C + 'PASS ต้องมี skill:%s +2 หรือ +3' % c['skill'])
                    if c['fail'] is not None:
                        got = [d for k, tg, d in c['fail'] if k == 'skill' and tg == c['skill']]
                        if not got: W(C + 'FAIL ควรมี skill:%s +1' % c['skill'])
                else:
                    if c['req'] not in ('', '0'): W(C + 'ไม่ใช้ทักษะแต่ req ไม่เป็น 0')
                    if c['pass'] is None: E(C + 'ไม่มี PASS')
                    if c['fail'] is not None: W(C + 'ไม่ใช้ทักษะ ไม่ควรมี FAIL')
                    if c['extra'] == '0': has_safe = True
            if not has_safe: W(Q + 'ไม่มีทางปลอดภัย (ตัวเลือกที่ไม่ใช้ทักษะและไม่ใช้📘เพิ่ม)')
        if len(speakers & ROLES) < 4: W(P + 'speaker ไม่ครบ 4 บทบาท (มี %s)' % sorted(speakers))
        for flag, where in r['read'].items():
            if flag not in r['set']: E(P + 'ป้าย %s ถูกอ่านใน %s แต่ไม่มี PASS ที่ตั้งป้ายนี้' % (flag, where))
        if not r['read']: W(P + 'ไม่มีบทพูดหรือบทสรุปที่เปลี่ยนตามป้ายรอยเรื่องเลย')

    pct, sample = check_cross(club, raw)
    if pct > CROSS_ERROR_PCT:
        E('เนื้อหาเป็นแม่แบบ: %.0f%% ของบรรทัดใช้โครงประโยคเดียวกับชุมนุมอื่น (เกณฑ์ไม่เกิน %d%%) เช่น %s'
          % (pct, CROSS_ERROR_PCT, ' / '.join(sample)))
    elif pct > CROSS_WARN_PCT:
        W('มีบรรทัดที่โครงประโยคซ้ำกับชุมนุมอื่น %.0f%% เช่น %s' % (pct, ' / '.join(sample)))

    for name, d in (('label', labels), ('TITLE', titles), ('SCENE', scenes)):
        dup = {k: v for k, v in d.items() if k and len(v) > 1}
        if dup:
            W('%s ซ้ำ %d รายการ เช่น "%s" (บรรทัด %s)' % (name, len(dup), next(iter(dup))[:30],
                                                     ','.join(map(str, next(iter(dup.values()))))))
    return errs, warns


def main(argv):
    if not argv:
        print(__doc__); return 2
    files = sorted(glob.glob(os.path.join(STORY_DIR, '*.txt'))) if argv == ['--all'] else argv
    route_skills = load_route_skills() if any(not re.search(r'_y\d+\.txt$', f) for f in files) else {}
    missing = extra = set()
    if argv == ['--all']:
        limits = club_limits()
        expected = set(limits) | {f'{club}_y{year}' for club, limit in limits.items() for year in range(2, limit+1)}
        actual = {os.path.splitext(os.path.basename(f))[0] for f in files}
        missing = expected - actual
        extra = actual - expected
        for club in sorted(missing):
            print('  ERROR ไม่มีไฟล์ %s.txt' % club)
        for club in sorted(extra):
            print('  ERROR ไม่พบชุมนุม %s ในแคตตาล็อก' % club)
    bad = 0
    for f in files:
        errs, warns = check_file(f, route_skills)
        status = 'ผ่าน' if not errs else 'ไม่ผ่าน'
        print('%s  %s  (ERROR %d, WARN %d)' % (status, os.path.basename(f), len(errs), len(warns)))
        for e in errs[:40]: print('  ERROR ' + e)
        if len(errs) > 40: print('  ... อีก %d ERROR' % (len(errs) - 40))
        for w in warns[:15]: print('  WARN  ' + w)
        if errs: bad += 1
    print('\nสรุป: ผ่าน %d จาก %d ไฟล์' % (len(files) - bad, len(files)))
    return 1 if bad or missing or extra else 0


if __name__ == '__main__':
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(encoding='utf-8')
    sys.exit(main(sys.argv[1:]))
