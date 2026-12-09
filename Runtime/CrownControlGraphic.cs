using UnityEngine;
using UnityEngine.UI;

namespace UnityCrown
{
    // Geometry is kept in UI space so outlines retain a constant thickness when width and height differ.
    public sealed class CrownControlGraphic : Image
    {
        const int SegmentsPerCorner = 8;
        const int PointCount = 4 * (SegmentsPerCorner + 1);
        static readonly Color Accent = new Color32(254, 104, 162, 255);
        static readonly Color Marker = new Color32(211, 35, 83, 255);
        readonly Vector2[] outer = new Vector2[PointCount], inner = new Vector2[PointCount];
        Color stroke, fill;
        float radius, thickness, scale = 1;
        bool elliptic, cross, editing, selected;
        int wheelCount,activeSector=-1;
        internal int ActiveSector { get { return activeSector; } }
        static readonly Vector2[] CrossCorners = {
            new Vector2(-1,3),new Vector2(1,3),new Vector2(1,1),new Vector2(3,1),
            new Vector2(3,-1),new Vector2(1,-1),new Vector2(1,-3),new Vector2(-1,-3),
            new Vector2(-1,-1),new Vector2(-3,-1),new Vector2(-3,1),new Vector2(-1,1)
        };

        internal void Apply(CrownElement element, bool active, float opacity, float unit, bool edit, bool pick)
        {
            cross=element.type=="dpad";
            wheelCount=element.type=="wheel"?element.bindings.Length:0;
            elliptic = element.Directional && !cross || element.type == "wheel";
            editing = edit;
            selected = pick;
            scale = unit;
            radius = element.radius * unit;
            thickness = element.thickness * unit;
            stroke = TouchControls.ReadColor(active ? element.pressedColor : element.normalColor, Color.gray);
            fill = TouchControls.ReadColor(element.fillColor, Color.clear);
            stroke.a *= opacity;
            fill.a *= opacity;
            SetVerticesDirty();
        }
        internal void PreviewSector(int sector)
        {
            if(activeSector==sector)return;
            activeSector=sector;SetVerticesDirty();
        }

        internal bool ContainsPoint(Rect rect, Vector2 point)
        {
            if (!rect.Contains(point)) return false;
            if(cross)return Mathf.Abs(point.x-rect.center.x)<=rect.width/6 || Mathf.Abs(point.y-rect.center.y)<=rect.height/6;
            if (elliptic)
            {
                Vector2 v = point-rect.center;
                return 4*(v.x*v.x/(rect.width*rect.width) + v.y*v.y/(rect.height*rect.height)) <= 1;
            }
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height)*.5f);
            Vector2 corner = new Vector2(Mathf.Clamp(point.x,rect.xMin+r,rect.xMax-r),Mathf.Clamp(point.y,rect.yMin+r,rect.yMax-r));
            return (point-corner).sqrMagnitude <= r*r;
        }
        public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera camera)
        {
            Vector2 p;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screenPoint,camera,out p) &&
                   ContainsPoint(rectTransform.rect,p);
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0 || rect.height <= 0) return;
            float band = Mathf.Min(thickness, Mathf.Min(rect.width,rect.height)*.5f);
            Rect inset = Rect.MinMaxRect(rect.xMin+band,rect.yMin+band,rect.xMax-band,rect.yMax-band);
            if(cross)DrawCross(mesh,rect,band);
            else {
            Outline(outer,rect,radius);
            Outline(inner,inset,Mathf.Max(0,radius-band));
            int centre = mesh.currentVertCount;
            Vertex(mesh,rect.center,fill);
            for (int i = 0; i < PointCount; i++) Vertex(mesh,inner[i],fill);
            for (int i = 0; i < PointCount; i++)
            {
                int next = (i+1)%PointCount;
                mesh.AddTriangle(centre,centre+1+next,centre+1+i);
                if (band > 0) Quad(mesh,inner[i],outer[i],outer[next],inner[next],stroke);
            }
            }
            if(wheelCount>0)DrawWheel(mesh,rect);
            if (!editing) return;
            for (int i = 0; i < 4; i++)
            {
                var a = rect.center + Vector2.Scale(rect.size, Corner(i));
                var b = rect.center + Vector2.Scale(rect.size, Corner((i+1)%4));
                var direction = (b-a).normalized;
                float length = (b-a).magnitude;
                float segment = Mathf.Max(3,8*scale);
                var normal = new Vector2(-direction.y,direction.x) * Mathf.Max(0.75f,1.5f*scale);
                for (float d = 0; d < length; d+=segment*2)
                {
                    var start = a+d*direction;
                    var end = a+Mathf.Min(length,d+segment)*direction;
                    Quad(mesh,start-normal,start+normal,end+normal,end-normal,selected?Accent:Marker);
                }
                if (selected) Disc(mesh,a,Mathf.Max(3,7*scale),Accent);
            }
        }
        void DrawWheel(VertexHelper mesh,Rect rect)
        {
            float step=2*Mathf.PI/wheelCount;
            Vector2 radii=rect.size*.48f;
            for(int i=0;i<wheelCount;i++){
                float angle=(i-.5f)*step;
                Vector2 ray=Vector2.Scale(radii,new Vector2(Mathf.Sin(angle),Mathf.Cos(angle)));
                Vector2 start=rect.center+.28f*ray,end=rect.center+ray;
                Vector2 normal=new Vector2(-ray.y,ray.x).normalized*Mathf.Max(.7f,scale);
                Quad(mesh,start-normal,start+normal,end+normal,end-normal,stroke);
                if(i!=activeSector)continue;
                var shade=stroke;shade.a*=.48f;
                for(int segment=0;segment<12;segment++){
                    float next=angle+step*(segment+1)/12f,prev=angle+step*segment/12f;
                    Vector2 a=Vector2.Scale(radii,new Vector2(Mathf.Sin(prev),Mathf.Cos(prev)));
                    Vector2 b=Vector2.Scale(radii,new Vector2(Mathf.Sin(next),Mathf.Cos(next)));
                    Quad(mesh,rect.center+a*.28f,rect.center+a,rect.center+b,rect.center+b*.28f,shade);
                }
            }
        }
        void DrawCross(VertexHelper mesh,Rect rect,float band)
        {
            int center=mesh.currentVertCount;
            Vertex(mesh,rect.center,fill);
            Vector2 size=rect.size/6f;
            for(int i=0;i<CrossCorners.Length;i++)Vertex(mesh,rect.center+Vector2.Scale(CrossCorners[i],size),fill);
            for(int i=0;i<CrossCorners.Length;i++){
                int next=(i+1)%CrossCorners.Length;
                mesh.AddTriangle(center,center+i+1,center+next+1);
                if(band<=0)continue;
                Vector2 a=rect.center+Vector2.Scale(CrossCorners[i],size),b=rect.center+Vector2.Scale(CrossCorners[next],size);
                Vector2 d=(b-a).normalized, normal=new Vector2(d.y,-d.x)*Mathf.Min(band,Mathf.Min(size.x,size.y));
                Quad(mesh,a,b,b+normal,a+normal,stroke);
            }
        }
        static Vector2 Corner(int i)
        {
            return new Vector2(i==0 || i==3 ? .5f : -.5f,i<2 ? .5f : -.5f);
        }
        void Outline(Vector2[] points,Rect rect,float requestedRadius)
        {
            float r = Mathf.Min(requestedRadius,Mathf.Min(rect.width,rect.height)*.5f);
            Vector2 radii = elliptic ? rect.size*.5f : Vector2.one*r;
            for (int corner = 0; corner < 4; corner++)
            {
                var origin = rect.center + Vector2.Scale(rect.size-radii*2,Corner(corner));
                for (int s=0; s<=SegmentsPerCorner; s++)
                {
                    float angle = (corner+(float)s/SegmentsPerCorner)*Mathf.PI*.5f;
                    points[corner*(SegmentsPerCorner+1)+s] = origin + Vector2.Scale(radii,new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)));
                }
            }
        }
        static void Disc(VertexHelper mesh,Vector2 c,float r,Color color)
        {
            int first = mesh.currentVertCount;
            Vertex(mesh,c,color);
            for (int i=0;i<16;i++)
            {
                float angle=i*Mathf.PI/8;
                Vertex(mesh,c+r*new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)),color);
            }
            for (int i=0;i<16;i++) mesh.AddTriangle(first,first+1+(i+1)%16,first+1+i);
        }
        static void Vertex(VertexHelper mesh,Vector2 position,Color color) { mesh.AddVert(position,color,Vector2.zero); }
        static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color color)
        {
            int p=mesh.currentVertCount;
            Vertex(mesh,a,color); Vertex(mesh,b,color); Vertex(mesh,c,color); Vertex(mesh,d,color);
            mesh.AddTriangle(p,p+1,p+2); mesh.AddTriangle(p,p+2,p+3);
        }
    }
}
