"""Exercise technical checks on in-memory PCM buffers. Nothing enters Resources."""
import io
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


if __name__ == '__main__':
    unittest.main()
