using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Sprites;

namespace LevelBrowser
{
    // Mesh-based decoration shares the stock canvas and viewport stencil. No
    // texture copies or per-kitchen material instances are needed.
    internal sealed class PanelGraphic : MaskableGraphic
    {
        internal enum Shape { Box, Star, Heart, Search, Gear, EyeOff }
        internal Shape shape;
        internal float radius;
        Color bottom;
        Sprite sprite;

        public override Texture mainTexture => sprite ? sprite.texture : Texture2D.whiteTexture;

        internal void Fill(Color top, Color lower)
        {
            if (top==color && lower==bottom) return;
            color=top;
            bottom=lower;
            SetVerticesDirty();
        }

        internal void Photo(Sprite value)
        {
            if (sprite==value) return;
            sprite=value;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect box=rectTransform.rect;
            if (box.width<=0 || box.height<=0) return;
            if (shape==Shape.Search) { Magnifier(mesh,box); return; }
            if (shape==Shape.Gear) { Gear(mesh,box); return; }
            if (shape==Shape.EyeOff) { EyeOff(mesh,box); return; }
            var uv=new Vector4(0,0,1,1);
            if (sprite)
            {
                uv=DataUtility.GetOuterUV(sprite);
                // Center-crop to the rounded frame without stretching the kitchen.
                float ratio=box.width*sprite.rect.height/(box.height*sprite.rect.width);
                if (ratio<1)
                {
                    float dx=(uv.z-uv.x)*(1-ratio)*.5f;
                    uv.x+=dx;
                    uv.z-=dx;
                }
                else
                {
                    float dy=(uv.w-uv.y)*(1-1/ratio)*.5f;
                    uv.y+=dy;
                    uv.w-=dy;
                }
            }

            var center=box.center;
            float half=Mathf.Min(box.width,box.height)*.5f;
            float r=Mathf.Min(radius,half);
            int steps=shape==Shape.Star?10:shape==Shape.Heart?48:36;
            Point(mesh,box,uv,center,false);
            for (int i=0;i<steps;i++)
            {
                float a=i*2*Mathf.PI/steps;
                Vector2 normal=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                Vector2 p;
                if (shape==Shape.Star)
                {
                    normal=new Vector2(-normal.y,normal.x);
                    p=center+normal*(i%2==0?half:.49f*half);
                }
                else if (shape==Shape.Heart)
                {
                    float s=Mathf.Sin(a);
                    p=center+half*new Vector2(-s*s*s,(13*Mathf.Cos(a)-5*Mathf.Cos(2*a)-
                        2*Mathf.Cos(3*a)-Mathf.Cos(4*a)+2)/16);
                    normal=(p-center).normalized;
                }
                else
                {
                    int corner=i/9;
                    a=(corner+(i%9)/8f)*Mathf.PI*.5f;
                    normal=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    p=new Vector2(corner==0 || corner==3 ? box.xMax-r : box.xMin+r,
                        corner<2 ? box.yMax-r : box.yMin+r)+normal*r;
                }
                Point(mesh,box,uv,p,false);
                Point(mesh,box,uv,p+normal*1.1f,true);
            }
            for (int i=0;i<steps;i++)
            {
                int from=1+i*2, to=1+((i+1)%steps)*2;
                mesh.AddTriangle(0,to,from);
                mesh.AddTriangle(from,to,to+1);
                mesh.AddTriangle(from,to+1,from+1);
            }
        }

        // Eight teeth and an open hub, independent of the current language's font.
        void Gear(VertexHelper mesh,Rect box)
        {
            const int steps=64;
            float radius=Mathf.Min(box.width,box.height)*.5f;
            Color edge=color;
            edge.a=0;
            for (int i=0;i<=steps;i++)
            {
                float angle=i*2*Mathf.PI/steps;
                var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                int tooth=Mathf.Min(i%8,8-i%8);
                float outer=radius*(tooth<=1?1f:.76f);
                float inner=radius*.35f;
                mesh.AddVert(box.center+dir*(outer+1),edge,Vector2.zero);
                mesh.AddVert(box.center+dir*outer,color,Vector2.zero);
                mesh.AddVert(box.center+dir*inner,color,Vector2.zero);
                mesh.AddVert(box.center+dir*(inner-1),edge,Vector2.zero);
                if (i==0) continue;
                for (int j=0;j<3;j++)
                {
                    int k=4*i+j;
                    mesh.AddTriangle(k-4,k-3,k);
                    mesh.AddTriangle(k,k-3,k+1);
                }
            }
        }

        // Draw the eye and slash at any canvas scale without relying on a font glyph.
        void EyeOff(VertexHelper mesh,Rect box)
        {
            float r=Mathf.Min(box.width,box.height)*.5f-1.5f;
            if (r<=0) return;
            for (int side=-1;side<=1;side+=2)
            {
                // Keep a gap alongside the diagonal so it reads clearly at 24 px.
                bool join=false;
                for (int i=-16;i<=16;i++)
                {
                    float x=i/16f,y=.68f*(1-x*x);
                    if (x+y>0&&x+y<.39f) { join=false; continue; }
                    var normal=new Vector2(1.36f*x,i==-16||i==16?0:1).normalized;
                    StrokePoint(mesh,box.center+side*r*new Vector2(x,y),side*normal,1,join);
                    join=true;
                }
                int start=side==1?0:12,end=side==1?8:28;
                for (int i=start;i<=end;i++)
                {
                    float angle=i*Mathf.PI/16;
                    var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    StrokePoint(mesh,box.center+dir*(r*.35f),dir,1,i>start);
                }
            }
            var slash=r*new Vector2(.83f,-.83f);
            var n=new Vector2(.7071f,.7071f);
            StrokePoint(mesh,box.center-slash,n,1.15f,false);
            StrokePoint(mesh,box.center+slash,n,1.15f,true);
        }

        // A solid center with a one-pixel alpha ramp on each side.
        void StrokePoint(VertexHelper mesh,Vector2 p,Vector2 normal,float halfWidth,bool join)
        {
            int start=mesh.currentVertCount;
            var edge=color;
            edge.a=0;
            var outer=normal*(halfWidth+.5f);
            var inner=normal*(halfWidth-.5f);
            mesh.AddVert(p+outer,edge,Vector2.zero);
            mesh.AddVert(p+inner,color,Vector2.zero);
            mesh.AddVert(p-inner,color,Vector2.zero);
            mesh.AddVert(p-outer,edge,Vector2.zero);
            if (!join) return;
            for (int k=start;k<start+3;k++)
            {
                mesh.AddTriangle(k-4,k-3,k);
                mesh.AddTriangle(k,k-3,k+1);
            }
        }

        void Magnifier(VertexHelper mesh,Rect box)
        {
            var center=box.center+new Vector2(-4,4);
            for (int i=0;i<=32;i++)
            {
                float angle=i*Mathf.PI/16;
                var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                mesh.AddVert(center+dir*11,color,Vector2.zero);
                mesh.AddVert(center+dir*7.5f,color,Vector2.zero);
                if (i==0) continue;
                int n=i*2;
                mesh.AddTriangle(n-2,n-1,n);
                mesh.AddTriangle(n,n-1,n+1);
            }
            int start=mesh.currentVertCount;
            var normal=new Vector2(1.5f,1.5f);
            var handle=new Vector2(1,-1);
            mesh.AddVert(center+handle*7+normal,color,Vector2.zero);
            mesh.AddVert(center+handle*7-normal,color,Vector2.zero);
            mesh.AddVert(center+handle*18-normal,color,Vector2.zero);
            mesh.AddVert(center+handle*18+normal,color,Vector2.zero);
            mesh.AddTriangle(start,start+2,start+1);
            mesh.AddTriangle(start,start+3,start+2);
        }

        void Point(VertexHelper mesh, Rect box, Vector4 uv, Vector2 point, bool edge)
        {
            float x=Mathf.Clamp01((point.x-box.xMin)/box.width);
            float y=Mathf.Clamp01((point.y-box.yMin)/box.height);
            Color tint=Color.Lerp(bottom,color,y);
            if (edge) tint.a=0;
            mesh.AddVert(point,tint,new Vector2(Mathf.Lerp(uv.x,uv.z,x),Mathf.Lerp(uv.y,uv.w,y)));
        }
    }
}
