using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FaziRiver.AR
{
    // Camera-aligned optics and a procedural freshwater exhibit, not new tracking geometry.
    // Live passthrough uses no bed/rocks, so a physical table or card is never replaced.
    internal sealed class FaziUnderwaterAtmosphere
    {
        const int Drifters=124;
        readonly Mesh backdrop,terrain,drift;
        readonly Material optics,substrate,particle;
        readonly Vector3[] pane=new Vector3[4];
        readonly Vector3[] driftVertices=new Vector3[Drifters*4];
        readonly Vector3[] driftSeeds=new Vector3[Drifters];
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        static readonly int Fade=Shader.PropertyToID("_Fade");
        static readonly int Immersive=Shader.PropertyToID("_Immersive");
        static readonly int Aspect=Shader.PropertyToID("_FrameAspect");
        public readonly Renderer[] surfaces;
        public FaziUnderwaterAtmosphere(Transform parent,Shader opticShader,Shader floorShader)
        {
            optics=new Material(opticShader){name="Borderless underwater light and distance",renderQueue=2800};
            optics.SetFloat("_FullViewOptics",1);
            substrate=new Material(floorShader){name="Distant freshwater substrate",renderQueue=2010};
            particle=new Material(opticShader){name="Suspended drift particles",renderQueue=3060};
            particle.SetFloat("_ParticleMode",1);
            backdrop=new Mesh{name="Continuous underwater camera field"};backdrop.MarkDynamic();
            backdrop.vertices=pane;backdrop.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            backdrop.triangles=new[]{0,1,2,0,2,3};
            terrain=BuildSubstrate();
            drift=new Mesh{name="Parallax drift – one draw call"};drift.MarkDynamic();
            var uv=new Vector2[Drifters*4];var triangles=new int[Drifters*6];var colours=new Color[Drifters*4];
            var rng=new System.Random(4913);
            for(int i=0;i<Drifters;i++)
            {
                int v=i*4,t=i*6;
                driftSeeds[i]=new Vector3((float)rng.NextDouble(),(float)rng.NextDouble(),(float)rng.NextDouble());
                uv[v]=Vector2.zero;uv[v+1]=Vector2.up;uv[v+2]=Vector2.one;uv[v+3]=Vector2.right;
                triangles[t]=v;triangles[t+1]=v+1;triangles[t+2]=v+2;triangles[t+3]=v;triangles[t+4]=v+2;triangles[t+5]=v+3;
                var colour=new Color(.43f+.30f*driftSeeds[i].z,.78f,.69f,.16f+.44f*(float)rng.NextDouble());
                for(int k=0;k<4;k++)colours[v+k]=colour;
            }
            drift.vertices=driftVertices;drift.uv=uv;drift.triangles=triangles;drift.colors=colours;
            surfaces=new[]{Create("Freshwater distance field",backdrop,optics,parent),
                Create("Offline-only broad underwater terrain",terrain,substrate,parent),
                Create("Foreground and distant suspended particles",drift,particle,parent)};
            Hide();
        }
        static Renderer Create(string title,Mesh mesh,Material mat,Transform parent)
        {
            var obj=new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));obj.transform.SetParent(parent,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.GetComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return renderer;
        }
        public void Hide()
        {foreach(var renderer in surfaces)renderer.enabled=false;}
        public void Tick(Camera cam,bool offline,float alpha,Vector3 origin,Vector3 up,float time)
        {
            if(!cam || alpha<.005f){Hide();return;}
            // Actual viewport projection including any asymmetric AR projection.
            float backDepth=Mathf.Lerp(cam.nearClipPlane,cam.farClipPlane,.90f);
            pane[0]=cam.ViewportToWorldPoint(new Vector3(0,0,backDepth));
            pane[1]=cam.ViewportToWorldPoint(new Vector3(0,1,backDepth));
            pane[2]=cam.ViewportToWorldPoint(new Vector3(1,1,backDepth));
            pane[3]=cam.ViewportToWorldPoint(new Vector3(1,0,backDepth));
            backdrop.vertices=pane;backdrop.RecalculateBounds();
            // A cloud of simple billboard specks in actual world space.
            Vector3 axis=Vector3.ProjectOnPlane(Vector3.right,up);
            if(axis.sqrMagnitude<.05f)axis=Vector3.ProjectOnPlane(Vector3.forward,up);
            axis.Normalize();var across=Vector3.Cross(up,axis).normalized;
            float span=offline?2.85f:1.15f;
            for(int i=0;i<Drifters;i++)
            {
                var seed=driftSeeds[i];float driftX=Mathf.Repeat(seed.x+time*(.009f+.008f*seed.y),1);
                var point=origin+axis*((driftX-.5f)*span)+across*((seed.y-.5f)*span*1.65f)
                    +up*(Mathf.Lerp(-.24f,.19f,seed.z)+Mathf.Sin(i*2.42f+time*.61f)*.016f);
                float size=Mathf.Lerp(.0012f,.0058f,seed.x*seed.x)*(offline?1:.65f);
                var right=cam.transform.right*size;var vertical=cam.transform.up*(size*.70f);
                int v=i*4;
                driftVertices[v]=point-right-vertical;driftVertices[v+1]=point-right+vertical;
                driftVertices[v+2]=point+right+vertical;driftVertices[v+3]=point+right-vertical;
            }
            drift.vertices=driftVertices;drift.RecalculateBounds();

            props.Clear();props.SetFloat(Fade,alpha);props.SetFloat(Immersive,offline?1:0);
            props.SetFloat(Aspect,Mathf.Max(.25f,cam.aspect));
            for(int i=0;i<surfaces.Length;i++)
            {
                surfaces[i].enabled=i!=1 || offline;
                surfaces[i].SetPropertyBlock(props);
            }
        }
        internal static float Floor(float x,float z)
        {
            // Quiet rolling cobbles rather than a strip with cross-section walls.
            float rolling=.041f*Mathf.Sin(x*2.8f+z*1.1f)+.033f*Mathf.Sin(z*5.2f-x*1.8f)
                +.012f*Mathf.Sin(x*17+z*13);
            return -.31f+rolling-Mathf.Max(0,z)*.042f;
        }
        static Mesh BuildSubstrate()
        {
            const int columns=47,rows=58;
            var verts=new List<Vector3>();var tex=new List<Vector2>();var colors=new List<Color>();var tris=new List<int>();
            Color grey=new Color(.48f,.59f,.54f,0), olive=new Color(.44f,.53f,.37f,0);
            for(int z=0;z<rows;z++)for(int x=0;x<columns;x++)
            {
                float px=(x/(columns-1f)-.5f)*10f,pz=Mathf.Lerp(-3.2f,8f,z/(rows-1f));
                verts.Add(new Vector3(px,Floor(px,pz),pz));
                tex.Add(new Vector2(px,pz));
                colors.Add(Color.Lerp(grey,olive,.5f+.5f*Mathf.Sin(px*7+pz*2.2f)));
                if(x>0 && z>0)
                {
                    int i=z*columns+x;tris.Add(i-columns-1);tris.Add(i-1);tris.Add(i-columns);
                    tris.Add(i-columns);tris.Add(i-1);tris.Add(i);
                }
            }
            var rock=FaziRiverHabitat.RockMesh();var rockVertices=rock.vertices;var rockTriangles=rock.triangles;
            var random=new System.Random(20145);
            for(int i=0;i<134;i++)
            {
                float x=i<20?((float)random.NextDouble()-.5f)*2.4f:((float)random.NextDouble()-.5f)*9;
                float z=i<20?-.72f+(float)random.NextDouble()*1.8f:-.15f+(float)random.NextDouble()*7.4f;
                bool outer=Mathf.Abs(x)>.63f || z>.56f;
                float size=.035f+(float)random.NextDouble()*(outer?.31f:.063f);
                var pos=new Vector3(x,Floor(x,z)-size*.29f,z);
                var rotation=Quaternion.Euler(i*7,i*137,i*11);
                int at=verts.Count;
                var tone=Color.Lerp(new Color(.23f,.36f,.37f,0),new Color(.51f,.56f,.44f,0),(float)random.NextDouble()*.8f);
                foreach(var v in rockVertices)
                {
                    var q=pos+rotation*Vector3.Scale(v,new Vector3(size*1.4f,size*.82f,size));
                    verts.Add(q);tex.Add(new Vector2(q.x+q.y*.5f,q.z+q.y*.7f));colors.Add(tone);
                }
                foreach(int t in rockTriangles)tris.Add(at+t);
            }
            Object.Destroy(rock);
            // Small freshwater grass clumps close to the substrate, never out of the water.
            for(int i=0;i<31;i++)
            {
                float x=((float)random.NextDouble()-.5f)*6.8f;
                float z=-.25f+(float)random.NextDouble()*5.2f;
                if(Mathf.Abs(x)<.36f && z<.16f)continue;
                for(int n=0;n<5;n++)
                {
                    float angle=n*2.39996f+i*.85f;
                    var side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var forward=Vector3.Cross(side,Vector3.up);
                    var basePoint=new Vector3(x,Floor(x,z)-.012f,z)+side*n*.011f;
                    float tall=.054f+(float)random.NextDouble()*.127f;
                    int at=verts.Count;
                    verts.Add(basePoint-side*.009f);verts.Add(basePoint+side*.009f);
                    var mid=basePoint+Vector3.up*(tall*.62f)+forward*(tall*.27f);
                    verts.Add(mid+side*.007f);verts.Add(mid-side*.007f);
                    verts.Add(basePoint+Vector3.up*tall+forward*(tall*.64f));
                    for(int k=0;k<5;k++)
                    {
                        tex.Add(new Vector2(x,z+k*.026f));
                        colors.Add(Color.Lerp(new Color(.17f,.31f,.16f,1),new Color(.40f,.57f,.27f,1),k/4f));
                    }
                    tris.AddRange(new[]{at,at+1,at+2,at,at+2,at+3,at+3,at+2,at+4});
                }
            }
            var mesh=new Mesh{name="Open freshwater terrain with scattered cobbles"};
            mesh.SetVertices(verts);mesh.SetUVs(0,tex);mesh.SetColors(colors);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }
        public void Dispose()
        {
            foreach(var mesh in new[]{backdrop,terrain,drift})if(mesh)Object.Destroy(mesh);
            foreach(var mat in new[]{optics,substrate,particle})if(mat)Object.Destroy(mat);
        }
    }
}
