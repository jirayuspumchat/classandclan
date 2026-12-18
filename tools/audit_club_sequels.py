"""Editorial checks for Thai sequels. Run with no args for the full backlog.

Pass file names to review selected files against the whole corpus. Repeated
phrases are prompts for review, not a substitute for reading the story.
"""
from collections import Counter, defaultdict
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
STORIES = ROOT / 'unity/Assets/Resources/Data/ClubStories/th'
TAGS = {'TITLE', 'SCENE', 'SPEECH', 'SPEECH_IF', 'SPEECH_FALLBACK',
        'ABSENT', 'SUMMARY', 'FLAG_SUMMARY', 'SPEECH_IF_FALLBACK'}


def lines(path):
    route = event = ''
    for n, raw in enumerate(path.read_text(encoding='utf-8-sig').splitlines(), 1):
        tag, _, tail = raw.partition('|')
        if tag == 'ROUTE':
            route, event = tail.split('|')[0], ''
        elif tag == 'EVENT':
            event = tail.split('|')[0]
        elif tag in TAGS:
            yield n, route + event, tag, tail.split('|')[-1]
        elif tag in {'CHOICE', 'RESERVE', 'PASS', 'FAIL'}:
            key = 'label=' if tag in {'CHOICE', 'RESERVE'} else 'npc='
            for part in tail.split('|'):
                if part.startswith(key):
                    yield n, route + event, 'CHOICE' if key == 'label=' else tag, part[len(key):]


def features(text):
    text = re.sub(r'\{[^}]+\}|“[^”]*”|\d+', '@', text)
    text = re.sub(r'\s+', '', text.removeprefix('ระหว่างที่คุณไม่อยู่'))
    # Overlapping spans survive edits to an object or character in mid-sentence.
    # Use full strings, so each phrase is counted at most once per file.
    return {text[i:i+14] for i in range(len(text)-13)}


def audit(paths, focus):
    frequency = Counter()
    for path in paths:
        spans = set()
        for _, _, _, sentence in lines(path):
            spans.update(features(sentence))
        frequency.update(spans)
    failed = 0
    for path in focus:
        hits = Counter()
        totals = Counter()
        examples = defaultdict(list)
        for n, event, kind, sentence in lines(path):
            spans = features(sentence)
            if not spans:
                continue
            totals[kind] += 1
            if sum(frequency[s] >= 2 for s in spans) >= .55 * len(spans):
                hits[kind] += 1
                examples[kind].append((n, event, sentence))
        count, total = sum(hits.values()), sum(totals.values())
        review = not total or count > .15 * total
        failed += int(review)
        print('REVIEW' if review else 'OK', path.name, f'{count}/{total}',
              ' '.join(f'{k}={hits[k]}/{totals[k]}' for k in sorted(hits)))
        if len(focus) <= 5:
            for kind, rows in examples.items():
                for n, event, sentence in rows[:3]:
                    print(f'  {n} {event} {kind} {sentence[:100]}')
    print(f'Review {failed}/{len(focus)} files')
    return int(bool(failed))


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    files = sorted(STORIES.glob('*_y[2-6].txt'))
    targets = [STORIES / Path(arg).name for arg in sys.argv[1:]] or files
    if not files or not set(targets).issubset(files):
        sys.exit('Expected existing Thai sequel file names')
    sys.exit(audit(files, targets))
