"""Key a fan's pose sheet (gen-fan-poses.sh) and check its cells against cell 1, the size ruler.

python fan-cells.py <fan-<fan>-poses.png> [magenta]

Out, beside it: <name>-keyed.png (transparent) and <name>-check.png (each cell on grey with its box). Prints each cell's
height and width as a share of cell 1's; a front-view cell more than GATE off cell 1 is flagged to look at (raised arms,
a lifted present or a curled-up ball change the box on purpose, so a flag is a prompt to look, not a verdict).
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, str(Path(__file__).resolve().parent))  # petlib sits beside the tools, also under python -I
from petlib import key, key_magenta

GATE = 0.08


def main():
    src = Path(sys.argv[1])
    img = Image.open(src).convert("RGB").resize((1536, 1024), Image.LANCZOS)  # codex's own size, brought back as a whole
    a = key_magenta(img) if "magenta" in sys.argv[2:] else key(img)
    Image.fromarray(a.round().astype(np.uint8)).save(src.with_name(src.stem + "-keyed.png"))
    check = Image.new("RGB", (1536, 1024), (150, 150, 150))
    d = ImageDraw.Draw(check)
    boxes = []
    for i in range(6):
        x, y = 512 * (i % 3), 512 * (i // 3)
        c = a[y:y + 512, x:x + 512]
        on = c[..., 3] > 76
        if on.sum() < 500:
            boxes.append(None)
            continue
        ys, xs = np.nonzero(on)
        boxes.append((xs.min() + x, ys.min() + y, xs.max() + x, ys.max() + y))
    base = Image.fromarray(a.round().astype(np.uint8))
    check.paste(base, (0, 0), base)
    h1, w1 = boxes[0][3] - boxes[0][1], boxes[0][2] - boxes[0][0]
    for i, b in enumerate(boxes):
        if b is None:
            print(f"cell {i + 1}: empty")
            continue
        h, w = (b[3] - b[1]) / h1, (b[2] - b[0]) / w1
        edge = b[0] % 512 < 8 or b[1] % 512 < 8 or b[2] % 512 > 503 or b[3] % 512 > 503
        flag = (" LOOK" if abs(h - 1) > GATE else "") + (" TOUCHES EDGE" if edge else "")
        print(f"cell {i + 1}: height {h:.2f}, width {w:.2f} of cell 1{flag}")
        d.rectangle(b, outline=(255, 60, 60) if flag else (40, 200, 90), width=2)
        d.text((b[0] + 4, b[1] - 14), f"{i + 1}: h {h:.2f} w {w:.2f}", fill=(255, 255, 255))
    check.save(src.with_name(src.stem + "-check.png"))


main()
