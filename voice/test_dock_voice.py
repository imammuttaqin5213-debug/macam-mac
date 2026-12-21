import numpy as np

from dock_voice import Recorder

quiet = np.zeros(320, "float32")
voice = (0.2 * np.sin(np.arange(320) / 3)).astype("float32")


def first_state(blocks):
    r = Recorder(noise=0.004)
    for i, b in enumerate(blocks):
        if st := r.feed(b):
            return i, st


def test_speech_then_quiet_ends_after_07s():
    i, st = first_state([quiet] * 10 + [voice] * 30 + [quiet] * 60)
    assert st == "done" and 34 <= i - 40 <= 36


def test_silence_is_empty():
    assert first_state([quiet] * 450)[1] == "empty"


def test_parse_reply():
    from dock_voice import AI_ANSWER, AI_CMD, parse_reply

    assert parse_reply("CMD: buka Spotify") == (AI_CMD, "buka Spotify")
    assert parse_reply('**CMD:** "volume 30"') == (AI_CMD, "volume 30")
    assert parse_reply("ANSWER: Ibu kota Jepang adalah Tokyo.") == (AI_ANSWER, "Ibu kota Jepang adalah Tokyo.")
    assert parse_reply("Tokyo.\n") == (AI_ANSWER, "Tokyo.")


def test_soft_voice_is_heard():
    soft = (0.012 * np.sin(np.arange(320) / 3)).astype("float32")  # rms ~0.0085, a quiet voice
    r = Recorder(noise=0.003)
    assert any(r.feed(soft) for _ in range(1)) is False and r.heard


def test_room_hum_after_speech_ends_it():
    hum = (0.02 * np.sin(np.arange(320) / 3)).astype("float32")  # louder than thr, far under the voice
    i, st = first_state([quiet] * 10 + [voice] * 30 + [hum] * 100)
    assert st == "done" and i - 40 < 40


def test_parse_voice_reply():
    from dock_voice import AI_ANSWER, AI_CMD, parse_reply

    assert parse_reply("HEARD: bukakan spotify\nCMD: buka Spotify") == (AI_CMD, "buka Spotify")
    assert parse_reply("HEARD: siapa kamu\nANSWER: Aku asisten dock.") == (AI_ANSWER, "Aku asisten dock.")
    assert parse_reply("HEARD:") == (0, "")


def test_room_noise_alone_is_not_speech():
    from dock_voice import speech_over

    hum = (0.024 * np.random.default_rng(0).standard_normal(16000 * 8)).astype("float32")
    assert speech_over(hum) == "empty"
    assert speech_over(hum[:16000 * 3]) is None
