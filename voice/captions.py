"""Writes down what is said in a video or sound file, on this PC only.

python captions.py FILE [--english]
One JSON line for the language, then one per sentence: {"a": start, "b": end, "t": words}.
--english translates to English while it listens. QuickTime Player and Photos start this.
"""

from __future__ import annotations

import json
import sys

import av
import numpy as np
from faster_whisper import WhisperModel


def sound(path: str) -> np.ndarray:
    """The sound as Whisper wants it. faster-whisper's own reader needs a newer PyAV than the one installed."""
    to = av.AudioResampler(format="s16", layout="mono", rate=16000)
    parts = []
    with av.open(path) as box:
        for frame in box.decode(audio=0):
            parts += [f.to_ndarray().reshape(-1) for f in to.resample(frame)]
        parts += [f.to_ndarray().reshape(-1) for f in to.resample(None)]
    return np.concatenate(parts).astype("float32") / 32768


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    model = WhisperModel("small", device="cpu", compute_type="int8", cpu_threads=4)
    segments, info = model.transcribe(
        sound(sys.argv[1]), task="translate" if "--english" in sys.argv[2:] else "transcribe",
        vad_filter=True, beam_size=1, condition_on_previous_text=False)
    print(json.dumps({"lang": info.language}), flush=True)
    for s in segments:
        print(json.dumps({"a": round(s.start, 2), "b": round(s.end, 2), "t": s.text.strip()}, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
