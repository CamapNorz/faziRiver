using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FaziRiver.AR
{
    // One continuous, open river. The tracked cards are spatial control points.
    [DefaultExecutionOrder(150)]
    public sealed class FaziLinkedRiver : MonoBehaviour
    {
        public readonly List<Vector3> centreline=new List<Vector3>();
        public readonly List<float> distances=new List<float>();
        public readonly List<float> widths=new List<float>();
        public readonly List<int> cardOrder=new List<int>();
        public Vector3 up=Vector3.up;
        public float length,halfWidth=.115f;
        public int VisibleCardCount {get;private set;}
        public Renderer[] surfaces {get;private set;}
        FaziFishARController controller;
        FaziFishExhibit exhibit;
        readonly List<int> candidates=new List<int>();
        readonly List<Vector3> knots=new List<Vector3>();
        readonly List<Material> materials=new List<Material>();
        readonly Dictionary<FaziFishExhibit.Presentation,SwimState> swimmers=new Dictionary<FaziFishExhibit.Presentation,SwimState>();
        Mesh bed,water,rocks,rockTemplate;
        MaterialPropertyBlock block;
        float rebuildAt,reorderAt,lastLoop;
        int mask=-1;
        class SwimState { public float distance; }
        public void Initialize(FaziFishARController owner,FaziFishExhibit presentation)
        {
            controller=owner;exhibit=presentation;block=new MaterialPropertyBlock();
            bed=new Mesh{name="Continuous sculpted riverbed"};bed.MarkDynamic();
            water=new Mesh{name="Continuous flowing river surface"};water.MarkDynamic();
            rocks=new Mesh{name="Combined stream rocks"};rocks.MarkDynamic();
            rockTemplate=FaziRiverHabitat.RockMesh();
            var bedShader=Resources.Load<Shader>("FaziRiverGravel");
            var bm=new Material(bedShader){name="Sand, gravel and raised banks"};bm.SetColor("_BaseColor",new Color(.61f,.52f,.39f,1));materials.Add(bm);
            var wm=new Material(owner.habitatWaterShader){name="Directional stream flow"};wm.SetColor("_BaseColor",new Color(.09f,.27f,.43f,.62f));materials.Add(wm);
            var rm=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Wet river rocks"};rm.SetColor("_BaseColor",new Color(.37f,.36f,.33f));rm.SetFloat("_Smoothness",.3f);FaziFishExhibit.MakeTransparent(rm);materials.Add(rm);
            surfaces=new[]{Surface("Riverbed and two banks",bed,bm),Surface("Flowing channel",water,wm),Surface("Stream rocks",rocks,rm)};
            SetVisible(false,0);
        }
        Renderer Surface(string label,Mesh mesh,Material mat)
        {
            var obj=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));obj.transform.SetParent(transform,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;var r=obj.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;return r;
        }
        public void Tick(bool active,float time)
        {
            if(!controller)return;
            if(!active){SetVisible(false,0);VisibleCardCount=0;return;}
            BuildPath();
            float alpha=0;foreach(var p in exhibit.presentations)alpha=Mathf.Max(alpha,p.alpha);
            if(centreline.Count<2){SetVisible(false,0);return;}
            if(Time.unscaledTime>=rebuildAt){BuildGeometry();rebuildAt=Time.unscaledTime+.10f;}
            AnimateFish(time);
            SetVisible(exhibit.habitats,alpha);
        }
        public void SetVisible(bool enabled,float alpha)
        {
            if(surfaces==null)return;
            foreach(var r in surfaces)
            {
                r.enabled=enabled && alpha>.005f;
                block.Clear();block.SetFloat("_Fade",alpha);
                var c=r.sharedMaterial.GetColor("_BaseColor");c.a*=alpha;block.SetColor("_BaseColor",c);r.SetPropertyBlock(block);
            }
        }
        void BuildPath()
        {
            candidates.Clear();int nextMask=0;up=Vector3.zero;float width=0;
            for(int i=0;i<exhibit.presentations.Count;i++)
            {
                var p=exhibit.presentations[i];if(!p.hasPose || p.alpha<.01f)continue;
                candidates.Add(i);nextMask|=1<<i;up+=p.anchor.up;width+=p.fish.printedWidthMetres;
            }
            VisibleCardCount=candidates.Count;centreline.Clear();distances.Clear();length=0;
            if(candidates.Count==0){cardOrder.Clear();mask=0;return;}
            up=up.sqrMagnitude>.01f?up.normalized:Vector3.up;
            halfWidth=width/candidates.Count*.575f;
            if(nextMask!=mask || Time.unscaledTime>=reorderAt){OrderCards(nextMask!=mask);mask=nextMask;reorderAt=Time.unscaledTime+.6f;}
            knots.Clear();float plane=0;foreach(int i in candidates)plane+=Vector3.Dot(exhibit.presentations[i].anchor.position,up);plane/=candidates.Count;
            foreach(int i in cardOrder){var pos=exhibit.presentations[i].anchor.position;knots.Add(pos+up*(plane-Vector3.Dot(pos,up)));}
            if(knots.Count==1)
            {
                var direction=Vector3.ProjectOnPlane(exhibit.presentations[cardOrder[0]].anchor.right,up).normalized;
                var centre=knots[0];knots.Clear();knots.Add(centre-direction*halfWidth*1.6f);knots.Add(centre+direction*halfWidth*1.6f);
            }
            else
            {
                // Open ends continue past the first and last cards.
                var first=(knots[1]-knots[0]).normalized;var last=(knots[knots.Count-1]-knots[knots.Count-2]).normalized;
                knots.Insert(0,knots[0]-first*halfWidth);knots.Add(knots[knots.Count-1]+last*halfWidth);
            }
            // Ignore coincident card centres rather than generating zero tangents.
            for(int i=knots.Count-1;i>0;i--)if(Vector3.Distance(knots[i],knots[i-1])<.008f)knots.RemoveAt(i);
            if(knots.Count<2)return;
            Vector3 lastPoint=knots[0];AddPoint(lastPoint);
            for(int i=1;i<knots.Count-1;i++)
            {
                var a=knots[i-1];var b=knots[i];var c=knots[i+1];
                float cut=Mathf.Min(Vector3.Distance(a,b),Vector3.Distance(b,c))*.46f;
                var entry=b-(b-a).normalized*cut;var exit=b+(c-b).normalized*cut;
                AddLine(lastPoint,entry);
                for(int j=1;j<=24;j++)
                {
                    float t=j/24f;AddPoint((1-t)*(1-t)*entry+2*(1-t)*t*b+t*t*exit);
                }
                lastPoint=exit;
            }
            AddLine(lastPoint,knots[knots.Count-1]);
            widths.Clear();
            for(int i=0;i<centreline.Count;i++)
            {
                float widthHere=halfWidth;
                if(i>0 && i+1<centreline.Count)
                {
                    var a=centreline[i]-centreline[i-1];var b=centreline[i+1]-centreline[i];
                    float angle=Vector3.Angle(a,b)*Mathf.Deg2Rad;
                    if(angle>.0001f)widthHere=Mathf.Min(halfWidth,(a.magnitude+b.magnitude)*.5f/angle*.54f);
                }
                widths.Add(Mathf.Max(.026f,widthHere));
            }
            for(int pass=0;pass<5;pass++)for(int i=1;i<widths.Count-1;i++)widths[i]=Mathf.Min(widths[i],(widths[i-1]+widths[i]*2+widths[i+1])/4);
        }
        void AddLine(Vector3 a,Vector3 b)
        {int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.012f));for(int i=1;i<=count;i++)AddPoint(Vector3.Lerp(a,b,(float)i/count));}
        void AddPoint(Vector3 point)
        {
            if(centreline.Count>0){float d=Vector3.Distance(centreline[centreline.Count-1],point);if(d<.0001f)return;length+=d;}
            centreline.Add(point);distances.Add(length);
        }
        void OrderCards(bool changed)
        {
            var best=new List<int>();float bestLength=float.PositiveInfinity;
            Search(new List<int>(),0,0,ref bestLength,best);
            if(!changed && cardOrder.Count==candidates.Count && OrderLength(cardOrder)<=bestLength*1.18f)return;
            if(cardOrder.Count>0 && best.Count>1)
            {
                int old=cardOrder[0];var origin=exhibit.presentations[old].anchor.position;
                if(Vector3.Distance(exhibit.presentations[best[best.Count-1]].anchor.position,origin)<Vector3.Distance(exhibit.presentations[best[0]].anchor.position,origin))best.Reverse();
            }
            cardOrder.Clear();cardOrder.AddRange(best);
        }
        float OrderLength(List<int> order)
        {float value=0;for(int i=1;i<order.Count;i++)value+=Vector3.Distance(exhibit.presentations[order[i-1]].anchor.position,exhibit.presentations[order[i]].anchor.position);return value;}
        void Search(List<int> route,int used,float distance,ref float bestLength,List<int> best)
        {
            if(distance>=bestLength)return;
            if(route.Count==candidates.Count){bestLength=distance;best.Clear();best.AddRange(route);return;}
            for(int j=0;j<candidates.Count;j++)if((used&(1<<j))==0)
            {
                int index=candidates[j];float d=route.Count==0?0:Vector3.Distance(exhibit.presentations[route[route.Count-1]].anchor.position,exhibit.presentations[index].anchor.position);
                route.Add(index);Search(route,used|(1<<j),distance+d,ref bestLength,best);route.RemoveAt(route.Count-1);
            }
        }
        public Vector3 Sample(float distance,out Vector3 tangent)
        {
            distance=Mathf.Clamp(distance,0,length);int hi=distances.BinarySearch(distance);
            if(hi<0)hi=~hi;hi=Mathf.Clamp(hi,1,centreline.Count-1);int lo=hi-1;
            float t=Mathf.InverseLerp(distances[lo],distances[hi],distance);
            tangent=(centreline[hi]-centreline[lo]).normalized;return Vector3.Lerp(centreline[lo],centreline[hi],t);
        }
        float Inset=>Mathf.Min(halfWidth*1.15f,length*.24f);
        float SwimLength=>Mathf.Max(.01f,length-2*Inset);
        public float LoopLength=>2*SwimLength+2*Mathf.PI*halfWidth*.48f;
        float WidthAt(float distance)
        {
            int hi=distances.BinarySearch(Mathf.Clamp(distance,0,length));if(hi<0)hi=~hi;hi=Mathf.Clamp(hi,1,distances.Count-1);
            return Mathf.Lerp(widths[hi-1],widths[hi],Mathf.InverseLerp(distances[hi-1],distances[hi],distance));
        }
        public Vector3 LoopPoint(float distance)
        {
            float radius=halfWidth*.48f,arc=Mathf.PI*radius;distance=Mathf.Repeat(distance,LoopLength);
            Vector3 tangent,centre;
            if(distance<SwimLength){centre=Sample(Inset+distance,out tangent);return centre+Vector3.Cross(up,tangent)*(WidthAt(Inset+distance)*.48f);}
            distance-=SwimLength;
            if(distance<arc){centre=Sample(length-Inset,out tangent);float a=distance/radius;return centre+Vector3.Cross(up,tangent)*(radius*Mathf.Cos(a))+tangent*(radius*Mathf.Sin(a));}
            distance-=arc;
            if(distance<SwimLength){centre=Sample(length-Inset-distance,out tangent);return centre-Vector3.Cross(up,tangent)*(WidthAt(length-Inset-distance)*.48f);}
            distance-=SwimLength;centre=Sample(Inset,out tangent);float angle=distance/radius;
            return centre-Vector3.Cross(up,tangent)*(radius*Mathf.Cos(angle))-tangent*(radius*Mathf.Sin(angle));
        }
        void AnimateFish(float time)
        {
            float loop=LoopLength;if(loop<.01f)return;
            for(int i=0;i<exhibit.presentations.Count;i++)
            {
                var p=exhibit.presentations[i];if(!p.hasPose || p.alpha<=0)continue;
                if(!swimmers.TryGetValue(p,out var state))
                {
                    float nearest=float.PositiveInfinity,start=0;
                    for(int n=0;n<centreline.Count;n++){float d=(centreline[n]-p.anchor.position).sqrMagnitude;if(d<nearest){nearest=d;start=distances[n];}}
                    start=Mathf.Clamp(start-Inset,0,SwimLength);
                    state=new SwimState{distance=i%2==0?start:SwimLength+Mathf.PI*halfWidth*.48f+(SwimLength-start)};swimmers.Add(p,state);
                }
                else if(lastLoop>.01f)state.distance=state.distance/lastLoop*loop;
                float speed=new[]{.025f,.021f,.022f,.019f,.023f,.015f}[i]*(1+.12f*Mathf.Sin(time*.35f+i));
                if(exhibit.interactions)
                    foreach(var other in exhibit.presentations)
                    {
                        if(other==p || other.alpha<.5f)continue;
                        var ahead=other.swimmer.transform.position-p.swimmer.transform.position;float distance=ahead.magnitude;
                        if(distance<.18f && distance>.0001f && Vector3.Dot(ahead/distance,p.swimmer.transform.right)>.65f && Vector3.Dot(other.swimmer.transform.right,p.swimmer.transform.right)>.5f)
                            speed*=Mathf.Clamp((distance-.07f)/.11f,.25f,1);
                    }
                state.distance=Mathf.Repeat(state.distance+Time.deltaTime*speed,loop);
                var direction=(LoopPoint(state.distance+.002f)-LoopPoint(state.distance-.002f)).normalized;
                float hover=i==5?.062f:.083f;
                p.swimmer.followPath=false;
                p.swimmer.transform.SetPositionAndRotation(LoopPoint(state.distance)+up*(hover+.002f*Mathf.Sin(time*.8f+i)),FaziFishSwimmer.HeadRotation(direction,up));
                p.swimmer.activity=.8f;
            }
            lastLoop=loop;
        }
        void BuildGeometry()
        {
            var bv=new List<Vector3>();var bu=new List<Vector2>();var bc=new List<Color>();var bt=new List<int>();
            var wv=new List<Vector3>();var wu=new List<Vector2>();var wt=new List<int>();
            float[] cross={-1.6f,-1.25f,-1,-.82f,0,.82f,1,1.25f,1.6f};
            float[] height={0,.012f,.006f,-.008f,-.015f,-.008f,.006f,.012f,0};
            for(int i=0;i<centreline.Count;i++)
            {
                Sample(distances[i],out var tangent);Vector3 side=Vector3.Cross(up,tangent);float width=widths[i]*(1+.045f*Mathf.Sin(distances[i]*23));
                for(int j=0;j<cross.Length;j++)
                {
                    float asymmetry=1+.05f*Mathf.Sin(distances[i]*31+j*.75f)*Mathf.Abs(cross[j]);
                    bv.Add(centreline[i]+side*(cross[j]*width*asymmetry)+up*(height[j]+.0015f*Mathf.Sin(distances[i]*97+j)));bu.Add(new Vector2(cross[j]*width,distances[i]));
                    bc.Add(Color.Lerp(new Color(.52f,.50f,.46f),Color.white,Mathf.Abs(cross[j])*.55f));
                    if(i>0 && j>0)Quad(bt,bv,(i-1)*9+j-1,(i-1)*9+j,i*9+j,i*9+j-1);
                }
                wv.Add(centreline[i]-side*width+up*.002f);wv.Add(centreline[i]+side*width+up*.002f);
                wu.Add(new Vector2(-1,distances[i]));wu.Add(new Vector2(1,distances[i]));
                if(i>0)Quad(wt,wv,(i-1)*2,(i-1)*2+1,i*2+1,i*2);
            }
            // Open upstream/downstream cross-sections: no circular basin caps.
            bed.Clear();bed.SetVertices(bv);bed.SetUVs(0,bu);bed.SetColors(bc);bed.SetTriangles(bt,0);bed.RecalculateNormals();bed.RecalculateBounds();
            water.Clear();water.SetVertices(wv);water.SetUVs(0,wu);water.SetTriangles(wt,0);water.RecalculateBounds();
            var combine=new List<CombineInstance>();var rng=new System.Random(8701);
            int count=Mathf.Clamp(Mathf.RoundToInt(length*120),32,160);
            for(int i=0;i<count;i++)
            {
                float s=(i+.4f)/count*length;var centre=Sample(s,out var t);var side=Vector3.Cross(up,t);
                float lateral=(i%2==0?-1:1)*WidthAt(s)*(.95f+(float)rng.NextDouble()*.39f);
                float size=.004f+(float)rng.NextDouble()*.011f;
                var pos=centre+side*lateral+up*(.005f+size*.13f);
                combine.Add(new CombineInstance{mesh=rockTemplate,transform=Matrix4x4.TRS(pos,Quaternion.LookRotation(t,up)*Quaternion.Euler(0,i*137,0),new Vector3(size,size*.55f,size*.85f))});
            }
            rocks.Clear();rocks.CombineMeshes(combine.ToArray());
        }
        void Quad(List<int> triangles,List<Vector3> vertices,int a,int b,int c,int d)
        {
            if(Vector3.Dot(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]),up)>0)triangles.AddRange(new[]{a,b,c,a,c,d});
            else triangles.AddRange(new[]{a,c,b,a,d,c});
        }
        void AddCap(bool end,List<Vector3> bv,List<Vector2> bu,List<Color> bc,List<int> bt,List<Vector3> wv,List<Vector2> wu,List<int> wt)
        {
            var centre=Sample(end?length:0,out var t);var side=Vector3.Cross(up,t);var forward=t*(end?1:-1);
            float[] radii={0,.82f,1,1.25f,1.6f};float[] heights={-.022f,-.012f,.022f,.035f,0};int start=bv.Count;
            for(int ring=0;ring<5;ring++)for(int n=0;n<=24;n++)
            {
                float a=n*Mathf.PI/24;var offset=side*Mathf.Cos(a)+forward*Mathf.Sin(a);
                bv.Add(centre+offset*(radii[ring]*halfWidth)+up*heights[ring]);bu.Add(new Vector2(Mathf.Cos(a)*radii[ring]*halfWidth,(end?length:0)+Vector3.Dot(offset,t)*radii[ring]*halfWidth));bc.Add(Color.Lerp(new Color(.52f,.50f,.46f),Color.white,radii[ring]*.55f));
                if(ring>0 && n>0)Quad(bt,bv,start+(ring-1)*25+n-1,start+(ring-1)*25+n,start+ring*25+n,start+ring*25+n-1);
            }
            int origin=wv.Count;wv.Add(centre+up*.018f);wu.Add(new Vector2(0,end?length:0));
            for(int n=0;n<=24;n++)
            {
                float a=n*Mathf.PI/24;var offset=side*Mathf.Cos(a)+forward*Mathf.Sin(a);
                wv.Add(centre+offset*halfWidth+up*.018f);wu.Add(new Vector2(Mathf.Cos(a),(end?length:0)+Vector3.Dot(offset,t)*halfWidth));
                if(n>0)Quad(wt,wv,origin,origin+n,origin+n+1,origin);
            }
        }
        void OnDestroy(){foreach(var m in materials)if(m)Destroy(m);foreach(var mesh in new[]{bed,water,rocks,rockTemplate})if(mesh)Destroy(mesh);}
    }
}
