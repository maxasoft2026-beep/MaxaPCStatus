"""Прави www/img/planeti.jpg от tools/planeti.mjs (иска Node и Pillow)."""
import os, subprocess, tempfile
from PIL import Image

here = os.path.dirname(os.path.abspath(__file__))
out = os.path.join(here, "..", "src", "MaxaPCStatus.App", "www", "img", "planeti.jpg")
os.makedirs(os.path.dirname(out), exist_ok=True)
with tempfile.TemporaryDirectory() as d:
    raw = os.path.join(d, "p.raw")
    subprocess.run(["node", os.path.join(here, "planeti.mjs"), raw], check=True)
    Image.frombytes("RGB", (2048, 2048), open(raw, "rb").read()).save(out, quality=88, subsampling=0, optimize=True)
print(os.path.getsize(out))
