using System;
using UnityEngine;
namespace FaziRiver.AR
{
    internal sealed class FaziUiLocale
    {
        const string Preference = "FaziRiver.UI.Language.v1";
        public bool English { get; private set; } = PlayerPrefs.GetInt(Preference, 0) == 1;
        public void Toggle()
        {
            English = !English;
            PlayerPrefs.SetInt(Preference, English ? 1 : 0);
            PlayerPrefs.Save();
        }
        public string Text(string zh, string en) => English ? en : zh;
        // Exact English common names from Academia Sinica Taiwan Fish Database.
        static readonly (string id,string name,string source,string feature,string habitat,string diet,string note)[] Fish = {
            ("01_Coarse_Head_Chub","Taiwan chub","381031","Broad head and large mouth; males brighten during breeding.","Slow pools and shallows in the middle and lower reaches of rivers and in channels.","Young fish eat a varied diet; adults favor aquatic insects, small fish and shrimp.","Endemic to Taiwan. Stream water quality and links between habitats matter."),
            ("02_Taiwan_Striped_Barb","Taiwan striped barb","380997","Young fish have seven dark bands along the sides, which fade as they mature.","Oxygen-rich streams, deeper pools and spaces between rocks.","Attached algae and aquatic insects.","Endemic to Taiwan. Some Chinese references use a variant spelling for the name."),
            ("03_Taiwan_Bitterling","Taiwan bitterling","381019","Small, flat-sided body with a dark stripe along the rear half.","Slow lowland waters, ponds, marshes and channels with plants.","Attached algae, zooplankton and aquatic insects.","Endemic to Taiwan. Breeding depends on freshwater bivalves."),
            ("04_Banarescu_Gudgeon","Central Taiwan gudgeon","395247","Small, slender body; observe the mouth and markings along the side.","Slow waters, channels and ponds in central Taiwan; often near the bottom.","Bottom-dwelling invertebrates and organic debris.","Endemic to Taiwan, with known records centered on the Wu River system. Protecting varied habitats matters."),
            ("05_Nile_Tilapia","Nile tilapia","381624","Flat-sided body and a long dorsal fin. This model depicts Nile tilapia.","Adaptable, commonly found in warm fresh water.","Plankton, algae and fragments of aquatic plants.","Tilapia is a common name for several fish. This entry is specifically for Nile tilapia."),
            ("06_Leopard_Sailfin_Pleco","Amazon sailfin catfish","395254","A suction-cup mouth, bony armor and a spotted pattern.","Slow middle and lower river reaches, channels, pools and lakes.","Mainly attached algae and organic material on the bottom.","Introduced aquarium fish. Similar species and hybrids are hard to identify by color alone. Do not abandon or release pet fish.")
        };
        public string Name(FishTarget t)
        {
            if (!English) return t.displayName;
            foreach (var f in Fish) if (f.id == t.id) return f.name;
            return string.IsNullOrEmpty(t.scientificName) ? "Fish" : t.scientificName;
        }
        public string Source(FishTarget t, FaziFishFact info)
        {
            if (English) foreach (var f in Fish) if(f.id == t.id) return "https://fishdb.sinica.edu.tw/eng/species.php?id=" + f.source;
            return info.url;
        }
        public string[] Facts(FishTarget t, FaziFishFact info)
        {
            if (!English) return new[] { info.feature, info.habitat, info.diet, info.note.Replace("\U00029F27", "賓") };
            foreach (var f in Fish) if(f.id == t.id) return new[] { f.feature, f.habitat, f.diet, f.note };
            return new[] {"Not available in English.", "Not available in English.", "Not available in English.", "See the source for this fish."};
        }
        static readonly (string prefix,string english)[] Notices = {
            ("離線預覽","Offline guide. Camera off."),
            ("尚未設定掃描","Scan isn't set up. Use Guide or Demo."),
            ("掃描設定不完整","Scan setup is incomplete. Use Guide or Demo."),
            ("請先在 Vuforia Configuration","Add the license in Vuforia Configuration."),
            ("ARCamera 尚未建立","Run Tools > Fazi Fish AR > Build Scene."),
            ("尚未找到電腦攝影機","No webcam found. Connect a camera and try again."),
            ("Vuforia 驅動載入失敗","Camera driver failed. The offline guide still works."),
            ("Vuforia 啟動中","Starting the camera. Keep the whole card in view."),
            ("請將鏡頭朝向圖卡","Point the camera at a fish card."),
            ("Vuforia SDK 尚未安裝","Install the Vuforia SDK to enable live scanning."),
            ("請允許使用攝影機","Allow camera access to scan cards."),
            ("未允許使用攝影機","Allow camera access in Settings, or use Guide."),
            ("掃描啟動失敗","Scan failed. Reopen the app or use Demo."),
            ("Vuforia 啟動失敗","Vuforia failed to start. Stop Play and retry."),
            ("圖卡載入失敗。","Cards failed to load. Reopen the app or use Demo."),
            ("圖卡載入失敗：","Fish cards could not load. The offline guide still works."),
            ("六張圖卡已載入","Fish cards ready. Point the camera at a card."),
            ("追蹤 ","Fish cards are being tracked.")
        };
        public string Status(string source)
        {
            if (!English) return source;
            if (source != null) foreach (var n in Notices) if(source.StartsWith(n.prefix, StringComparison.Ordinal)) return n.english;
            return "Status unavailable. You can still open the guide.";
        }
        public string CameraQuality(string source)
        {
            if (!English) return source;
            if (source != null && source.StartsWith("辨識中", StringComparison.Ordinal)) return "Tracking. Keep cards sharp and avoid glare.";
            if (source != null && source.StartsWith("追蹤較弱", StringComparison.Ordinal)) return "Tracking weak. Move closer and avoid glare.";
            return "Show the whole card. Use even light; avoid glare.";
        }
        public string Relation(string source)
        {
            if (!English) return source;
            if (source != null && source.StartsWith("魚群避讓已關閉", StringComparison.Ordinal)) return "Fish avoidance is off. Fish still swim.";
            if (source != null && source.Contains("原生與外來魚種同框")) return "Native and introduced fish in view. Do not release fish.";
            if (source != null && source.Contains("圖卡已串聯")) return "Cards linked. Fish keep space as they swim.";
            return "Place several cards flat to link the river.";
        }
    }
}
