# Makes the Mac-style startup chime from scratch (no Apple audio is used).
import sys, wave
import numpy as np

SR = 48000
rng = np.random.default_rng(7)


def reverb(x, sec, wet):
    """Stereo room: decaying noise, darker as it fades."""
    n = int(SR * sec)
    t = np.arange(n) / SR
    out = []
    for _ in range(2):
        ir = rng.standard_normal(n) * np.exp(-t * 6.9 / sec)
        ir = np.convolve(ir, np.hanning(9) / np.hanning(9).sum(), "same")
        ir /= np.sqrt((ir**2).sum())
        size = len(x) + n
        out.append(np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size))
    dry = np.pad(x, (0, n))
    return np.stack([dry + wet * o for o in out], 1)


def chime():
    """Startup chime: one wide, warm F sharp major chord that rings out."""
    n = int(SR * 4.0)
    t = np.arange(n) / SR
    x = np.zeros(n)
    notes = [(92.5, .8), (138.59, .6), (185.0, 1), (233.08, .7), (277.18, .8), (369.99, .9),
             (466.16, .45), (554.37, .4), (739.99, .3)]
    for f, a in notes:
        for h in range(1, 13):
            ph = rng.uniform(0, 6.28)
            # Three voices in step at the start: strongest there, then a soft pad.
            for det, v in ((-.0016, .3), (0, 1), (.0017, .3)):
                fh = f * h * (1 + det)
                if fh > 9000:
                    break
                env = np.exp(-t * (0.75 + 0.28 * h))  # High overtones fade first.
                x += v * a / h**1.25 * env * np.sin(2 * np.pi * fh * t + ph)
    x *= np.minimum(t / 0.012, 1)
    return reverb(x / np.abs(x).max(), 1.6, .35)


def loud(x, gain_db):
    """Look-ahead limiter: raises the quiet part, never clips."""
    x = x / np.abs(x).max() * 10 ** (gain_db / 20)
    need = np.minimum(1, .94 / np.maximum(np.abs(x).max(1), 1e-9))
    w = int(SR * .012)
    pad = np.pad(need, (w, w), mode="edge")
    low = np.lib.stride_tricks.sliding_window_view(pad, 2 * w + 1).min(1)
    k = np.hanning(2 * w + 1)
    g = np.convolve(np.pad(low, (w, w), mode="edge"), k / k.sum(), "valid")
    y = x * g[:, None]
    fade = int(SR * .25)
    y[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 2
    assert np.abs(y).max() < .99
    return y


def save(path, y):
    with wave.open(path, "wb") as f:
        f.setnchannels(2); f.setsampwidth(2); f.setframerate(SR)
        f.writeframes((y * 32767).astype("<i2").tobytes())


here = sys.argv[1]
save(here + "/mac-boot.wav", loud(chime(), 10) * .6)
