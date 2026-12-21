"""Voice recorder for the dock's "Ask or search" mic.

Runs quietly in the background (pythonw dock_voice.py). The dock sets the event
Local\\DockVoiceListen; this records one spoken command until the speaker stops,
writes it down with Whisper (Indonesian), and sends the words back to the dock's
Spotlight window. The mic is only open while recording.

It is also the field's brain: what the dock's own commands don't cover goes to Gemini
(Local\\DockAskListen + the query in dock-ask.txt), which turns it into one of
those commands or answers it in the panel. Key: gemini-key.txt next to this file.
"""

from __future__ import annotations

import ctypes
import base64
import io
import json
import logging
import os
import threading
import urllib.error
import urllib.request
import wave
import time
from ctypes import wintypes
from pathlib import Path

import numpy as np

RATE, BLOCK = 16000, 320  # 20 ms blocks
LISTEN_EVENT = "Local\\DockVoiceListen"
DOCK_CLASS = "WindhawkMacTahoeSpotlight"
VOICE_MSG = 0x8000 + 0x5A1  # WM_APP + n: wParam 1 level (lParam 0..100), 2 thinking, 3 nothing heard
VOICE_TEXT = 0x55565458  # WM_COPYDATA tags: the words heard,
AI_CMD, AI_ANSWER = 0x41494331, 0x41494132  # a command for the dock, an answer to show
ASK_EVENT = "Local\\DockAskListen"
ASK_FILE = Path(__file__).with_name("dock-ask.txt")  # query, then app names, one per line
KEY_FILE = Path(__file__).with_name("gemini-key.txt")
AI_MODEL = "gemini-3.5-flash-lite"  # ~1 s; gemini-3.8-flash was often overloaded (503)
PROMPT = """Kamu otak kolom "Ask or search" di laptop Windows pengguna. Pengguna mengetik atau
mengucapkan sesuatu (ucapan bisa salah dengar). Balas SATU baris saja, salah satu dari:

CMD: <perintah>
  kalau pengguna ingin laptop melakukan sesuatu. Pakai persis salah satu perintah ini:
  buka <nama aplikasi persis dari daftar, atau website, atau folder: unduhan/dokumen/gambar/musik/video>
  putar lagu <judul/artis>      (Spotify)
  putar <judul> di youtube
  cari <kata kunci> di google  (hanya kalau pengguna minta mencari di web)
  volume <0-100> | keraskan | kecilkan | bisukan
  jeda | putar | lagu berikutnya | lagu sebelumnya
  kecerahan <0-100> | terangkan layar | redupkan layar
  timer <n> menit | timer <n> detik
  tambah acara <judul> jam <hh.mm> [besok] | acara hari ini
  mode gelap | mode terang | screenshot | kunci layar | pengaturan
  tidur | restart | shutdown | baterai | jam berapa | tanggal berapa
  launchpad | mission control
  cuaca | cuaca di <kota>      (semua pertanyaan soal cuaca)

ANSWER: <jawaban>
  untuk pertanyaan, obrolan, atau info. Bahasa Indonesia santai, 1-3 kalimat, tanpa markdown.
  Untuk info terkini (berita, harga, skor) pakai Google Search kalau ada; kalau tidak, bilang jujur.

Kalau yang datang rekaman suara: baris pertama "HEARD: <kalimat persis yang diucapkan>",
baris kedua CMD: atau ANSWER: seperti di atas. Kalau tidak ada ucapan jelas: "HEARD:" kosong saja.

Sekarang: {now}. Aplikasi terpasang: {apps}"""
LANG, MODEL = "id", "small"
HINTS = "Buka Spotify. Bukakan WhatsApp. Buka Chrome. Putar lagu di YouTube. Volume 50."
log = logging.getLogger("dock-voice")
user32, kernel32 = ctypes.windll.user32, ctypes.windll.kernel32


class Recorder:
    """One spoken command from 20 ms blocks: starts on voice, ends on 0.7 s of quiet."""

    def __init__(self, noise: float) -> None:
        self.thr = min(max(0.006, noise * 2), 0.015)  # soft voices count; a click at the start cannot raise it
        self.blocks: list[np.ndarray] = []
        self.heard = False
        self.peak = 0.0
        self.quiet = 0.0
        self.t = 0.0

    def feed(self, block: np.ndarray) -> str | None:
        """None while recording; "done" with speech, "empty" when nobody spoke."""
        dt = len(block) / RATE
        self.t += dt
        self.blocks.append(block.copy())
        rms = float(np.sqrt(np.mean(block * block)))
        self.peak = max(self.peak, rms)
        # Once someone spoke, a room hum well under their voice counts as quiet.
        loud = rms > (max(self.thr, self.peak * 0.2) if self.heard else self.thr)
        self.heard |= loud
        self.quiet = 0.0 if loud else self.quiet + dt
        if self.heard and (self.quiet >= 0.7 or self.t >= 10):
            return "done"
        if not self.heard and self.t >= 8:
            return "empty"
        return None


def dock(msg: int, wp: int, lp: int = 0) -> None:
    if hwnd := user32.FindWindowW(DOCK_CLASS, None):
        user32.PostMessageW(hwnd, msg, wp, lp)


def send_text(text: str, tag: int = VOICE_TEXT) -> None:
    class COPYDATA(ctypes.Structure):
        _fields_ = [("dwData", ctypes.c_size_t), ("cbData", wintypes.DWORD), ("lpData", ctypes.c_void_p)]

    if not (hwnd := user32.FindWindowW(DOCK_CLASS, None)):
        return
    buf = ctypes.create_unicode_buffer(text)
    cd = COPYDATA(tag, len(text) * 2, ctypes.cast(buf, ctypes.c_void_p))
    user32.SendMessageTimeoutW(hwnd, 0x4A, 0, ctypes.byref(cd), 2, 3000, None)


def speech_over(audio: np.ndarray) -> str | None:
    """Silero speech detector (bundled with faster-whisper): tells voice from room noise.
    "done" 0.7 s after speech ends, "empty" with no speech in 8 s, else None."""
    from faster_whisper.vad import VadOptions, get_speech_timestamps

    ts = get_speech_timestamps(audio, VadOptions(min_silence_duration_ms=300, speech_pad_ms=100))
    if ts and (len(audio) - ts[-1]["end"]) / RATE >= 0.7:
        return "done"
    if not ts and len(audio) / RATE >= 8:
        return "empty"
    return None


def record(sd) -> np.ndarray | None:  # noqa: ANN001
    """One command; None if nobody spoke. The speech detector decides when it ends,
    because here the room hum is about as loud as the voice; loudness (Recorder) only caps it at 10 s."""
    with sd.InputStream(samplerate=RATE, blocksize=BLOCK, channels=1, dtype="float32") as s:
        for _ in range(5):  # the first 0.1 s: the click and the mic waking up
            s.read(BLOCK)
        first = [s.read(BLOCK)[0][:, 0] for _ in range(10)]
        noise = float(np.median([np.sqrt(np.mean(b * b)) for b in first]))
        rec, lvl_at = Recorder(noise), 0.0
        for b in first:
            rec.feed(b)
        while True:
            block = s.read(BLOCK)[0][:, 0]
            if time.monotonic() - lvl_at > 0.05:
                lvl_at = time.monotonic()
                dock(VOICE_MSG, 1, min(100, int(np.sqrt(np.mean(block * block)) / max(rec.thr, noise * 1.2) * 40)))
            state = rec.feed(block)
            if len(rec.blocks) % 10 == 0:  # every 0.2 s
                state = speech_over(np.concatenate(rec.blocks)) or (state if rec.t >= 10 else None)
            elif state != "done" or rec.t < 10:
                state = None
            if state == "done":
                log.info("noise %.4f peak %.4f len %.1fs", noise, rec.peak, rec.t)
                return np.concatenate(rec.blocks)
            if state == "empty":
                return None


search_ok = False  # the free tier has no Google Search quota (429); True to try it again


def wav_b64(audio: np.ndarray) -> str:
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes((np.clip(audio, -1, 1) * 32767).astype("<i2").tobytes())
    return base64.b64encode(buf.getvalue()).decode()


def ask_gemini(query: str, apps: list[str], audio: np.ndarray | None = None,
               timeout: float = 20) -> tuple[int, str]:
    """(AI_CMD or AI_ANSWER, text) for one typed query, or for a recording (hears and answers at once)."""
    key = next((ln.strip() for ln in KEY_FILE.read_text(encoding="utf-8-sig").splitlines()
                if ln.strip() and not ln.lstrip().startswith("#")), "") if KEY_FILE.exists() else ""
    if not key:
        return AI_ANSWER, f"Kunci Gemini belum diisi. Tempel kuncimu di {KEY_FILE}."
    body = {
        "systemInstruction": {"parts": [{"text": PROMPT.format(
            now=time.strftime("%A %d %B %Y %H:%M"), apps=", ".join(apps[:300]))}]},
        "contents": [{"role": "user", "parts": [{"text": query}] if audio is None else [
            {"inline_data": {"mime_type": "audio/wav", "data": wav_b64(audio)}}]}],
        "tools": [{"google_search": {}}],
        "generationConfig": {"temperature": 0.2, "maxOutputTokens": 300},
    }
    def post(b: dict) -> dict:
        req = urllib.request.Request(
            f"https://generativelanguage.googleapis.com/v1beta/models/{AI_MODEL}:generateContent",
            data=json.dumps(b).encode(), method="POST",
            headers={"Content-Type": "application/json", "x-goog-api-key": key})
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return json.load(r)

    global search_ok
    if not search_ok:
        body.pop("tools")
    try:
        data = post(body)
    except urllib.error.HTTPError as e:
        if e.code not in (400, 429) or "tools" not in body:
            raise
        # The free tier has no Google Search quota: ask without it from now on.
        log.warning("Google Search refused (%s); asking without it", e.code)
        search_ok = False
        body.pop("tools")
        data = post(body)
    parts = (data.get("candidates") or [{}])[0].get("content", {}).get("parts") or []
    text = "".join(x.get("text", "") for x in parts)
    if audio is not None:
        log.info("gemini heard: %r", next((ln.split(":", 1)[1].strip() for ln in text.splitlines()
                                            if ln.strip().upper().startswith("HEARD:")), ""))
    return parse_reply(text)


def parse_reply(text: str) -> tuple[int, str]:
    """(AI_CMD, cmd), (AI_ANSWER, text), or (0, "") when a recording had no clear speech."""
    lines = [ln for ln in text.strip().replace("**", "").splitlines()]
    heard = [ln for ln in lines if ln.strip().upper().startswith("HEARD:")]
    lines = [ln for ln in lines if ln not in heard]
    for line in lines:
        if line.strip().upper().startswith("CMD:"):
            return AI_CMD, line.split(":", 1)[1].strip().strip('"')
    text = "\n".join(lines).strip()
    if text.upper().startswith("ANSWER:"):
        text = text.split(":", 1)[1].strip()
    if heard and not text:
        return 0, ""
    return AI_ANSWER, " ".join(text.split())[:600] or "Maaf, aku belum bisa menjawab itu."


def ask_audio(audio: np.ndarray) -> tuple[int, str] | None:
    """Gemini hears and answers in one go: faster and more accurate than Whisper on this CPU.
    None when it can't be reached (no key, offline, slow): the caller falls back to Whisper."""
    if not KEY_FILE.exists():
        return None
    try:
        lines = ASK_FILE.read_text(encoding="utf-16").splitlines() if ASK_FILE.exists() else []
        t = time.time()
        tag, text = ask_gemini("", [a for a in lines[1:] if a.strip()], audio, timeout=8)
        log.info("voice -> %s %r (%.1fs)", {AI_CMD: "cmd", AI_ANSWER: "answer"}.get(tag, "nothing"),
                 text, time.time() - t)
        if tag == AI_ANSWER and text.startswith("Kunci Gemini belum"):
            return None
        return tag, text
    except Exception:
        log.exception("gemini voice failed; using Whisper")
        return None


def ask_loop() -> None:
    ask = kernel32.CreateEventW(None, False, False, ASK_EVENT)
    while True:
        kernel32.WaitForSingleObject(ask, 0xFFFFFFFF)
        try:
            lines = ASK_FILE.read_text(encoding="utf-16").splitlines()
            query, apps = lines[0].strip(), [a for a in lines[1:] if a.strip()]
            t = time.time()
            tag, text = ask_gemini(query, apps)
            log.info("ask %r -> %s %r (%.1fs)", query, "cmd" if tag == AI_CMD else "answer", text, time.time() - t)
        except Exception as e:
            log.exception("ask failed")
            tag, text = AI_ANSWER, ("AI sedang sibuk, coba lagi sebentar." if "50" in str(e) or "timed out" in str(e)
                                    else "AI tidak bisa dihubungi. Cek internet atau kunci Gemini.")
        send_text(text, tag)


def main() -> None:
    kernel32.CreateMutexW(None, False, "Local\\DockVoice")
    if kernel32.GetLastError() == 183:  # one copy only
        return
    logging.basicConfig(filename=Path(__file__).with_name("dock_voice.log"), level=logging.INFO,
                        format="%(asctime)s %(message)s")
    listen = kernel32.CreateEventW(None, False, False, LISTEN_EVENT)
    threading.Thread(target=ask_loop, daemon=True).start()  # ready before Whisper loads
    import sounddevice as sd
    from faster_whisper import WhisperModel

    model = WhisperModel(MODEL, device="cpu", compute_type="int8", cpu_threads=8)  # 8: fastest here
    list(model.transcribe(np.zeros(RATE, "float32"), language=LANG)[0])  # warm up: the first one is slow
    log.info("ready")
    while True:
        kernel32.WaitForSingleObject(listen, 0xFFFFFFFF)  # sleeps until the mic is pressed
        try:
            audio = record(sd)
            if audio is None:
                dock(VOICE_MSG, 3)
                continue
            dock(VOICE_MSG, 2)
            # Whisper runs alongside: ready at once if Gemini fails, and logged to compare.
            heard: dict[str, str] = {}

            def whisper(a: np.ndarray = audio) -> None:
                segs, _ = model.transcribe(a, language=LANG, beam_size=5, initial_prompt=HINTS,
                                           without_timestamps=True)
                heard["text"] = " ".join(x.text.strip() for x in segs).strip()
                log.info("whisper heard: %r", heard["text"])

            th = threading.Thread(target=whisper, daemon=True)
            th.start()
            if got := ask_audio(audio):
                send_text(got[1], got[0]) if got[0] else dock(VOICE_MSG, 3)
                continue
            th.join()
            text = heard.get("text", "")
            send_text(text[:120]) if text else dock(VOICE_MSG, 3)
        except Exception:
            log.exception("recording failed")
            dock(VOICE_MSG, 3)


if __name__ == "__main__":
    main()
