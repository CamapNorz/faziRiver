namespace FaziRiver.AR
{
    public sealed class FaziFishFact
    {
        public string feature,habitat,diet,note,url;
        public bool introduced;
        public FaziFishFact(string feature,string habitat,string diet,string note,string url,bool introduced=false)
        {this.feature=feature;this.habitat=habitat;this.diet=diet;this.note=note;this.url=url;this.introduced=introduced;}
    }
    public static class FaziFishFacts
    {
        // Concise paraphrases, checked 2026-11-18. No inference of a local census.
        public static readonly FaziFishFact[] All={
            new FaziFishFact("頭部較粗、口裂大；雄魚繁殖期體色較鮮明。","河川中下游、溝渠的緩流潭區或淺灘。","幼魚雜食；成魚偏食水生昆蟲、小魚蝦。","臺灣特有種。留意溪流的水質與棲地連通性。","https://fishdb.sinica.edu.tw/mobi/species.php?id=381031"),
            new FaziFishFact("幼魚體側的七條深色橫帶較明顯，成魚逐漸轉淡。","高溶氧溪流、深潭底層與石縫。","附著藻類及水生昆蟲。","臺灣特有種；名稱亦寫作臺灣石𩼧。","https://fishdb.sinica.edu.tw/taxon/380997-fishdb"),
            new FaziFishFact("體型小而側扁，後半身有深色縱帶。","低海拔緩流、池沼與有水草的溝渠。","附著藻類、浮游動物與水生昆蟲。","臺灣特有種；繁殖與淡水二枚貝密切相關。","https://fishdb.sinica.edu.tw/taxon/381019-fishdb"),
            new FaziFishFact("體型細長的小型銀鮈，觀察口部與體側斑紋。","中臺灣緩流、水渠與野塘，偏好近底層活動。","底棲無脊椎動物及有機碎屑。","臺灣特有種。已知分布集中烏溪水系；維持多樣棲地很重要。","https://fishdb.sinica.edu.tw/taxon/395247-fishdb"),
            new FaziFishFact("體側扁、背鰭長；本模型以尼羅口孵魚為代表。","適應力強，常見於溫暖的淡水水域。","浮游生物、藻類與水生植物碎屑。","吳郭魚是通稱，不能把所有吳郭魚都判為同一種；本介紹對應尼羅口孵魚。","https://fishdb.sinica.edu.tw/chi/species.php?id=381624",true),
            new FaziFishFact("口部呈吸盤狀、身體覆甲片，具有斑點花紋。","河川中下游緩流、溝渠與池湖。","以附著藻類及底層有機物為主。","外來觀賞魚。近似種及雜交個體不易只靠體色辨識；不要棄養或放流。","https://fishdb.sinica.edu.tw/chi/species.php?id=395254",true)
        };
        public static FaziFishFact Get(int index)=>All[UnityEngine.Mathf.Clamp(index,0,All.Length-1)];
    }
}
