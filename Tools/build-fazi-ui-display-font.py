"""Create the Fazi Field Notes TC display-only glyph subset (fontTools)."""
import re
import sys
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTCollection

root = Path(__file__).resolve().parents[1] / "Assets/FaziFishAR"
font = next(f for f in TTCollection(sys.argv[1]).fonts if f["name"].getDebugName(1) == "Noto Serif CJK TC")
scene = (root / "Scenes/FaziRiver_FishAR.unity").read_text(encoding="utf-8-sig")
names = re.findall(r"displayName:\s+\"([^\"]+)\"",scene)
species = "".join(re.sub(r"\\u([0-9a-fA-F]{4})",lambda m:chr(int(m[1],16)),n) for n in names)
assert len(names) == 6
required = {ord(ch) for ch in "筏子溪把完整圖卡放進畫面展示設定" + species} | set(range(32,127))
assert required <= set(font.getBestCmap())
family = "Fazi Field Notes TC"
names = {1:family, 2:"Regular", 3:family+" Regular 1.0", 4:family+" Regular", 6:"FaziFieldNotesTC-Regular", 16:family, 17:"Regular", 18:family+" Regular", 21:family, 22:"Regular"}
for rec in font["name"].names:
    if rec.nameID in names:
        rec.string = names[rec.nameID]
cff = font["CFF "].cff
cff.fontNames[:] = ["FaziFieldNotesTC-Regular"]
top = cff.topDictIndex[0]
top.FullName = family + " Regular"
top.FamilyName = family
ss = subset.Subsetter()
ss.options.name_IDs = ["*"]
ss.populate(unicodes=sorted(required))
ss.subset(font)
assert required <= set(font.getBestCmap())
out = root / "Resources/FaziFieldNotesTC.otf"
font.save(out)
print(len(required), "mapped glyphs,", out.stat().st_size, "bytes")
