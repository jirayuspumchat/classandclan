# -*- coding: utf-8 -*-
"""
แยกคำตอบของ AI (ที่เขียนตาม docs/club-stories-writer-prompt.txt) ออกเป็นไฟล์รายชุมนุม แล้วตรวจทันที

วิธีใช้ (จากโฟลเดอร์โปรเจกต์):
    1. ก๊อปคำตอบทั้งหมดของ AI (รวมทุกรอบที่พิมพ์ "ต่อ") ไปวางในไฟล์เดียว เช่น batch.txt
    2. python tools/split_club_batch.py batch.txt
       แยกไฟล์ไปไว้ที่ tools/club_stories_inbox/ แล้วตรวจ (ยังไม่แตะไฟล์ในเกม)
    3. python tools/split_club_batch.py batch.txt --install
       ถ้าไฟล์ไหนผ่านการตรวจ จะคัดลอกเข้า unity/Assets/Resources/Data/ClubStories/th/
       ไฟล์เดิมในเกมถูกสำรองไว้ที่ unity/ClubStoriesArchive/replaced/ ก่อนทับ
       ไฟล์ที่ไม่ผ่านจะไม่ถูกคัดลอก

รองรับคำตอบที่ถูกตัดกลางชุมนุม: ถ้าเจอ @@CONTINUE แล้วรอบถัดไปเริ่มที่ ROUTE จะต่อเข้าไฟล์เดิมให้
"""
import os, re, sys, io, shutil, datetime

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
INBOX = os.path.join(HERE, 'club_stories_inbox')
STORY_DIR = os.path.join(ROOT, 'unity', 'Assets', 'Resources', 'Data', 'ClubStories', 'th')
BACKUP_DIR = os.path.join(ROOT, 'unity', 'ClubStoriesArchive', 'replaced')

sys.path.insert(0, HERE)
import check_club_story  # noqa: E402

FILE_RE = re.compile(r'^@@FILE\s+([a-z_]+)(?:\.txt)?\s*$')


def split(text):
    """คืน dict รหัสชุมนุม -> เนื้อไฟล์ และรายการปัญหาที่เจอระหว่างแยก"""
    files, order, problems = {}, [], []
    cur = None
    buf = []
    pending_continue = None  # ชุมนุมที่ถูกตัดกลางไฟล์
    for raw in text.replace('\r\n', '\n').split('\n'):
        line = raw.rstrip()
        stripped = line.strip()
        if stripped.startswith('```'):
            continue
        m = FILE_RE.match(stripped)
        if m:
            if cur is not None:
                problems.append('%s ไม่มี @@END ก่อนเริ่มไฟล์ใหม่' % cur)
                files[cur] = files.get(cur, '') + '\n'.join(buf)
            cur, buf = m.group(1), []
            if cur not in order: order.append(cur)
            pending_continue = None
            continue
        if stripped == '@@END':
            if cur is None:
                problems.append('เจอ @@END โดยไม่มี @@FILE')
            else:
                files[cur] = files.get(cur, '') + '\n'.join(buf)
            cur, buf = None, []
            continue
        if stripped.startswith('@@CONTINUE'):
            parts = stripped.split()
            if cur is not None:
                # ถูกตัดกลางไฟล์: เก็บส่วนที่มี แล้วรอส่วนต่อที่ขึ้นต้นด้วย ROUTE
                files[cur] = files.get(cur, '') + '\n'.join(buf) + '\n'
                pending_continue = cur
                cur, buf = None, []
            continue
        if cur is None:
            if pending_continue and stripped.startswith('ROUTE|'):
                cur, buf = pending_continue, [line]
                pending_continue = None
            elif stripped and not stripped.startswith('//'):
                problems.append('ข้อความนอก @@FILE ถูกข้าม: %s' % stripped[:50])
            continue
        buf.append(line)
    if cur is not None:
        problems.append('%s ไม่มี @@END (คำตอบอาจถูกตัด)' % cur)
        files[cur] = files.get(cur, '') + '\n'.join(buf)
    return files, order, problems


def main(argv):
    if not argv or argv[0] in ('-h', '--help'):
        print(__doc__); return 2
    src = argv[0]
    install = '--install' in argv
    text = io.open(src, encoding='utf-8-sig').read()
    files, order, problems = split(text)
    for p in problems:
        print('แยกไฟล์: ' + p)
    if not files:
        print('ไม่เจอ @@FILE เลย ตรวจว่า AI ใส่ตัวกำกับตาม Prompt หรือไม่'); return 1

    os.makedirs(INBOX, exist_ok=True)
    route_skills = check_club_story.load_route_skills()
    passed = []
    for club in order:
        path = os.path.join(INBOX, club + '.txt')
        content = files[club].strip('\n') + '\n'
        if not content.lstrip().startswith('//'):
            content = '// %s|th\n' % club + content
        io.open(path, 'w', encoding='utf-8', newline='\n').write(content)
        errs, warns = check_club_story.check_file(path, route_skills)
        print('%s  %s  (ERROR %d, WARN %d)' % ('ผ่าน' if not errs else 'ไม่ผ่าน', club, len(errs), len(warns)))
        for e in errs[:25]: print('  ERROR ' + e)
        if len(errs) > 25: print('  ... อีก %d ERROR' % (len(errs) - 25))
        for w in warns[:10]: print('  WARN  ' + w)
        if not errs: passed.append(club)

    print('\nแยกได้ %d ไฟล์ ผ่าน %d ไฟล์ (เก็บไว้ที่ %s)' % (len(order), len(passed), INBOX))
    if install:
        stamp = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
        bdir = os.path.join(BACKUP_DIR, stamp)
        for club in passed:
            dst = os.path.join(STORY_DIR, club + '.txt')
            if os.path.exists(dst):
                os.makedirs(bdir, exist_ok=True)
                shutil.copy2(dst, os.path.join(bdir, club + '.txt'))
            shutil.copy2(os.path.join(INBOX, club + '.txt'), dst)
            print('ติดตั้งแล้ว: ' + club)
        if len(passed) < len(order):
            print('ไฟล์ที่ไม่ผ่านไม่ได้ติดตั้ง ส่ง ERROR กลับไปให้ AI แก้แล้วรันใหม่')
    elif passed:
        print('ถ้าพอใจแล้ว รันซ้ำพร้อม --install เพื่อเอาไฟล์ที่ผ่านเข้าเกม')
    return 0 if len(passed) == len(order) else 1


if __name__ == '__main__':
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(encoding='utf-8')
    sys.exit(main(sys.argv[1:]))
