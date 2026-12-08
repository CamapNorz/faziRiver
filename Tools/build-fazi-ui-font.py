"""Subset Noto Sans CJK TC Regular (fontTools required); see bundled OFL."""
import re
import sys
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTCollection

root = Path(__file__).resolve().parents[1] / "Assets/FaziFishAR"
source = Path(sys.argv[1])
fonts = TTCollection(source).fonts
font = next(f for f in fonts if f["name"].getDebugName(1) == "Noto Sans CJK TC")
paths = [*root.joinpath("Scripts").glob("*.cs"), root / "Scenes/FaziRiver_FishAR.unity"]
text = "\n".join(p.read_text(encoding="utf-8-sig") for p in paths)
text = re.sub(r"\\u([0-9a-fA-F]{4})", lambda m: chr(int(m.group(1),16)), text)
required = set(range(0x20,0x7f)) | {ord(c) for c in text if ord(c)>0x7f and not c.isspace()}
# The alternate glyph in the source fact table is displayed as 賓.
required.discard(0x29F27)
supported = set(font.getBestCmap())
assert not (required - supported), [f"{chr(c)} U+{c:X}" for c in sorted(required-supported)]
family = "Fazi Field Guide TC"
replacements = {1:family, 2:"Regular", 3:family+" Regular 1.0", 4:family+" Regular", 6:"FaziFieldGuideTC-Regular", 16:family, 17:"Regular", 18:family+" Regular", 21:family, 22:"Regular"}
for rec in font["name"].names:
    if rec.nameID in replacements:
        rec.string = replacements[rec.nameID]
cff = font["CFF "].cff
cff.fontNames[:] = ["FaziFieldGuideTC-Regular"]
top = cff.topDictIndex[0]
top.FullName = family + " Regular"
top.FamilyName = family
ss = subset.Subsetter()
ss.options.name_IDs = ["*"]
ss.populate(unicodes=sorted(required))
ss.subset(font)
assert required <= set(font.getBestCmap())
out = root / "Resources/FaziFieldGuideTC.otf"
font.save(out)
print(len(required),"mapped glyphs,", out.stat().st_size,"bytes")
