"""Build the public cue sheet. Private masters, alternate takes and releases stay outside the project."""
import argparse, csv, hashlib, io, json, math, re, wave
from pathlib import Path
from route import bind, root

HERE = Path(__file__).parent
OUT = root / 'Dialogue.json'
STUDIO = HERE / 'Session'
WAIT = 'Awaiting human performance'
def cues():
    doc = json.loads((root/'Script.json').read_text('utf8'))
    if bind(json.loads(json.dumps(doc))['scenes']) != doc:
        raise ValueError('route.py and Script.json differ. Reconcile the screenplay before recording.')
    notes = json.loads((HERE/'Direction.json').read_text('utf8'))
    prev = '(start)'
    seen = set()
    def row(key, speaker, text, start, end, bus, note, location):
        nonlocal prev
        actor = 'Son' if speaker == 'Son' else 'Dad'
        if key in seen or not re.fullmatch(r'MER_\w+',key) or actor=='Son' and '_SON_' not in key or actor=='Dad' and '_SON_' in key:
            raise ValueError('Duplicate ID or wrong speaker '+key)
        seen.add(key)
        digest = hashlib.sha256((actor+'\n'+text).encode()).hexdigest()[:16]
        name = key+'_en'
        item = dict(chapter=ch, id=key, actor=actor, role=speaker, text=text, previous=prev,
                    location=location, direction=note, start=start, end=end, mix=bus, stem=name,
                    revision=digest, status=WAIT, source='', selected='', cleared=False, imported=False, qa='Pending',
                    offset=0, duration=0, jaw=[])
        prev = text
        return item
    for scene in doc['scenes']:
        ch = scene['id']
        if scene.get('transmission'):
            yield row('MER_radio_'+ch,'Father',scene['transmission'],0,9.6,'radio',
                      'Reach one person across the water. Keep the clue clear.','Dad to the receiver aboard ship')
        last=0
        for c in scene['cues']:
            if not last<=c['at']<c['until']<=scene['duration']:
                raise ValueError('Caption overlap '+ch)
            last=c['until']
            if c['speaker'] in ('Expedition',''):
                if 'voice' in c: raise ValueError('Silent card has speech')
                continue
            key=c['voice']
            mix='radio' if ch=='signal' else 'recorder' if c['speaker']=='Recorder' else 'room'
            where=('Child to Dad, rope lesson' if ch=='intro' else 'Child to Dad, remembered') if c['speaker']=='Son' else (
                'Father in the chamber to his child' if ch=='finale' else 'Father to himself on tape' if mix=='recorder'
                else 'Father to child, deck or letter' if ch=='intro' else 'Dad calling over the Meridian link')
            if ch=="regatta":
                where="Childhood memory at the pond. Dad and his son sit shoulder to shoulder"
            yield row(key,c['speaker'],c['text'],c['at'],c['until'],mix,notes[key],where)
        if ch=="regatta": continue
        nexttier=next((s['tier'] for s in doc['scenes'] if s['tier']>scene['tier']),1000)
        for f in doc['fragments']:
            if scene['tier']<f['tier']<nexttier:
                yield row('MER_log_T%02d'%f['tier'],'Father',f['text'],0,8,'radio',
                    'A familiar detail. Smile as you recall it.' if f['tier']<11 else
                    'Describe one impossible observation. Stay practical.' if f['tier']<30 else
                    'Speak to your child. Keep the admission very small.', 'Ship log to child, tier '+str(f['tier']))

def read_take(path,limit):
    """Validate and copy only the signed 24-bit samples. Recorder notes stay private."""
    try:
        with wave.open(str(path),'rb') as f:
            if (f.getnchannels(),f.getframerate(),f.getsampwidth(),f.getcomptype()) != (1,48000,3,'NONE'):
                raise ValueError('Expected mono 48 kHz 24-bit PCM')
            frames=f.getnframes()
            if not .1<frames/48000<=limit: raise ValueError('Duration outside window')
            pcm=f.readframes(frames)
            if len(pcm)!=frames*3: raise ValueError('Truncated audio data')
    except (wave.Error,EOFError) as exc:
        raise ValueError('Unreadable PCM header') from exc
    jaw=[]
    power=total=peak=edges=0
    for start in range(0,len(pcm),3600):
        chunk=pcm[start:start+3600]
        samples=[int.from_bytes(chunk[i:i+3],'little',signed=True)/8388608 for i in range(0,len(chunk),3)]
        peak=max(peak,max(map(abs,samples)))
        if peak>=.999: raise ValueError('Clipping')
        if start==0: edges=max(map(abs,samples[:48]))
        if start+len(chunk)==len(pcm): edges=max(edges,max(map(abs,samples[-48:])))
        energy=sum(k*k for k in samples)
        total+=sum(samples)
        power+=energy
        rms=math.sqrt(energy/len(samples))
        jaw.append(round(min(1,max(0,(rms-.004)*7)),3))
    if max(jaw)<.025: raise ValueError('No usable signal')
    output=io.BytesIO()
    with wave.open(output,'wb') as public:
        public.setparams((1,3,48000,frames,'NONE','not compressed'))
        public.writeframes(pcm)
    def db(value): return 20*math.log10(max(1e-6,value))
    flags=[]
    if db(peak)>-1: flags.append('review headroom')
    if db(edges)>-36: flags.append('listen for edge clicks')
    if abs(total/frames)>.005: flags.append('check DC offset')
    meter=f'{frames/48000:.3f}s, peak {db(peak):.1f} dBFS, RMS {db(math.sqrt(power/frames)):.1f} dBFS'
    return frames/48000,jaw,output.getvalue(),', '.join([meter,*flags])

def private_folder(path):
    folder=path.resolve(strict=True)
    if not folder.is_dir() or folder.is_relative_to(Path.cwd().resolve()):
        raise ValueError('Use a private folder outside this checkout')
    return folder

def review(folder):
    """Offline meter, no changes to the game, cue sheet or originals."""
    folder=private_folder(folder)
    accepted=errors=0
    for cue in cues():
        for wav in sorted(folder.glob(cue['stem']+'_take[0-9][0-9].wav')):
            label=cue['id']+' '+wav.stem[-6:]
            if wav.is_symlink() or not wav.is_file():
                print(label,'Expected a regular file')
                errors+=1
                continue
            try:
                *_,meter=read_take(wav,cue['end']-cue['start'])
                print(label,meter)
                accepted+=1
            except (ValueError,OSError) as exc:
                print(label,str(exc) if isinstance(exc,ValueError) else 'File not readable')
                errors+=1
    print(accepted,'measured,',errors,'rejected. No approvals or imports.')
    if errors or not accepted: raise SystemExit(1)

def build(source=None,check=False,generated=None):
    rows=list(cues())
    old=json.loads(OUT.read_text('utf8'))['entries'] if OUT.exists() else []
    known={r['id']:r for r in old}
    if len(known)!=len(old): raise ValueError('Duplicate catalog entries')
    if source and generated: raise ValueError('Separate human approvals from generated edits')
    synthetic=generated is not None
    folder=generated if synthetic else source
    selections={}
    if folder:
        folder=private_folder(folder)
        sheet=folder/('edits.json' if synthetic else 'approved.json')
        if sheet.is_symlink(): raise ValueError('Invalid take sheet')
        for take in json.loads(sheet.read_text('utf8')):
            key=take['id']
            if key in selections or key not in {r['id'] for r in rows}: raise ValueError('Unknown or duplicate take '+key)
            selections[key]=take
        if not selections: raise ValueError('Empty take sheet')
    generated_digests={entry['digest'] for entry in old if entry.get('source')=='generated'}
    updates=[]
    for r in rows:
        key=r['id']
        file=root/'Performances'/(r['stem']+'.wav')
        prior=known.get(key)
        if file.is_symlink() or file.parent.is_symlink(): raise ValueError('Expected regular delivery '+key)
        if key in selections:
            t=selections[key]
            if not all(t.get(k)==r[k] for k in ('actor','revision')) or any(
                    (synthetic or k in t) and t.get(k)!=r[k] for k in ('mix','start','end')):
                raise ValueError('Stale text, wrong speaker or changed window '+key)
            if synthetic:
                if t.get('source')!='generated' or t.get('listeningReviewed') is not True or any(
                        k in t for k in ('humanCleared','listeningApproved','take')):
                    raise ValueError('Expected a reviewed generated edit '+key)
                if prior and prior.get('cleared'): raise ValueError('Protect cleared human take '+key)
                wav=folder/file.name
            else:
                if t.get('source','human')!='human' or t.get('humanCleared') is not True or t.get('listeningApproved') is not True:
                    raise ValueError('Missing human approval '+key)
                if not re.fullmatch(r'take\d\d',t.get('take','')): raise ValueError('Bad selection '+key)
                wav=folder/(r['stem']+'_'+t['take']+'.wav')
            offset=float(t.get('offset',0))
            if not 0<=offset<r['end']-r['start']: raise ValueError('Bad offset '+key)
            if wav.is_symlink() or not wav.is_file(): raise ValueError('Missing regular take '+key)
            if (synthetic or 'audioSHA256' in t) and t.get('audioSHA256')!=hashlib.sha256(wav.read_bytes()).hexdigest():
                raise ValueError('File changed since listening '+key)
            try:
                duration,jaw,public,meter=read_take(wav,r['end']-r['start']-offset)
            except ValueError as exc:
                raise ValueError(key+' '+str(exc)) from exc
            digest=hashlib.sha256(public).hexdigest()
            if not synthetic and digest in generated_digests: raise ValueError('Generated audio cannot be certified human '+key)
            print(key,meter)
            curve=t.get('jaw',jaw)
            if len(curve)!=len(jaw) or not all(0<=v<=1 for v in curve): raise ValueError('Bad 40 Hz curve '+key)
            r.update(offset=offset,duration=duration,jaw=curve,imported=True,digest=digest,cleared=not synthetic)
            if synthetic:
                r.update(source='generated',selected='generated',status='Generated performance',qa='Generated audio reviewed')
            else:
                r.update(source='human',selected=t['take'],status='Cleared human performance',qa='Listening approved')
            updates.append((public,file))
        elif prior and prior.get('imported'):
            if any(prior[k]!=r[k] for k in ('actor','role','text','revision','stem','start','end','mix','chapter')) or not file.is_file() or hashlib.sha256(file.read_bytes()).hexdigest()!=prior['digest']:
                raise ValueError('Missing or stale performance '+key)
            origin=prior.get('source','human')
            human=origin=='human' and prior['cleared'] is True and prior['qa']=='Listening approved' and re.fullmatch(r'take\d\d',prior['selected'])
            edit=origin=='generated' and prior['cleared'] is False and prior['qa']=='Generated audio reviewed' and prior['selected']=='generated'
            if not (human or edit): raise ValueError('Invalid provenance '+key)
            if not (0<=prior['offset'] and 0<prior['duration']<=r['end']-r['start']-prior['offset']):
                raise ValueError('Invalid edit window '+key)
            if check:
                duration,jaw,*_=read_take(file,r['end']-r['start']-prior['offset'])
                if duration!=prior['duration'] or len(jaw)!=len(prior['jaw']) or not all(0<=v<=1 for v in prior['jaw']):
                    raise ValueError('Stale timing or mouth curve '+key)
            r.update({k:prior[k] for k in ('selected','duration','jaw','digest','offset','status','qa','cleared','imported')})
            r['source']=origin
        elif file.exists(): raise ValueError('Unapproved file in Resources '+file.name)
    if check:
        if old!=rows: raise ValueError('Outdated catalog')
        listed={r['stem'] for r in rows if r['imported']}
        if any(f.stem not in listed for f in (root/'Performances').glob('*.wav')):
            raise ValueError('Unlisted recording')
    else:
        for public,dst in updates:
            dst.parent.mkdir(exist_ok=True)
            dst.write_bytes(public)
        STUDIO.mkdir(exist_ok=True)
        OUT.write_text(json.dumps(dict(entries=rows),ensure_ascii=False,indent=2)+'\n',encoding='utf8')
        with (STUDIO/'Recording.csv').open('w',encoding='utf8',newline='') as f:
            writer=csv.DictWriter(f,fieldnames=[k for k in rows[0] if k not in ('jaw','digest')],extrasaction='ignore',lineterminator='\n')
            writer.writeheader()
            writer.writerows(rows)
        for role in ('Dad','Son','Rehearsal','Missing'):
            lines=['# Meridian | '+role,'','Times are edit windows. Record dry, leave natural pauses and finish before the out point.','']
            if role=='Missing':
                lines.extend([f"{sum(not r['imported'] for r in rows)} caption-only cues need voices. "
                              f"{sum(r['source']=='generated' for r in rows)} generated edits are available for playtesting. "
                              f"{sum(r['cleared'] for r in rows)} human takes are cleared.",''])
            for r in rows:
                if role=='Missing' and not r['imported']:
                    lines.append(f"- {r['stem']}.wav — {r['actor']} — {WAIT}")
                if role in (r['actor'],'Rehearsal'):
                    lines.extend([f"## {r['chapter']} · {r['actor']} · {r['start']}–{r['end']} s",
                        '',f"**{r['text']}**",'',f"After “{r['previous']}”",'',r['location']+'. '+r['direction'],'',
                        f"`{r['stem']}_take01.wav` · {r['mix']} · {r['status']}",''])
            (STUDIO/(role+'.md')).write_text('\n'.join(lines).strip()+'\n',encoding='utf8')
    print(len(rows),'cues,',sum(r['actor']=='Son' for r in rows),'Son,',sum(r['cleared'] for r in rows),'human cleared,',
          sum(r['source']=='generated' for r in rows),'generated,',sum(not r['imported'] for r in rows),'caption only')
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    opts=parser.add_mutually_exclusive_group()
    opts.add_argument('--approved',type=Path)
    opts.add_argument('--generated',type=Path,help='Import reviewed edits.json without certifying a human performance')
    opts.add_argument('--check',action='store_true')
    opts.add_argument('--review',type=Path,help='Measure private takes without importing or approving')
    args=parser.parse_args()
    if args.review: review(args.review)
    else: build(args.approved,args.check,args.generated)
