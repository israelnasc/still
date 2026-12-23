"""Still's XP-era icon, drawn from editable shapes without external assets."""
from pathlib import Path
from io import BytesIO
import struct
from PIL import Image, ImageDraw, ImageFilter

root = Path(__file__).resolve().parent
(root / 'artifacts').mkdir(exist_ok=True)
S = 4
image = Image.new('RGBA', (256*S, 256*S))

def points(coords):
    return [(round(x*S), round(y*S)) for x, y in coords]

def gradient(coords, top, bottom, outline=None, width=1):
    mask = Image.new('L', image.size)
    ImageDraw.Draw(mask).polygon(points(coords), fill=255)
    lo, hi = min(p[1] for p in coords)*S, max(p[1] for p in coords)*S
    layer = Image.new('RGBA', image.size)
    d = ImageDraw.Draw(layer)
    for y in range(max(0, int(lo)), min(256*S, int(hi)+1)):
        t = (y-lo)/max(1, hi-lo)
        c = tuple(round(a+(b-a)*t) for a, b in zip(top, bottom))
        d.line((0, y, 256*S, y), fill=c)
    image.alpha_composite(Image.composite(layer, Image.new('RGBA', image.size), mask))
    if outline:
        ImageDraw.Draw(image).line(points(coords+[coords[0]]), fill=outline, width=round(width*S), joint='curve')

def line(coords, color, width=1):
    ImageDraw.Draw(image).line(points(coords), fill=color, width=round(width*S), joint='curve')

shadow = Image.new('RGBA', image.size)
ImageDraw.Draw(shadow).ellipse((38*S, 218*S, 232*S, 244*S), fill=(10, 24, 57, 100))
image.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(5*S)))

# Saturated colours, an elevated perspective, and white glints match XP's icon language.
glass = [(68,48),(190,48),(184,77),(170,98),(143,127),(168,153),(184,178),(190,211),(68,211),(74,178),(89,153),(114,127),(88,99),(74,77)]
gradient(glass, (230,250,255,255), (104,179,226,255), '#214f92', 3)
gradient([(164,53),(185,53),(178,78),(164,100),(140,127),(166,157),(180,182),(184,207),(164,207),(159,179),(147,158),(129,130),(129,122),(153,92)], (158,210,246,210), (44,123,194,240))
gradient([(81,64),(177,64),(169,84),(151,103),(130,119),(121,119),(99,99),(86,80)], (255,227,126,255), (218,139,30,255), '#b57b25')
gradient([(81,202),(91,183),(113,164),(126,153),(140,166),(163,184),(177,202)], (255,224,114,255), (224,146,26,255), '#b27620')
line([(126,122),(127,159)], '#f7c657', 4)
line([(95,193),(124,169),(132,168)], '#fff0a0', 3)
line([(80,56),(85,77),(99,96),(113,110)], (255,255,255,235), 6)
line([(111,143),(94,164),(85,185)], (246,254,255,220), 5)
line([(176,170),(181,193)], (207,241,255,220), 3)

for y in (28, 207):
    gradient([(49,y+8),(188,y+8),(207,y+20),(207,y+29),(67,y+29),(49,y+19)], (37,103,201,255), (8,47,123,255), '#123c7a', 2)
    gradient([(49,y+8),(68,y),(207,y+11),(188,y+20)], (151,211,255,255), (58,137,231,255), '#1c569c', 2)
    gradient([(49,y+8),(188,y+20),(188,y+29),(49,y+19)], (87,166,244,255), (22,83,176,255), '#184b92')
    line([(54,y+9),(186,y+20)], '#d2edff', 2)
    line([(70,y+2),(199,y+12)], '#b4dfff', 2)

image = image.resize((256,256), Image.Resampling.LANCZOS)
image.save(root / 'still-icon.png')
# Legacy icon frames must be DIBs: .NET Framework's Icon.ToBitmap can misdecode
# PNG-compressed small frames. Keep PNG compression only for large Explorer sizes.
frames = []
for size in (16, 20, 24, 32, 40, 48, 64, 128, 256):
    frame = image.resize((size, size), Image.Resampling.LANCZOS)
    buffer = BytesIO()
    if size <= 64:
        frame.save(buffer, format='ICO', sizes=[(size, size)], bitmap_format='bmp')
        ico = buffer.getvalue()
        length, offset = struct.unpack_from('<II', ico, 14)
        payload = ico[offset:offset + length]
    else:
        frame.save(buffer, format='PNG')
        payload = buffer.getvalue()
    frames.append((size, payload))
header = struct.pack('<HHH', 0, 1, len(frames))
entries = []
offset = 6 + 16 * len(frames)
for size, payload in frames:
    entries.append(struct.pack('<BBBBHHII', size % 256, size % 256, 0, 0, 1, 32, len(payload), offset))
    offset += len(payload)
(root / 'still.ico').write_bytes(header + b''.join(entries) + b''.join(payload for _, payload in frames))
image.resize((48,48), Image.Resampling.LANCZOS).save(root / 'artifacts' / 'icon-preview.png')
