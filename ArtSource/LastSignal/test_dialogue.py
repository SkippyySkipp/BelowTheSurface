"""Exercise technical checks on in-memory PCM buffers. Nothing enters Resources."""
import hashlib
import io
import json
import struct
import unittest
import wave
from unittest.mock import patch

import dialogue


class PrivateWavTests(unittest.TestCase):
    # Non-speech test samples only. Never export or use them in a game.
    pcm = bytes(3 * 1200) + (b'\0\0\x10' + b'\0\0\xf0') * 2400 + bytes(3 * 1200)

    def fixture(self, pcm=None, rate=48000, width=3, channels=1):
        buf = io.BytesIO()
        with wave.open(buf, 'wb') as writer:
            writer.setparams((channels, width, rate, 0, 'NONE', 'not compressed'))
            writer.writeframes(self.pcm if pcm is None else pcm)
        return buf.getvalue()

    def inspect(self, data, limit=1):
        with patch('builtins.open', return_value=io.BytesIO(data)):
            return dialogue.read_take('fixture.wav', limit)

    def test_samples_only(self):
        original = self.fixture()
        info = b'INFOINAM' + struct.pack('<I', 12) + b'private-tag\0'
        chunk = b'LIST' + struct.pack('<I', len(info)) + info
        edited = original[:4] + struct.pack('<I', len(original)+len(chunk)-8) + original[8:36] + chunk + original[36:]
        duration, curve, clean, meter = self.inspect(edited)
        self.assertEqual(clean, original)
        self.assertNotIn(b'private-tag', clean)
        self.assertAlmostEqual(duration, .15)
        self.assertEqual(len(curve), 6)
        self.assertGreater(max(curve), .7)
        self.assertEqual((curve[0], curve[-1]), (0, 0))
        self.assertIn('peak -18.1 dBFS', meter)
        self.assertNotIn('clicks', meter)

    def test_rejections(self):
        for case in [self.fixture(rate=44100), self.fixture(width=2), self.fixture(channels=2),
                     self.fixture(bytes(len(self.pcm))), self.fixture(b'\xff\xff\x7f'+self.pcm),
                     self.fixture()[:-151], b'RIFF']:
            with self.subTest(size=len(case)):
                with self.assertRaises(ValueError):
                    self.inspect(case)
        with self.assertRaisesRegex(ValueError, 'Duration'):
            self.inspect(self.fixture(), limit=.12)

    def test_meter_does_not_change_samples(self):
        data = self.fixture(b'\x00\x00\x77' * 7500)
        _, curve, clean, meter = self.inspect(data)
        self.assertEqual(data, clean)
        self.assertEqual(len(curve), 7)
        self.assertIn('headroom', meter)
        self.assertIn('edge clicks', meter)
        self.assertIn('DC offset', meter)


class DeliveryTests(unittest.TestCase):
    def setUp(self):
        from tempfile import TemporaryDirectory
        from pathlib import Path
        self.temp=TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.drop=Path(self.temp.name)/'drop'
        self.drop.mkdir()
        game=self.drop.parent/'game'
        game.mkdir()
        self.catalog=game/'Dialogue.json'
        self.row=next(dialogue.cues())
        self.patch=patch.multiple(dialogue,OUT=self.catalog,root=game,STUDIO=game/'Session',cues=lambda:[self.row.copy()])
        self.patch.start()
        self.addCleanup(self.patch.stop)
        self.edit=self.drop/(self.row['stem']+'.wav')
        self.human=self.drop/(self.row['stem']+'_take01.wav')
        self.edit.write_bytes(PrivateWavTests().fixture())
        self.human.write_bytes(PrivateWavTests().fixture(PrivateWavTests.pcm+bytes(180)))
        self.public=game/'Performances'/self.edit.name

    def send(self,synthetic=True,**changes):
        take={k:self.row[k] for k in ('id','revision','actor','start','end','mix')}
        if synthetic:
            take.update(source='generated',listeningReviewed=True)
        else:
            take.update(take='take01',humanCleared=True,listeningApproved=True)
        take['audioSHA256']=hashlib.sha256((self.edit if synthetic else self.human).read_bytes()).hexdigest()
        take.update(changes)
        (self.drop/('edits.json' if synthetic else 'approved.json')).write_text(json.dumps([take]),'utf8')
        if synthetic: dialogue.build(generated=self.drop)
        else: dialogue.build(source=self.drop)
        dialogue.build(check=True)
        return json.loads(self.catalog.read_text('utf8'))['entries'][0]

    def test_mixed_delivery(self):
        row=self.send()
        self.assertTrue(row['imported'] and not row['cleared'])
        self.assertEqual(row['source'],'generated')
        self.assertEqual(self.edit.read_bytes(),self.public.read_bytes())
        row=self.send(False)
        self.assertTrue(row['imported'] and row['cleared'])
        self.assertEqual(self.human.read_bytes(),self.public.read_bytes())
        with self.assertRaisesRegex(ValueError,'Protect cleared'): self.send()
        self.assertEqual(self.human.read_bytes(),self.public.read_bytes())

    def test_renamed_generated(self):
        self.send()
        self.human.write_bytes(self.edit.read_bytes())
        with self.assertRaisesRegex(ValueError,'certified human'): self.send(False)

    def test_wrong_revision_or_approval(self):
        for mode in (False,True):
            for change in [dict(mix='radio'),dict(revision='stale'),dict(actor='wrong'),dict(start=-1),
                           dict(audioSHA256='changed'),dict(offset=float('nan')),dict(jaw=[0]),
                           dict(listeningReviewed=False) if mode else dict(listeningApproved=False),
                           dict(humanCleared=mode),dict(source='human' if mode else 'generated')]:
                with self.subTest(generated=mode,change=change):
                    with self.assertRaises(ValueError): self.send(mode,**change)
        self.assertFalse(self.public.exists())

    def test_tampered_copy_and_timing(self):
        entry=self.send()
        for field,bad in [('qa','Listening approved'),('duration',.17),('jaw',[]),('cleared',True)]:
            self.catalog.write_text(json.dumps(dict(entries=[{**entry,field:bad}])),'utf8')
            with self.assertRaises(ValueError): dialogue.build(check=True)
        self.catalog.write_text(json.dumps(dict(entries=[entry])),'utf8')
        self.public.write_bytes(self.human.read_bytes())
        with self.assertRaisesRegex(ValueError,'stale performance'): dialogue.build(check=True)


if __name__ == '__main__':
    unittest.main()
