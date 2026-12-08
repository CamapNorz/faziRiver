using UnityEngine;

namespace FaziRiver.AR
{
    internal static class FaziPortraitFrame
    {
        const float PortraitAspect = 9f / 16f;

        internal static Rect Fit(int width,int height)
        {
            // Desktop-only 9:16 review, pixel-snapped (608x1080 in 1920x1080).
            float w = Mathf.Clamp(Mathf.Round(height * PortraitAspect),1,Mathf.Max(1,width));
            return new Rect(Mathf.Floor((width-w)*.5f),0,w,Mathf.Max(1,height));
        }

        internal static Rect SafeArea()
        {
            Rect safe=Screen.safeArea;
            if(safe.width<1 || safe.height<1) safe=new Rect(0,0,Screen.width,Screen.height);
            if(Application.isMobilePlatform) return safe;
            var frame=Fit(Screen.width,Screen.height);
            float left=Mathf.Max(safe.xMin,frame.xMin),right=Mathf.Min(safe.xMax,frame.xMax);
            return right>left ? Rect.MinMaxRect(left,safe.yMin,right,safe.yMax) : frame;
        }

        internal static Rect PreviewCameraRect()
        {
            if(Application.isMobilePlatform) return new Rect(0,0,1,1);
            var v=Fit(Screen.width,Screen.height);
            float divisor=Mathf.Max(1,Screen.width);
            return new Rect(v.x/divisor,0,v.width/divisor,1);
        }

        internal static void DrawGutters()
        {
            if(Application.isMobilePlatform || Event.current.type!=EventType.Repaint) return;
            var frame=Fit(Screen.width,Screen.height);
            if(frame.width>=Screen.width) return;
            var oldMatrix=GUI.matrix;var oldColor=GUI.color;
            try
            {
                GUI.matrix=Matrix4x4.identity;GUI.color=new Color(.012f,.026f,.033f,1);
                GUI.DrawTexture(new Rect(0,0,frame.xMin,Screen.height),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(frame.xMax,0,Screen.width-frame.xMax,Screen.height),Texture2D.whiteTexture);
            }
            finally {GUI.matrix=oldMatrix;GUI.color=oldColor;}
        }
    }
}
