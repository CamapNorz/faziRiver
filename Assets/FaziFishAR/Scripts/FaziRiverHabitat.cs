using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FaziRiver.AR
{
    // Stylised habitat, not a survey or a physical river simulation. No green palette.
    public sealed class FaziRiverHabitat : MonoBehaviour
    {
        readonly List<Material> ownedMaterials=new List<Material>();
        readonly List<Mesh> ownedMeshes=new List<Mesh>();
        readonly List<Transform> reeds=new List<Transform>();
        Renderer[] surfaces;
        MaterialPropertyBlock block;
        public static Shader WaterShader;
        public int species;
        public void Build(int index,float width)
        {
            species=index;
            block=new MaterialPropertyBlock();
            var sand=Material("River sand",new Color(.43f,.35f,.26f));
            var stone=Material("River stones",new Color(.32f,.35f,.41f));
            var amber=Material("Dry amber reeds",new Color(.58f,.36f,.16f));
            var water=new Material(WaterShader ? WaterShader:Shader.Find("FaziRiver/FlowingWater"));ownedMaterials.Add(water);
            water.SetColor("_BaseColor",new Color(.13f,.34f,.63f,.30f));
            Disc("Riverbed",width*.59f,-.006f,sand,true);
            Disc("Flowing water and light",width*.60f,.018f,water,false);
            var rng=new System.Random(1729+index);
            var combine=new List<CombineInstance>();
            var template=RockMesh();ownedMeshes.Add(template);
            for(int n=0;n<28;n++)
            {
                float a=(float)rng.NextDouble()*Mathf.PI*2;
                float r=width*(.30f+(float)rng.NextDouble()*.26f);
                float size=width*(.025f+(float)rng.NextDouble()*(index==1?.08f:.045f));
                combine.Add(new CombineInstance{mesh=template,transform=Matrix4x4.TRS(new Vector3(Mathf.Cos(a)*r,.003f,Mathf.Sin(a)*r),Quaternion.Euler(0,n*137,0),new Vector3(size,size*.5f,size*.8f))});
            }
            var rocks=new Mesh{name="Combined habitat gravel"};rocks.CombineMeshes(combine.ToArray());ownedMeshes.Add(rocks);Surface("Gravel",rocks,stone);
            if(index==2 || index==3)
                for(int n=0;n<9;n++)
                {
                    var blade=new Mesh{name="Amber bank blade"};
                    float length=width*(.18f+.05f*(n%3));float half=width*.008f;
                    blade.vertices=new[]{new Vector3(-half,0,0),new Vector3(half,0,0),new Vector3(half*.5f,length*.55f,.003f),new Vector3(-half*.5f,length*.55f,.003f),new Vector3(.009f,length,.008f)};
                    blade.triangles=new[]{0,2,1,0,3,2,3,4,2};blade.RecalculateNormals();ownedMeshes.Add(blade);
                    var obj=Surface("Amber bank vegetation",blade,amber);
                    float angle=(n*.32f+.15f)*Mathf.PI;obj.transform.localPosition=new Vector3(Mathf.Cos(angle)*width*.49f,0,Mathf.Sin(angle)*width*.49f);
                    obj.transform.localRotation=Quaternion.Euler(0,n*77,0);reeds.Add(obj.transform);
                }
            surfaces=GetComponentsInChildren<Renderer>();
        }
        Material Material(string label,Color color)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=label};
            m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.2f);
            FaziFishExhibit.MakeTransparent(m);ownedMaterials.Add(m);return m;
        }
        void Disc(string label,float radius,float y,Material mat,bool irregular)
        {
            const int count=64;var vertices=new Vector3[count+1];var uv=new Vector2[count+1];var triangles=new int[count*3];
            vertices[0]=new Vector3(0,y,0);uv[0]=new Vector2(.5f,.5f);
            for(int i=0;i<count;i++)
            {
                float a=i*Mathf.PI*2/count;float r=radius*(irregular?1+.04f*Mathf.Sin(a*7):1);
                vertices[i+1]=new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);uv[i+1]=new Vector2(Mathf.Cos(a)*.5f+.5f,Mathf.Sin(a)*.5f+.5f);
                triangles[i*3]=0;triangles[i*3+1]=(i+1)%count+1;triangles[i*3+2]=i+1;
            }
            var mesh=new Mesh{name=label};mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateNormals();ownedMeshes.Add(mesh);Surface(label,mesh,mat);
        }
        GameObject Surface(string label,Mesh mesh,Material mat)
        {
            var obj=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));obj.transform.SetParent(transform,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;obj.GetComponent<Renderer>().sharedMaterial=mat;
            obj.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;return obj;
        }
        public static Mesh RockMesh()
        {
            var mesh=new Mesh();var v=new List<Vector3>();var t=new List<int>();
            for(int row=0;row<=4;row++)for(int col=0;col<8;col++)
            {float a=col*Mathf.PI/4;float b=row*Mathf.PI/4;v.Add(new Vector3(Mathf.Sin(b)*Mathf.Cos(a),Mathf.Cos(b),Mathf.Sin(b)*Mathf.Sin(a)));}
            for(int row=0;row<4;row++)for(int col=0;col<8;col++)
            {int a=row*8+col,b=row*8+(col+1)%8;t.AddRange(new[]{a,b,a+8,b,b+8,a+8});}
            mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();return mesh;
        }
        void Update(){for(int i=0;i<reeds.Count;i++)reeds[i].localRotation=Quaternion.Euler(Mathf.Sin(Time.time*1.2f+i)*6,i*77,0);}
        public void SetVisibility(float alpha,bool shown)
        {
            if(surfaces==null)return;
            foreach(var r in surfaces)
            {
                r.enabled=shown && alpha>.005f;
                var c=r.sharedMaterial.GetColor("_BaseColor");c.a*=alpha;
                block.Clear();block.SetColor("_BaseColor",c);block.SetFloat("_Fade",alpha);r.SetPropertyBlock(block);
            }
        }
        void OnDestroy(){foreach(var m in ownedMaterials)if(m)Destroy(m);foreach(var m in ownedMeshes)if(m)Destroy(m);}
    }
}
