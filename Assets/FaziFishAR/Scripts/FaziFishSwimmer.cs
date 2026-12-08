using System.Collections.Generic;
using UnityEngine;

namespace FaziRiver.AR
{
    public class FaziFishSwimmer : MonoBehaviour
    {
        public bool followPath=true;
        [Min(0)] public float hoverHeight=.12f;
        [Min(0)] public float radiusX=.02f, radiusZ=.032f, bobHeight=.006f;
        [Min(1)] public float lapSeconds=10;
        [Min(0)] public float tailAmplitude=.005f;
        [Min(.1f)] public float tailFrequency=1.6f;
        public float phase;
        public bool naturalMotion=true;
        [System.NonSerialized] public Vector3 socialOffset;
        [System.NonSerialized] public float activity=1;
        readonly List<DeformedMesh> meshes=new List<DeformedMesh>();
        bool initialized;
        float minX, length;
        Bounds restingBounds;
        // Cached in swimmer-local space, not renderer world AABBs (which
        // change with heading). Used only by the linked AR river.
        public Bounds RestingBounds { get { Initialize(); return restingBounds; } }

        class DeformedMesh
        {
            public MeshFilter filter;
            public Mesh original, copy;
            public Vector3[] points, normals, output, outputNormals;
            public Matrix4x4 toRoot, fromRoot, normalToRoot, normalFromRoot;
        }
        void OnEnable() { if(Application.isPlaying) { Initialize(); EvaluateAt(Time.time); } }
        void Update() { EvaluateAt(Time.time); }
        public void Initialize()
        {
            if(initialized)return;
            initialized=true;
            float maxX=float.NegativeInfinity;minX=float.PositiveInfinity;
            bool hasBounds=false;
            foreach(var filter in GetComponentsInChildren<MeshFilter>(true))
            {
                var source=filter.sharedMesh;
                if(!source || !source.isReadable)
                { Debug.LogError("Fish mesh must be Read/Write Enabled: "+filter.name,this); continue; }
                var data=new DeformedMesh{filter=filter,original=source,copy=Instantiate(source)};
                data.copy.name=source.name+"_SwimRuntime";data.copy.MarkDynamic();
                data.toRoot=transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                data.fromRoot=data.toRoot.inverse;
                data.normalToRoot=data.fromRoot.transpose;data.normalFromRoot=data.toRoot.transpose;
                data.points=source.vertices;data.normals=source.normals;
                data.output=new Vector3[data.points.Length];data.outputNormals=new Vector3[data.points.Length];
                for(int i=0;i<data.points.Length;i++)
                {
                    data.points[i]=data.toRoot.MultiplyPoint3x4(data.points[i]);
                    data.normals[i]=data.normalToRoot.MultiplyVector(data.normals[i]).normalized;
                    minX=Mathf.Min(minX,data.points[i].x);maxX=Mathf.Max(maxX,data.points[i].x);
                    if(!hasBounds){restingBounds=new Bounds(data.points[i],Vector3.zero);hasBounds=true;}
                    else restingBounds.Encapsulate(data.points[i]);
                }
                filter.sharedMesh=data.copy;meshes.Add(data);
            }
            if(!hasBounds){minX=-.05f;maxX=.05f;restingBounds=new Bounds(Vector3.zero,new Vector3(.1f,.03f,.03f));}
            length=Mathf.Max(.0001f,maxX-minX);
        }
        public void EvaluateAt(float time)
        {
            if(!initialized)Initialize();
            float cycles=time/Mathf.Max(1,lapSeconds)+phase;
            // Ease into a short rest each lap, then resume without a jump.
            float travel=naturalMotion?Mathf.Floor(cycles)+Mathf.SmoothStep(0,1,Mathf.Repeat(cycles,1)/.9f):cycles;
            float baseAngle=travel*Mathf.PI*2;
            float angle=baseAngle+(naturalMotion ? .12f*Mathf.Sin(baseAngle*2):0);
            if(followPath)
            {
                float rx=naturalMotion?Mathf.Max(.09f,radiusX):radiusX,rz=naturalMotion?Mathf.Max(.065f,radiusZ):radiusZ;
                transform.localPosition=new Vector3(rx*Mathf.Cos(angle),hoverHeight+bobHeight*Mathf.Sin(angle*2+phase),rz*Mathf.Sin(angle))+socialOffset;
                var direction=new Vector3(-rx*Mathf.Sin(angle),0,rz*Mathf.Cos(angle));
                if(direction.sqrMagnitude>.000001f)
                    transform.localRotation=HeadRotation(direction,Vector3.up);
            }
            float wave=time*tailFrequency*Mathf.PI*2+phase*Mathf.PI*2;
            float effort=naturalMotion ? Mathf.Clamp(.7f+.3f*Mathf.Cos(baseAngle*2),.35f,1)*activity:1;
            if(naturalMotion && Mathf.Repeat(cycles,1)>.9f)effort*=.3f;
            foreach(var data in meshes)
            {
                for(int i=0;i<data.points.Length;i++)
                {
                    var p=data.points[i];var n=data.normals[i];
                    // FBX coordinate conversion reverses Blender's X axis:
                    // these imported models have the head at +X, tail at -X.
                    float s=1-(p.x-minX)/length;
                    float weight=Mathf.Clamp01((s-.38f)/.62f);
                    float sin=Mathf.Sin(wave-s*6), cos=Mathf.Cos(wave-s*6);
                    float slope=-effort*tailAmplitude/length*(2*weight*(s>.38f && s<1 ? 1/.62f:0)*sin-6*weight*weight*cos);
                    p.z+=effort*tailAmplitude*weight*weight*sin;
                    // Small front-lateral fin flutter; original geometry stays intact.
                    if(naturalMotion)
                    {
                        float fin=Mathf.Exp(-Mathf.Pow((s-.28f)/.10f,2))*Mathf.SmoothStep(0,1,(Mathf.Abs(p.z)-length*.055f)/(length*.07f));
                        p.y+=length*.007f*fin*Mathf.Sin(wave*1.3f+Mathf.Sign(p.z));
                    }
                    n.x-=slope*n.z;
                    data.output[i]=data.fromRoot.MultiplyPoint3x4(p);
                    data.outputNormals[i]=data.normalFromRoot.MultiplyVector(n.normalized).normalized;
                }
                data.copy.vertices=data.output;data.copy.normals=data.outputNormals;
                data.copy.RecalculateBounds();
            }
        }
        public static Quaternion HeadRotation(Vector3 heading,Vector3 up)
        {
            heading=Vector3.ProjectOnPlane(heading,up).normalized;
            if(heading.sqrMagnitude<.1f)return Quaternion.identity;
            // Map the actual +X head axis to the travel tangent, preserving up.
            return Quaternion.LookRotation(Vector3.Cross(heading,up),up);
        }
        void OnDestroy()
        {
            foreach(var data in meshes)
            {
                if(data.filter && data.filter.sharedMesh==data.copy)data.filter.sharedMesh=data.original;
                if(data.copy) { if(Application.isPlaying)Destroy(data.copy);else DestroyImmediate(data.copy); }
            }
            meshes.Clear();
        }
    }
}
