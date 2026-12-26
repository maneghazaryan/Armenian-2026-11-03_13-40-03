#!/usr/bin/env python3
"""Synthesise the interface sounds into Assets/Resources/Audio/fx_*.wav (own work, no samples).

    python3 Tools/gen_sounds.py     # standard library only
"""
import math
import struct
import wave
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "Assets" / "Resources" / "Audio"
RATE = 32000


def note(freq, start, length, volume=0.5, decay=6.0, overtone=0.25, glide=1.0):
    """A soft mallet-like tone; `glide` is the end pitch relative to the start pitch."""
    return freq, start, length, volume, decay, overtone, glide


def render(notes, tail=0.05):
    out = [0.0] * int(RATE * (max(n[1] + n[2] for n in notes) + tail))
    for freq, start, length, volume, decay, overtone, glide in notes:
        phase, count = 0.0, int(length * RATE)
        for i in range(count):
            t = i / count
            phase += 2 * math.pi * freq * (1 + (glide - 1) * t) / RATE
            env = min(1.0, i / (0.004 * RATE)) * math.exp(-decay * t) * min(1.0, (count - i) / (0.01 * RATE))
            tone = math.sin(phase) + overtone * math.sin(2 * phase) + overtone * 0.4 * math.sin(3 * phase)
            out[int(start * RATE) + i] += volume * env * tone
    return out


def save(name, samples):
    peak = max(1.0, max(abs(s) for s in samples) / 0.9)
    with wave.open(str(OUT / f"fx_{name}.wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(b"".join(struct.pack("<h", int(s / peak * 32767)) for s in samples))


C5, E5, G5, A5, C6, E6, G6 = 523.25, 659.25, 783.99, 880.0, 1046.5, 1318.5, 1568.0

SOUNDS = {
    # a letter or word tile falls into place
    "pop": [note(520, 0, 0.09, 0.4, 5, 0.1, 1.5)],
    # right answer: two rising notes
    "right": [note(G5, 0, 0.22, 0.4), note(C6, 0.09, 0.4, 0.45)],
    # several right answers in a row: a brighter run
    "combo": [note(G5, 0, 0.2, 0.35), note(C6, 0.07, 0.2, 0.35), note(E6, 0.14, 0.45, 0.4)],
    # wrong answer: low and soft, not a buzzer
    "wrong": [note(247, 0, 0.2, 0.45, 4, 0.35), note(196, 0.12, 0.32, 0.45, 5, 0.35)],
    # one star on the result screen
    "star": [note(A5, 0, 0.12, 0.3), note(E6, 0.05, 0.4, 0.35)],
    # lesson finished
    "done": [note(C5, 0, 0.3, 0.3), note(E5, 0.11, 0.3, 0.3), note(G5, 0.22, 0.3, 0.3),
             note(C6, 0.34, 0.8, 0.35, 5), note(E6, 0.34, 0.8, 0.2, 5), note(G6, 0.42, 0.7, 0.12, 5)],
}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for name, notes in SOUNDS.items():
        save(name, render(notes))
    print(", ".join(SOUNDS), "->", OUT)


if __name__ == "__main__":
    main()
