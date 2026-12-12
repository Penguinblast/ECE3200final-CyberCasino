"""Rebuild the cabinet's mono PCM clips from the project root with Python 3."""
import math
import random
import struct
import sys
import wave
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "Assets/Resources/CasinoSfx"
rate = 44100
rng = random.Random(3200)
sin, exp, tau = math.sin, math.exp, math.tau


def write(name, duration, sample, loop=False):
    count = round(rate * duration)
    samples = [sample(i / rate) for i in range(count)]
    if not loop:
        for i in range(count):
            samples[i] *= min(1, i / 32, (count - 1 - i) / 280)
    mean = sum(samples) / count if loop else 0
    gain = 21000 / max(abs(v - mean) for v in samples)
    pcm = [round((v - mean) * gain) for v in samples]
    with wave.open(str(root / ("Slot" + name + ".wav")), "wb") as out:
        out.setparams((1, 2, rate, count, "NONE", "PCM"))
        out.writeframes(struct.pack("<%dh" % count, *pcm))


# Fold the existing purchase detent into the sweep, leaving room for the relay.
with wave.open(str(root / "Mechanism.wav"), "rb") as mech:
    detent_rate = mech.getframerate()
    detent = struct.unpack("<%dh" % mech.getnframes(), mech.readframes(mech.getnframes()))


def power(t):
    click = detent[int(t*detent_rate)]/32768 * max(0, 1-t/.105) if t < .105 else 0
    u = max(0, t-.055)
    phase = tau*(172*u + 356*u*u)
    sweep = (.22*sin(phase) + .055*sin(phase*3) + .07*sin(phase*1.02))
    return click + sweep * min(1, u/.05, (.44-t)/.065) * (.84 + .16*sin(tau*32*u))


if "--print-only" not in sys.argv:
    write("Power", .44, power)
if "--power-only" in sys.argv:
    sys.exit(0)

paper = random.Random(721)


def feed(t):
    # A short stepper run slowing into the stop, with dry paper friction.
    phase = 91*t - 67*t*t
    envelope = min(1, t/.012, (.16-t)/.032)
    teeth = exp(-6*(phase % 1))
    motor = sin(tau*phase*5) + .38*sin(tau*phase*11)
    return envelope * ((.18 + teeth)*motor + (.13 + .4*teeth)*paper.uniform(-1, 1))


write("Print", .16, feed)
if "--print-only" in sys.argv:
    sys.exit(0)


def strike(t, hz, decay, grit=.45):
    if t <= 0:
        return 0
    phase = tau * hz * t
    body = sin(phase) + .43 * sin(2.73 * phase) + .23 * sin(5.19 * phase)
    return min(1, t * 2600) * (body * exp(-t / decay) +
                              grit * rng.uniform(-1, 1) * exp(-t / .006))


with wave.open(str(root / "Mechanism.wav"), "rb") as original:
    frames = original.getnframes()
    source_rate = original.getframerate()
    bed = struct.unpack("<%dh" % frames, original.readframes(frames))

write("Pull", .15, lambda t: strike(t, 124, .033) + .72 * strike(t-.047, 218, .019)
      + .48 * bed[int(t * source_rate)] / 32768)
write("Spring", .19, lambda t: strike(t, 608, .025, .21) + .54 * strike(t-.052, 942, .023)
      + .36 * sin(tau * (386*t + 720*t*t)) * exp(-t/.056))
write("Latch", .115, lambda t: strike(t, 337, .015, 1) + .84 * strike(t-.017, 184, .022)
      + .25 * strike(t-.021, 1274, .018))
write("Miss", .104, lambda t: strike(t, 103, .022, .2) + .39 * strike(t-.031, 157, .012))

# Integer harmonics, circularly filtered noise and three periodic ratchet trains.
noise = [rng.uniform(-1, 1) for _ in range(rate)]


def roll(t):
    i = round(t * rate)
    sound = .045 * sum(noise[i-j] for j in range(10))
    sound += .16 * sin(tau*91*t + .6*sin(tau*4*t)) + .09 * sin(tau*183*t)
    for teeth, hz, shift in ((19, 326, .3), (21, 437, .58), (23, 557, .8)):
        u = ((t*teeth + shift) % 1) / teeth
        sound += .24 * sin(tau*hz*u) * exp(-u/.005) * min(1, u*3200)
    return sound


write("Roll", 1, roll, True)


def phrase(name, notes, step, duration):
    def voice(t, note):
        if t < 0 or t > step * 2:
            return 0
        p = tau * 440 * 2 ** ((note-69)/12) * t
        wavelet = sin(p) + .26*sin(3*p) + .13*sin(5*p) + .22*sin(2.006*p)
        return wavelet * min(1, t/.004, (2*step-t)/.03) * exp(-t/(step*.68))
    write(name, duration, lambda t: sum(voice(t-i*step, n) for i,n in enumerate(notes)))


phrase("Return", [76], .105, .21)
phrase("Win", [64, 71, 76], .102, .41)
phrase("BigWin", [59, 64, 67, 71, 76, 79], .115, .81)
phrase("Jackpot", [52, 59, 64, 67, 74, 71, 79, 76, 83, 88], .109, 1.2)
