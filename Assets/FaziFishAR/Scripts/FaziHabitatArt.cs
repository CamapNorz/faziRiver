using System;
using System.Collections.Generic;
using UnityEngine;

namespace FaziRiver.AR
{
    // Original stylised freshwater forms. No assigned species or sampled survey data.
    internal static class FaziHabitatArt
    {
        public const int ShellCount=9, LitterCount=20;
        public static Mesh Foreground(bool right)
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var leaf=new List<Vector2>();
            var colors=new List<Color>();var t=new List<int>();
            var rng=new System.Random(right?19347:5071);
            for(int i=0;i<(right?15:12);i++)
            {
                float offset=(float)rng.NextDouble()-.5f;
                var root=new Vector3(offset*.17f,0,((float)rng.NextDouble()-.5f)*.12f);
                float h=(right?.13f:.19f)+(float)rng.NextDouble()*(right?.25f:.245f);
                float w=(right?.006f:.011f)+(float)rng.NextDouble()*.010f;
                var tone=Color.Lerp(new Color(.055f,.18f,.105f,1),new Color(.27f,.39f,.16f,1),(float)rng.NextDouble());
                Blade(v,uv,leaf,colors,t,root,h,w,i*2.39996f,offset*.13f,tone,7);
            }
            var mesh=new Mesh{name=right?"Finely divided near freshwater grass":"Broad-leaved near freshwater grass"};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetUVs(1,leaf);mesh.SetColors(colors);mesh.SetTriangles(t,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            var bounds=mesh.bounds;bounds.Expand(.065f);mesh.bounds=bounds;
            return mesh;
        }

        // World-space placement: rooted below frame and deliberately confined to
        // side margins. The middle scan area and near fish are never planted over.
        public static void PlaceForeground(Transform t,Camera cam,bool right)
        {
            float depth=right?.56f:.45f;
            float x=right?.981f:.019f;
            var point=cam.ViewportToWorldPoint(new Vector3(x,.5f,depth));
            point.y=FaziUnderwaterAtmosphere.Floor(point.x,point.z)-.012f;
            float worldWidth=Vector3.Distance(cam.ViewportToWorldPoint(new Vector3(0,.5f,depth)),
                cam.ViewportToWorldPoint(new Vector3(1,.5f,depth)));
            // Slender in portrait, while retaining the vertical ridges and
            // asymmetry instead of moving full-width grass in front of a fish.
            float lateral=Mathf.Clamp(worldWidth*.70f,.12f,1);
            t.SetPositionAndRotation(point,Quaternion.Euler(0,right?-21:24,0));
            t.localScale=new Vector3(lateral,1,lateral);
        }

        public static void AddDistantPlants(List<Vector3> v,List<Vector2> uv,List<Vector2> leaf,List<Color> c,List<int> t)
        {
            var rng=new System.Random(1141);
            for(int i=0;i<32;i++)
            {
                float z=.69f+(float)rng.NextDouble()*4.10f;
                float x=(i%2==0?-1:1)*(.20f+(float)rng.NextDouble()*2.9f);
                var root=new Vector3(x,FaziUnderwaterAtmosphere.Floor(x,z)-.014f,z);
                for(int n=0;n<7;n++)
                {
                    float az=n*2.39996f+i*1.12f;
                    var basePoint=root+new Vector3(Mathf.Cos(az)*n*.014f,0,Mathf.Sin(az)*n*.014f);
                    float height=.17f+(float)rng.NextDouble()*.37f;
                    var ink=Color.Lerp(new Color(.048f,.128f,.102f,1),new Color(.15f,.26f,.17f,1),n/6f);
                    Blade(v,uv,leaf,c,t,basePoint,height,.010f+(float)rng.NextDouble()*.025f,az,0,ink,5);
                }
            }
        }
        static void Blade(List<Vector3> v,List<Vector2> uv,List<Vector2> leaf,List<Color> c,List<int> t,
            Vector3 root,float h,float width,float az,float lateral,Color colour,int segments)
        {
            var side=new Vector3(Mathf.Cos(az),0,Mathf.Sin(az));
            var bend=new Vector3(.55f+lateral,0,.80f);
            int start=v.Count;
            for(int i=0;i<=segments;i++)
            {
                float k=i/(float)segments;
                var middle=root+Vector3.up*(h*k)+bend*(h*.48f*k*k)+side*(h*.16f*Mathf.Sin(k*2.25f));
                float spread=width*(.47f+.63f*Mathf.Sin(k*3.14f))*Mathf.Pow(Mathf.Max(.025f,1-k),.37f);
                for(int n=0;n<3;n++)
                {
                    float u=n*.5f;
                    Vector3 p=middle+side*((u*2-1)*spread);
                    if(n==1)p+=bend*(spread*.26f);
                    v.Add(p);uv.Add(new Vector2(p.x+h,p.z+k*.03f));
                    leaf.Add(new Vector2(u,k));
                    var shade=colour*(.80f+.23f*k+(n==1?.17f:0));shade.a=1;c.Add(shade);
                    if(i>0 && n>0)
                    {
                        int id=start+i*3+n;
                        t.Add(id-4);t.Add(id-1);t.Add(id);
                        t.Add(id-4);t.Add(id);t.Add(id-3);
                    }
                }
            }
        }
        public static void AddSiltObjects(List<Vector3> v,List<Vector2> uv,List<Vector2> leaf,List<Color> c,List<int> tris)
        {
            var rng=new System.Random(32049);
            for(int i=0;i<LitterCount;i++)
            {
                float z=.01f+(float)rng.NextDouble()*1.5f,x=((float)rng.NextDouble()-.5f)*2.15f;
                float size=.022f+(float)rng.NextDouble()*.055f;
                var right=new Vector3(Mathf.Sin(i*1.92f),0,Mathf.Cos(i*1.92f));
                var forward=Vector3.Cross(right,Vector3.up);
                int at=v.Count;
                for(int n=0;n<=6;n++)
                {
                    float f=n/6f;float width=size*(.035f+.25f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(f*Mathf.PI)),.7f));
                    for(int b=0;b<3;b++)
                    {
                        var p=new Vector3(x,0,z)+forward*(f*size)+right*((b-1)*width+f*f*.010f);
                        p.y=FaziUnderwaterAtmosphere.Floor(p.x,p.z)+.007f+Mathf.Sin(f*2.7f)*(b==1?.008f:.004f);
                        v.Add(p);uv.Add(new Vector2(p.x,p.z));leaf.Add(Vector2.zero);
                        var tone=b==1?new Color(.37f,.34f,.23f,0):new Color(.29f,.265f,.145f,0);c.Add(tone);
                        if(n>0 && b>0){int id=at+n*3+b;tris.Add(id-4);tris.Add(id-1);tris.Add(id);tris.Add(id-4);tris.Add(id);tris.Add(id-3);}
                    }
                }
            }
            for(int i=0;i<ShellCount;i++)
            {
                float x=Mathf.Lerp(-.72f,.68f,i/(ShellCount-1f));
                float z=.04f+(float)rng.NextDouble()*.61f;
                float size=.010f+(float)rng.NextDouble()*.016f;
                var root=new Vector3(x,FaziUnderwaterAtmosphere.Floor(x,z)+size*.15f,z);
                Shell(v,uv,leaf,c,tris,root,size,Quaternion.Euler(i*17,51+i*122,i*31));
            }
        }
        static void Shell(List<Vector3> v,List<Vector2> uv,List<Vector2> leaf,List<Color> c,List<int> tri,
            Vector3 root,float size,Quaternion rotation)
        {
            const int steps=32, radial=7;
            int at=v.Count;
            for(int n=0;n<=steps;n++)
            {
                float f=n/(float)steps,a=f*15.7f;
                float r=size*Mathf.Pow(.14f+f*.86f,1.9f);
                var outward=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                var centre=outward*r;
                for(int j=0;j<radial;j++)
                {
                    float b=j/(float)radial*Mathf.PI*2;
                    float tube=size*(.045f+.247f*f*f);
                    var p=root+rotation*(centre+(outward*Mathf.Cos(b)+Vector3.forward*Mathf.Sin(b))*tube);
                    v.Add(p);uv.Add(new Vector2(p.x+p.y*.65f,p.z+p.y*.5f));leaf.Add(Vector2.zero);
                    float rib=.5f+.5f*Mathf.Sin(f*77+j*.24f);
                    c.Add(Color.Lerp(new Color(.21f,.24f,.205f,0),new Color(.58f,.59f,.40f,0),rib*.44f+.20f));
                    if(n==0)continue;
                    int prev=at+(n-1)*radial+j, curr=at+n*radial+j;
                    int nextPrev=at+(n-1)*radial+(j+1)%radial, nextCurr=at+n*radial+(j+1)%radial;
                    tri.Add(prev);tri.Add(curr);tri.Add(nextCurr);tri.Add(prev);tri.Add(nextCurr);tri.Add(nextPrev);
                }
            }
        }
    }
}
