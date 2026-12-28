"""Refresh the standalone, silent rehearsal desk. This never writes to Unity."""
import argparse
import hashlib
import json
from pathlib import Path
import wave

from dialogue import OUT, cues


DESK = Path(__file__).resolve().parent / 'Session' / 'Rehearse.html'
OPEN = '<script type="application/json" id="script">'
CLOSE = '</script>'
FIELDS = ('chapter', 'id', 'actor', 'role', 'text', 'previous', 'location',
          'direction', 'start', 'end', 'mix', 'stem', 'revision')


def script():
    catalog = json.loads(OUT.read_text('utf8'))['entries']
    keyed = {e['id']: e for e in catalog}
    rows = [{k: c[k] for k in FIELDS} for c in cues()]
    if [c['id'] for c in rows] != [c['id'] for c in catalog]:
        raise ValueError('The reel and the game catalog disagree on cue IDs or order.')
    for row in rows:
        entry = keyed[row['id']]
        if any(row[k] != entry[k] for k in FIELDS):
            raise ValueError('Refresh the game catalog first. Outdated cue ' + row['id'])
        # Bind the exclusion to PCM. Changing only the filename or a WAV
        # metadata chunk must not turn the public delivery into a new take.
        public = OUT.parent / 'Performances' / (row['stem'] + '.wav')
        if public.exists():
            if public.is_symlink() or not public.is_file():
                raise ValueError('Expected a regular game WAV for ' + row['id'])
            with wave.open(str(public), 'rb') as clip:
                row['gamePCM'] = hashlib.sha256(clip.readframes(clip.getnframes())).hexdigest()
            row['gameSource'] = 'Generated' if entry.get('source') == 'generated' else 'Game'
    return rows


def render(html, rows):
    if html.count(OPEN) != 1:
        raise ValueError('Rehearsal desk is missing its script block.')
    before, after = html.split(OPEN)
    _, delimiter, tail = after.partition(CLOSE)
    if not delimiter:
        raise ValueError('Missing end of the script block.')
    safe = json.dumps(rows, ensure_ascii=False, separators=(',', ':'), allow_nan=False).replace('<', r'\u003c')
    return before + OPEN + safe + CLOSE + tail


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--refresh', action='store_true', help='Replace only the cue data in Session/Rehearse.html')
    args = parser.parse_args()
    items = script()
    initial = DESK.read_text('utf8')
    updated = render(initial, items)
    if initial != updated:
        if not args.refresh:
            raise SystemExit('Stale desk. Run python -B ArtSource/LastSignal/rehearse.py --refresh')
        DESK.write_text(updated, encoding='utf8', newline='\n')
    print(f'{len(items)} cues, {sum(c["actor"]=="Dad" for c in items)} Dad, '
          f'{sum(c["actor"]=="Son" for c in items)} Son, {sum("gamePCM" in c for c in items)} game tracks marked for audition only.')
