using System.Collections.Generic;
using UnityEngine;

namespace FaziRiver.AR
{
    // Cards guide the fish without drawing their path as a physical container.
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
        readonly Dictionary<FaziFishExhibit.Presentation,SwimState> swimmers=new Dictionary<FaziFishExhibit.Presentation,SwimState>();
        FaziUnderwaterAtmosphere atmosphere;
        MaterialPropertyBlock block;
        float reorderAt,lastLoop;
        // Behaviour envelope in the centreline reference plane. These limits
        // don't represent rendered planes or ribbons in the AR camera.
        public const float WaterLevel=.038f;
        public const float SwimFloor=-.169f;
        const float LaneRatio=.38f;
        static readonly float[] Speed={.034f,.042f,.029f,.024f,.032f,.017f};
        // Geometric separation for the exhibit, not real species depth data.
        static readonly float[] DepthLane={.69f,.62f,.52f,.18f,.47f,.11f};
        int mask=-1;
        class SwimState { public float distance,scale; }
        public void Initialize(FaziFishARController owner,FaziFishExhibit presentation)
        {
            controller=owner;exhibit=presentation;block=new MaterialPropertyBlock();
            atmosphere=new FaziUnderwaterAtmosphere(transform,owner.habitatWaterShader,Resources.Load<Shader>("FaziRiverGravel"));
            surfaces=atmosphere.surfaces;
        }
        public void Tick(bool active,float time)
        {
            if(!controller)return;
            if(!active){SetVisible(false,0);VisibleCardCount=0;swimmers.Clear();lastLoop=0;return;}
            BuildPath();
            float alpha=0;foreach(var p in exhibit.presentations)alpha=Mathf.Max(alpha,p.alpha);
            if(centreline.Count<2){SetVisible(false,0);return;}
            AnimateFish(time);
            if(!exhibit.habitats){SetVisible(false,0);return;}
            bool offline=exhibit.simulating;
            var cam=offline?controller.previewCamera:controller.arCamera?controller.arCamera.GetComponent<Camera>():null;
            atmosphere.Tick(cam,offline,alpha,Sample(length*.5f,out _),up,time);
            if(cam)TintFish(cam,offline);
        }
        public void SetVisible(bool enabled,float alpha)
        {if(!enabled || alpha<.005f)atmosphere?.Hide();}
        void TintFish(Camera cam,bool offline)
        {
            foreach(var p in exhibit.presentations)
            {
                if(!p.hasPose || p.alpha<=0)continue;
                float distance=Vector3.Dot(p.swimmer.transform.position-cam.transform.position,cam.transform.forward);
                float depth=Mathf.InverseLerp(.33f,offline?1.60f:.85f,distance);
                float tint=Mathf.Lerp(.13f,offline?.48f:.32f,depth);
                for(int i=0;i<p.renderers.Length;i++)for(int m=0;m<p.baseColors[i].Length;m++)
                {
                    var source=p.baseColors[i][m];
                    var colour=Color.Lerp(source,new Color(source.r*.51f,source.g*.84f,source.b*.88f,source.a),tint);
                    colour.a*=p.alpha;
                    block.Clear();block.SetColor("_BaseColor",colour);p.renderers[i].SetPropertyBlock(block,m);
                }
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
        float NearTurnRadius=>WidthAt(Inset)*LaneRatio;
        float FarTurnRadius=>WidthAt(length-Inset)*LaneRatio;
        public float LoopLength=>distances.Count<2?0:2*SwimLength+Mathf.PI*(NearTurnRadius+FarTurnRadius);
        float WidthAt(float distance)
        {
            int hi=distances.BinarySearch(Mathf.Clamp(distance,0,length));if(hi<0)hi=~hi;hi=Mathf.Clamp(hi,1,distances.Count-1);
            return Mathf.Lerp(widths[hi-1],widths[hi],Mathf.InverseLerp(distances[hi-1],distances[hi],distance));
        }
        public Vector3 LoopPoint(float distance){return LoopPoint(distance,out _);}
        Vector3 LoopPoint(float distance,out float width)
        {
            width=halfWidth;
            if(distances.Count<2)return Vector3.zero;
            float near=NearTurnRadius,far=FarTurnRadius;
            distance=Mathf.Repeat(distance,LoopLength);
            Vector3 tangent,centre;
            if(distance<SwimLength)
            {
                float axis=Inset+distance;centre=Sample(axis,out tangent);width=WidthAt(axis);
                return centre+Vector3.Cross(up,tangent)*(width*LaneRatio);
            }
            distance-=SwimLength;
            if(distance<Mathf.PI*far)
            {
                centre=Sample(length-Inset,out tangent);width=far/LaneRatio;
                float angle=distance/far;return centre+Vector3.Cross(up,tangent)*(far*Mathf.Cos(angle))+tangent*(far*Mathf.Sin(angle));
            }
            distance-=Mathf.PI*far;
            if(distance<SwimLength)
            {
                float axis=length-Inset-distance;centre=Sample(axis,out tangent);width=WidthAt(axis);
                return centre-Vector3.Cross(up,tangent)*(width*LaneRatio);
            }
            distance-=SwimLength;centre=Sample(Inset,out tangent);width=near/LaneRatio;
            float turn=distance/near;return centre-Vector3.Cross(up,tangent)*(near*Mathf.Cos(turn))-tangent*(near*Mathf.Sin(turn));
        }
        // Fit actual fin-to-fin bounds between riverbed and surface. The source
        // augmentations have a built-in lift, so their object pivot isn't the
        // same point as the centre of the fish mesh.
        public static float ScaleForDepth(Bounds bounds,float preferredWorldScale)
        {
            return Mathf.Min(preferredWorldScale,(WaterLevel-SwimFloor-.014f)/Mathf.Max(.001f,bounds.size.y));
        }
        public static float HeightUnderSurface(Bounds bounds,float worldScale,float lane)
        {
            float bottom=SwimFloor+.006f-bounds.min.y*worldScale;
            float top=WaterLevel-.008f-bounds.max.y*worldScale;
            return Mathf.Lerp(bottom,Mathf.Max(bottom,top),Mathf.Clamp01(lane));
        }
        void AnimateFish(float time)
        {
            float loop=LoopLength;if(loop<.01f)return;
            for(int i=0;i<exhibit.presentations.Count;i++)
            {
                var p=exhibit.presentations[i];if(!p.hasPose || p.alpha<=0){swimmers.Remove(p);continue;}
                if(!swimmers.TryGetValue(p,out var state))
                {
                    float nearest=float.PositiveInfinity,start=0;
                    for(int n=0;n<centreline.Count;n++){float d=(centreline[n]-p.anchor.position).sqrMagnitude;if(d<nearest){nearest=d;start=distances[n];}}
                    start=Mathf.Clamp(start-Inset,0,SwimLength);
                    state=new SwimState{distance=i%2==0?start:SwimLength+Mathf.PI*FarTurnRadius+(SwimLength-start),scale=.76f};swimmers.Add(p,state);
                }
                else if(lastLoop>.01f)state.distance=state.distance/lastLoop*loop;
                float speed=Speed[i%Speed.Length]*(1+.20f*Mathf.Sin(time*(.68f+.1f*i)+i));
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
                var position=LoopPoint(state.distance,out float laneWidth);
                var bounds=p.swimmer.RestingBounds;
                var swimmer=p.swimmer.transform;
                float parentScale=Mathf.Max(.001f,swimmer.parent?swimmer.parent.lossyScale.y:1);
                // Smooth only the small fit adjustment at very narrow bends;
                // keep each fish's original shape and leave the preview alone.
                float desired=.82f*Mathf.Lerp(.72f,1,Mathf.InverseLerp(.033f,.08f,laneWidth));
                state.scale=Mathf.Lerp(state.scale,desired,1-Mathf.Exp(-Time.deltaTime*5));
                float worldScale=ScaleForDepth(bounds,state.scale*parentScale);
                swimmer.localScale=Vector3.one*(worldScale/parentScale);
                float lane=DepthLane[i%DepthLane.Length]+.10f*Mathf.Sin(time*(.75f+i*.092f)+i*1.79f);
                float elevation=HeightUnderSurface(bounds,worldScale,exhibit.simulating?lane:Mathf.Lerp(.55f,.84f,lane));
                var rotation=FaziFishSwimmer.HeadRotation(direction,up);
                // Counter the original imported mesh's off-centre X/Z pivot.
                var horizontalCentre=new Vector3(bounds.center.x,0,bounds.center.z);
                p.swimmer.followPath=false;
                swimmer.SetPositionAndRotation(position+up*elevation-rotation*(horizontalCentre*worldScale),rotation);
                p.swimmer.activity=.69f+.23f*Mathf.Sin(time*(1.17f+.08f*i)+i);
            }
            lastLoop=loop;
        }
        void OnDestroy(){atmosphere?.Dispose();}
    }
}
