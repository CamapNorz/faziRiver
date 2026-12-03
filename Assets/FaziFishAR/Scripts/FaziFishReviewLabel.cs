using UnityEngine;
namespace FaziRiver.AR
{
    public class FaziFishReviewLabel : MonoBehaviour
    {
        Font font;
        void Start(){font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft JhengHei","Arial"},24);}
        void OnGUI()
        {
            var style=new GUIStyle{font=font,fontSize=Mathf.RoundToInt(Screen.height*.035f)};style.normal.textColor=Color.white;
            GUI.Label(new Rect(24,20,Screen.width-48,60),"六魚游動展示｜離線檢查",style);
            style.fontSize=Mathf.RoundToInt(Screen.height*.022f);
            GUI.Label(new Rect(24,Screen.height-48,Screen.width-48,40),"各自繞游、浮動與擺尾 · 此場景用於動畫檢查，實際辨識請開啟 FaziRiver_FishAR。",style);
        }
    }
}
