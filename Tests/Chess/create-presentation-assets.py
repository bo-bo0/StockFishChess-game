"""Rebuild the original chess silhouettes and synthetic sound cues (Pillow required).

No third-party artwork, fonts, samples, or network access are used.
"""
from pathlib import Path
import math
import struct
import wave
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/Chess/Art"


def piece(name, black):
    scale = 4
    image = Image.new("RGBA", (128 * scale, 128 * scale))
    draw = ImageDraw.Draw(image)
    fill = "#25383e" if black else "#f5f0df"
    edge = "#e3dfca" if black else "#22383c"
    detail = "#aebbb3" if black else "#65786f"

    def poly(points, color=fill, outline=edge, width=2):
        draw.polygon([(int(x * scale), int(y * scale)) for x, y in points], fill=color)
        if outline:
            draw.line([(int(x * scale), int(y * scale)) for x, y in points + [points[0]]], fill=outline, width=width * scale, joint="curve")

    def ellipse(box, color=fill, outline=edge, width=2):
        draw.ellipse(tuple(int(v * scale) for v in box), fill=color, outline=outline, width=width * scale)

    def line(points, color=detail, width=2):
        draw.line([(int(x * scale), int(y * scale)) for x, y in points], fill=color, width=width * scale, joint="curve")

    if name == "pawn":
        ellipse((47, 19, 81, 53))
        poly([(52, 56), (76, 56), (78, 74), (89, 96), (39, 96), (50, 74)])
        ellipse((43, 51, 85, 62))
    elif name == "knight":
        poly([(39, 98), (43, 84), (58, 65), (51, 57), (36, 65), (28, 55), (39, 40), (52, 31), (55, 17), (65, 25), (78, 21), (88, 36), (94, 58), (92, 77), (89, 98)])
        line([(67, 36), (78, 47), (82, 66), (76, 84)], width=3)
        ellipse((49, 39, 55, 45), edge, None)
        line([(31, 55), (42, 56)], edge)
    elif name == "bishop":
        poly([(39, 98), (49, 80), (54, 59), (74, 59), (79, 80), (89, 98)])
        poly([(64, 18), (78, 31), (83, 44), (77, 56), (64, 62), (51, 56), (45, 44), (50, 31)])
        line([(68, 27), (57, 47)], edge, 4)
        ellipse((59, 12, 69, 22))
        ellipse((45, 58, 83, 68))
    elif name == "rook":
        poly([(41, 98), (47, 52), (38, 45), (38, 22), (50, 22), (50, 34), (59, 34), (59, 22), (70, 22), (70, 34), (79, 34), (79, 22), (90, 22), (90, 45), (81, 52), (87, 98)])
        line([(45, 49), (83, 49)], edge)
        line([(50, 89), (78, 89)])
    elif name == "queen":
        poly([(41, 96), (46, 75), (34, 37), (52, 52), (64, 31), (76, 52), (94, 37), (82, 75), (87, 96)])
        ellipse((58, 17, 70, 29))
        ellipse((27, 26, 40, 39))
        ellipse((88, 26, 101, 39))
        ellipse((42, 69, 86, 80))
        line([(47, 87), (81, 87)])
    elif name == "king":
        poly([(38, 98), (49, 71), (47, 61), (37, 50), (41, 37), (53, 34), (64, 42), (75, 34), (87, 37), (91, 50), (81, 61), (79, 71), (90, 98)])
        poly([(59, 39), (59, 25), (49, 25), (49, 17), (59, 17), (59, 8), (69, 8), (69, 17), (79, 17), (79, 25), (69, 25), (69, 39)])
        ellipse((44, 65, 84, 76))
        line([(49, 87), (79, 87)])
    poly([(37, 96), (91, 96), (97, 106), (97, 113), (31, 113), (31, 106)])
    line([(39, 104), (89, 104)])
    path = ART / "Pieces" / (("black-" if black else "white-") + name + ".png")
    path.parent.mkdir(parents=True, exist_ok=True)
    image.resize((128, 128), Image.Resampling.LANCZOS).save(path)


def sound(name, notes):
    rate = 22050
    samples = []
    for frequency, duration in notes:
        for i in range(int(rate * duration)):
            t = i / rate
            envelope = min(1, t / .008) * math.exp(-t * 22) * min(1, (duration - t) / .025)
            value = (math.sin(2 * math.pi * frequency * t) + .15 * math.sin(4 * math.pi * frequency * t)) * envelope * .3
            samples.append(struct.pack("<h", int(max(-1, min(1, value)) * 32767)))
    path = ART / "Audio" / (name + ".wav")
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(rate)
        output.writeframes(b"".join(samples))


if __name__ == "__main__":
    for black in (False, True):
        for name in ("pawn", "knight", "bishop", "rook", "queen", "king"):
            piece(name, black)
    sound("move", [(480, .10)])
    sound("capture", [(260, .12)])
    sound("castle", [(420, .08), (560, .10)])
    sound("check", [(660, .10), (830, .10)])
    sound("promotion", [(520, .10), (650, .10), (780, .15)])
    sound("game-over", [(520, .15), (420, .15), (650, .24)])
    print("Generated 12 original pieces and 6 synthetic sound cues.")
