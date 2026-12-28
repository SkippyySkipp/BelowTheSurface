"""Run from the project root. The optional browser test uses disposable PCM in memory."""
import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

import rehearse

try:
    from playwright.sync_api import sync_playwright, expect
except ImportError:
    sync_playwright = None


class DeskTests(unittest.TestCase):
    def test_public_text(self):
        rows = rehearse.script()
        self.assertEqual((len(rows), sum(c['actor']=='Son' for c in rows)), (79, 10))
        self.assertEqual(len({r['id'] for r in rows}), len(rows))
        self.assertEqual(sum(r['id'].startswith('MER_log_') for r in rows), 16)
        self.assertEqual(sum(r['id'].startswith('MER_radio_') for r in rows), 5)
        original = rehearse.DESK.read_text('utf8')
        self.assertEqual(rehearse.render(original, rows), original)
        self.assertNotIn('data:audio/', original)
        self.assertNotIn('getUserMedia', original)
        self.assertNotIn('speechSynthesis', original)
        attack = '</script><script>bad()</script>'
        edited = rehearse.render(original, [dict(text=attack)])
        self.assertNotIn(attack, edited)
        self.assertEqual(json.loads(edited.split(rehearse.OPEN)[1].split(rehearse.CLOSE)[0])[0]['text'], attack)


@unittest.skipUnless(sync_playwright, 'Optional Python Playwright not installed')
class BrowserTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.api = sync_playwright().start()
        if not Path(cls.api.chromium.executable_path).exists():
            cls.api.stop()
            raise unittest.SkipTest('Chromium not installed locally')
        cls.browser = cls.api.chromium.launch(args=['--disable-background-networking', '--mute-audio'])

    @classmethod
    def tearDownClass(cls):
        cls.browser.close()
        cls.api.stop()

    def setUp(self):
        self.net, self.errors = [], []
        self.context = self.browser.new_context(offline=True, accept_downloads=True)
        self.page = self.context.new_page()
        self.page.on('request', lambda r: self.net.append(r.url) if r.url.startswith(('http:', 'https:')) else None)
        self.page.on('pageerror', lambda e: self.errors.append(str(e)))
        self.page.goto(rehearse.DESK.resolve().as_uri())
        self.loc = self.page.locator
        self.button = lambda name: self.page.get_by_role('button', name=name, exact=True)
        self.cue = rehearse.script()[0]

    def tearDown(self):
        self.context.close()
        self.assertEqual([],self.net)
        self.assertEqual([],self.errors)

    def wav(self, suffix='_take01', variant=0):
        # Reuse the private meter's short non-speech test pulse. It never
        # reaches a WAV on disk, a real session or an importer.
        from test_dialogue import PrivateWavTests
        kit = PrivateWavTests()
        pcm = bytes(variant*300) + kit.pcm
        return dict(name=self.cue['stem']+suffix+'.wav',mimeType='audio/wav',buffer=kit.fixture(pcm))

    def load(self, *files):
        self.loc('#files').set_input_files(list(files))
        expect(self.loc('#status')).to_contain_text('loaded')
        expect(self.loc('#load')).to_be_enabled()

    def test_rehearsal(self):
        lines = self.loc('#list button')
        expect(lines).to_have_count(79)
        self.loc('#actor').select_option('Son')
        expect(lines).to_have_count(10)
        self.loc('#chapters').select_option('regatta')
        expect(lines).to_have_count(3)
        self.loc('#search').fill('MER_regatta_SON_me')
        expect(lines).to_have_count(1)
        expect(self.loc('#words')).to_have_text('Me.')
        self.loc('#lead').uncheck()
        self.loc('#partner').check()
        self.loc('#play').click()
        expect(self.loc('#phase')).to_contain_text('Dad')
        self.loc('#stop').click()
        expect(self.loc('#stop')).to_be_disabled()
        expect(self.loc('#export')).to_be_disabled()
        for w in (375, 768, 1366):
            self.page.set_viewport_size({'width':w,'height':810})
            self.assertTrue(self.page.evaluate('document.documentElement.scrollWidth<=innerWidth'))

    def test_audition_only(self):
        self.load(self.wav(''), self.wav('_take03'), self.wav('_take04', 1))
        expect(self.button('Hear')).to_have_count(3)
        expect(self.button('Select')).to_have_count(1)
        self.button('Hear').first.click()
        expect(self.loc('#status')).to_contain_text('Playback finished')
        expect(self.loc('#export')).to_be_disabled()
        self.load(self.wav('_take04',1),self.wav('_take04',2))
        expect(self.loc('#bad')).to_contain_text('Duplicate')
        expect(self.button('Select')).to_have_count(0)

    def test_catalog_preview_cannot_be_renamed(self):
        from test_dialogue import PrivateWavTests
        rows = rehearse.script()
        rows[0].update(gamePCM=hashlib.sha256(PrivateWavTests.pcm).hexdigest(), gameSource='Generated')
        html = rehearse.render(rehearse.DESK.read_text('utf8'), rows)
        # A fresh offline document with only the fingerprint, no game WAV.
        with TemporaryDirectory() as folder:
            portable=Path(folder)/'Desk.html'
            portable.write_text(html,encoding='utf8')
            self.page.goto(portable.as_uri())
        self.load(self.wav())
        expect(self.button('Hear')).to_have_count(1)
        expect(self.button('Select')).to_have_count(0)
        expect(self.loc('#export')).to_be_disabled()

    def test_pickup_revokes_selection(self):
        self.load(self.wav())
        self.button('Select').click()
        self.button('Hear').click()
        self.loc('#listened').check()
        self.loc('#rights').check()
        expect(self.loc('#export')).to_be_enabled()
        self.loc('#pickup').select_option('Pronunciation')
        expect(self.loc('#export')).to_be_disabled()
        expect(self.loc('#rights')).not_to_be_checked()
        self.loc('#filter').select_option('pickup')
        expect(self.loc('#list button')).to_have_count(1)
        with self.page.expect_download() as download:
            self.loc('#sheet').click()
        sheet = download.value.path().read_text('utf8')
        self.assertIn('Pronunciation',sheet)
        self.assertIn(self.cue['text'],sheet)
        self.loc('#pickup').select_option('')
        expect(self.loc('#listened')).to_be_disabled()
        expect(self.loc('#export')).to_be_disabled()

    def test_stop_replace_and_preview_revocation(self):
        self.load(self.wav(variant=600))
        self.button('Select').click()
        self.button('Hear').click()
        self.loc('#stop').click()
        expect(self.loc('#listened')).to_be_disabled()
        self.load(self.wav())
        expect(self.loc('#approval')).to_be_hidden()
        self.button('Select').click()
        self.button('Hear').click()
        self.loc('#listened').check()
        self.loc('#rights').check()
        expect(self.loc('#export')).to_be_enabled()
        self.load(self.wav(''))
        expect(self.loc('#approval')).to_be_hidden()
        expect(self.button('Select')).to_have_count(0)
        expect(self.loc('#export')).to_be_disabled()

    def test_every_cue_visible(self):
        self.page.set_viewport_size({'width':980,'height':720})
        for i,cue in enumerate(rehearse.script()):
            if i:
                self.page.keyboard.press('ArrowRight')
            self.assertEqual(self.loc('#words').text_content(), cue['text'])
            self.assertEqual(self.loc('#filename').text_content(), cue['stem']+'_take01.wav')
            self.assertTrue(self.page.evaluate('document.documentElement.scrollWidth<=innerWidth'))
        expect(self.loc('#next')).to_be_disabled()

    def test_selection(self):
        first = self.wav()
        self.load(first,self.wav('_take02',1))
        self.button('Select').first.click()
        self.loc('#rights').check()
        expect(self.loc('#listened')).to_be_disabled()
        self.button('Hear').last.click()
        expect(self.loc('#status')).to_contain_text('Playback finished')
        expect(self.loc('#listened')).to_be_disabled()
        self.loc('#offset').fill('4')
        expect(self.loc('#rights')).to_be_disabled()
        self.loc('#offset').fill('0.08')
        self.button('Hear').first.click()
        expect(self.loc('#listened')).to_be_enabled()
        expect(self.loc('#export')).to_be_disabled()
        self.loc('#rights').check()
        self.loc('#listened').check()
        self.loc('#export').click()
        self.loc('#cancel').click()
        self.loc('#export').click()
        # A test-only download in Playwright's disposable context. No human
        # sign-off is made and no output survives context.close().
        with self.page.expect_download() as saving:
            self.loc('#save').click()
        data = json.loads(saving.value.path().read_text('utf8'))
        self.assertEqual(len(data),1)
        row = data[0]
        expected = {k:self.cue[k] for k in ('actor','id','revision','start','end','mix')}
        expected.update(take='take01',offset=.08,humanCleared=True,listeningApproved=True,
                        audioSHA256=hashlib.sha256(first['buffer']).hexdigest())
        self.assertEqual(row,expected)
        self.loc('#offset').fill('0.09')
        expect(self.loc('#rights')).not_to_be_checked()
        expect(self.loc('#export')).to_be_disabled()
        self.load(dict(first,buffer=b'RIFF'),dict(first,name='unrecognized-private-actor.wav'))
        expect(self.loc('#approval')).to_be_hidden()
        expect(self.loc('#bad')).not_to_contain_text('private-actor')
        self.page.reload()
        expect(self.button('Select')).to_have_count(0)
        expect(self.loc('#export')).to_be_disabled()


if __name__ == '__main__':
    unittest.main()
