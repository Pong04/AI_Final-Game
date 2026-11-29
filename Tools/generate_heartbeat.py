"""Create a 0.4-second, seamless chiptune critical-health lub-dub loop (44.1 kHz mono).
The pressure peaks at 48 ms and 136 ms match HeartBeatUI's visual peaks.
No external libraries or recorded audio are used.
"""
from pathlib import Path
import math
import struct
import wave

RATE = 44100
PERIOD = 0.4
samples = []
for i in range(round(RATE * PERIOD)):
    # Hold at 11.025 kHz and quantize to 8-bit steps for a light retro texture.
    t = (i // 4 * 4) / RATE
    value = 0.0
    for peak, width, gain, frequency in ((0.048, 0.020, 1.0, 92), (0.136, 0.018, 0.72, 116)):
        dt = t - peak
        envelope = math.exp(-((dt / width) ** 2))
        phase = 2 * math.pi * (frequency * dt - 280 * dt * dt)
        fundamental = math.cos(phase)
        pulse = math.tanh(3.5 * fundamental)
        triangle = 2 / math.pi * math.asin(fundamental)
        # Keep the low thump, with a brighter pulse-wave attack instead of rustle.
        tone = 0.52 * fundamental + 0.34 * pulse + 0.14 * triangle
        value += gain * envelope * round(tone * 127) / 127
    # Silence and zero slope at the loop boundary avoid clicks.
    fade = min(1.0, t / 0.008, (PERIOD - t) / 0.008)
    samples.append(value * max(0, fade))
peak = max(abs(x) for x in samples)
target = Path(__file__).resolve().parents[1] / 'Assets' / 'Sound' / 'heartbeat_critical.wav'
with wave.open(str(target), 'wb') as output:
    output.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
    output.writeframes(b''.join(struct.pack('<h', round(x / peak * 0.78 * 32767)) for x in samples))
print(f'Created {target.name}: {len(samples) / RATE:.3f}s, mono, peak 0.78')
