"""python -I tools/make_icon.py: draws release/icon.png (256x256): a red warning panel like the game's tip pop-up, with a heartbeat
line that keeps going (the lobby stays alive). Our own art, no game assets."""
import os
from PIL import Image, ImageDraw, ImageFilter

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
S = 4 * 256
img = Image.new("RGB", (S, S), (8, 10, 12))
d = ImageDraw.Draw(img)
# the panel
d.rectangle([int(S * .08), int(S * .22), int(S * .92), int(S * .78)], fill=(120, 16, 16), outline=(230, 40, 40), width=S // 60)
# header bars (stand-ins for text)
d.rectangle([int(S * .16), int(S * .30), int(S * .62), int(S * .36)], fill=(20, 6, 6))
d.rectangle([int(S * .16), int(S * .40), int(S * .46), int(S * .44)], fill=(60, 10, 10))
# heartbeat that goes flat
y0 = S * .60
pts = [(S * .14, y0), (S * .24, y0), (S * .29, y0 - S * .12), (S * .35, y0 + S * .10), (S * .40, y0), (S * .54, y0), (S * .59, y0 - S * .12), (S * .65, y0 + S * .10), (S * .70, y0), (S * .86, y0)]
glow = Image.new("RGB", (S, S), (0, 0, 0))
g = ImageDraw.Draw(glow)
g.line(pts, fill=(140, 60, 0), width=S // 22, joint="curve")
glow = glow.filter(ImageFilter.GaussianBlur(S // 50))
img = Image.composite(glow, img, glow.convert("L").point(lambda v: 255 if v > 8 else 0))
d = ImageDraw.Draw(img)
d.line(pts, fill=(255, 106, 0), width=S // 55, joint="curve")
img = img.resize((256, 256), Image.LANCZOS)
img.save(os.path.join(R, "release", "icon.png"))
print("icon written")
