"""Static HUD, bundled glyph and portrait layout checks (Pillow/fontTools)."""
from pathlib import Path
import re
from PIL import ImageFont
from fontTools.ttLib import TTFont
root=Path(__file__).resolve().parents[1]/'Assets/FaziFishAR'
hud=(root/'Scripts/FaziRiverInterface.cs').read_text()
loc=(root/'Scripts/FaziUiLocale.cs').read_text()
scene=(root/'Scenes/FaziRiver_FishAR.unity').read_text()
controller=(root/'Scripts/FaziFishARController.cs').read_text()
token=r'\$?"(?:\\.|[^"\\])*"'
pairs=re.findall(r'L\(('+token+r')\s*,\s*('+token+r')',hud)
assert len(pairs)==38,len(pairs)
known={x for p in pairs for x in p}|{'"Vuforia 啟動中"'}
for t in re.findall(token,hud):
    assert not re.search('[\u3400-\u9fff]',t) or t in known,t
states=set(re.findall(r'(?:status|pendingInitFailure)\s*=\s*\$?"([^"]+)"',controller))
states |= {'六張圖卡已載入 · 請將鏡頭朝向圖卡','追蹤 {names.Count}/{fish.Length} 張圖卡：'}
notices=dict(re.findall(r'\("([^"]+)","([^"]+)"\)',loc[loc.index('Notices'):loc.index('public string Status')]))
assert len(states)==len(notices)==18
for state in states: assert sum(state.startswith(x) for x in notices)==1,state
android_prefixes=('尚未設定掃描','掃描設定不完整','掃描啟動失敗','圖卡載入失敗。')
android_statuses=[(next(s for s in states if s.startswith(x)),notices[x]) for x in android_prefixes]
assert hud.count('locale.Toggle()')==loc.count('PlayerPrefs.Save()')==1
fish=re.findall(r'\("(0[1-6]_[^"]+)","([^"]+)","(\d+)",',loc)
assert [x[0] for x in fish]==re.findall(r'^  - id: (\S+)',scene,re.M)
assert [x[1] for x in fish]==['Taiwan chub','Taiwan striped barb','Taiwan bitterling','Central Taiwan gudgeon','Nile tilapia','Amazon sailfin catfish']
assert [x[2] for x in fish]==['381031','380997','381019','395247','381624','395254']
sans=root/'Resources/FaziFieldGuideTC.otf'
cmap=set(TTFont(sans).getBestCmap())
assert all(ord(c) in cmap for t in re.findall(token,hud+loc) for c in t)
assert all(ord(c) in cmap for row in android_statuses for line in row for c in line)
assert all(term not in line for row in android_statuses for line in row
           for term in ('License Key','Vuforia Configuration','Build Scene','Play'))
font=ImageFont.truetype(str(sans),15)
notice_font=ImageFont.truetype(str(sans),13)
for W,H,cap in [(390,693,4),(390,643,4),(1080,1920,4),(608,1080,1.35)]:
    scale=min(cap,max(.62,min(W/420,H/515))); w=W/scale
    nav=(w-46)/4
    assert all(font.getlength(x)<nav-8 for x in ('Guide','Scan','Demo','Settings','English','繁體中文'))
    badge_text_width=min(w-28,500)-20
    for zh,en in android_statuses:
        # Unity wraps CJK between glyphs and English at spaces. Dock body has two lines.
        assert any(max(notice_font.getlength(zh[:i]),notice_font.getlength(zh[i:])) <= badge_text_width
                   for i in range(1,len(zh))),zh
        words=en.split()
        assert any(max(notice_font.getlength(' '.join(words[:i])), notice_font.getlength(' '.join(words[i:]))) <= badge_text_width
                   for i in range(1,len(words))),en
    available=(w-40)/3-8
    for _,name,_ in fish:
        words=name.split()
        assert font.getlength(name)<=available or any(font.getlength(' '.join(words[:i]))<=available and font.getlength(' '.join(words[i:]))<=available for i in range(1,len(words))),name
    print(f'{W}x{H}: six common names fit up to two lines; control height {52*scale:.1f}px')
print('PASS: 38 pairs, 18 camera notices, six verified source names and packaged glyphs')
