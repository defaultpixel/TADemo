using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LayerLab
{
    // 仅供展台。控件池重用 Text 和 Image，点击区域采用屏幕像素。
    // 不需要 EventSystem、额外的输入配置或全局 UI 预制体。
    internal sealed class LabOverlay : IDisposable
    {
        enum Hit { Sample, View, Tier, Reset, Spin, Slider, Fold }
        readonly struct Target
        {
            public readonly Rect rect;
            public readonly Hit hit;
            public readonly int index;
            public Target(Rect rect,Hit hit,int index){ this.rect=rect;this.hit=hit;this.index=index; }
        }
        readonly List<Target> hits = new List<Target>();
        readonly List<Text> texts = new List<Text>();
        readonly List<Image> shapes = new List<Image>();
        readonly LayerBench lab;
        readonly Canvas canvas;
        readonly Font font;
        readonly bool chinese, customFont;
        readonly Sprite round;
        readonly Texture2D corners;
        readonly Color ink=Rgb(0xe7eef3), faint=Rgb(0xa3b3c3), mint=Rgb(0x7ce7ca);
        readonly Color dim=Rgb(0x677d92), track=Rgb(0x33424f), divider=Rgb(0x283642);
        readonly Color accentBg=Rgb(0x163830), bar=Rgb(0x10161e);
        static readonly string[] ViewsCN={"着色","误差 ×4","遮罩 R","法线","粗糙度","F0"};
        static readonly string[] ViewsEN={"Beauty","Error ×4","Mask R","Normal","Rough.","F0"};
        static readonly string[] TiersCN={"完整分层","中档合并","低档近似"};
        static readonly string[] TiersEN={"Full","Balanced","Low"};
        int textIndex,shapeIndex,active=-1;
        float s,w,h;
        readonly Rect[] sliders = new Rect[4];
        Text spinNumber;
        int spinValue;
        Image spinFill,spinHandle;

        public LabOverlay(LayerBench lab)
        {
            this.lab=lab;
            var root=new GameObject("Layer Lab — overlay",typeof(RectTransform),typeof(Canvas));
            root.hideFlags=HideFlags.DontSave;
            root.transform.SetParent(lab.transform,false);
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=40;canvas.pixelPerfect=true;
            var available=new HashSet<string>(Font.GetOSInstalledFontNames(),StringComparer.OrdinalIgnoreCase);
            foreach(string family in new[]{"Microsoft YaHei UI","Microsoft YaHei","PingFang SC","Noto Sans CJK SC","Noto Sans SC","微软雅黑","WenQuanYi Zen Hei"})
            {
                if(!available.Contains(family))continue;
                var f=Font.CreateDynamicFontFromOSFont(family,24);
                if (!f)continue;
                if(!f.HasCharacter('光')){ Object.Destroy(f); continue; }
                font=f;customFont=chinese=true;break;
            }
            if (!font) font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            corners=new Texture2D(32,32,TextureFormat.RGBA32,false){hideFlags=HideFlags.DontSave,wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                float dx=x-15.5f,dy=y-15.5f;
                corners.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(16-Mathf.Sqrt(dx*dx+dy*dy))));
            }
            corners.Apply();
            round=Sprite.Create(corners,new Rect(0,0,32,32),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*15);
        }

        static Color Rgb(int value) => (Color)new Color32((byte)(value>>16),(byte)(value>>8),(byte)value,255);
        string L(string cn,string en) => chinese?cn:en;
        Rect R(float x,float y,float width,float height) => new Rect(x*s,y*s,width*s,height*s);

        static void Place(RectTransform t,Rect rect,float angle=0)
        {
            t.anchorMin=t.anchorMax=new Vector2(0,1);
            t.pivot=Vector2.one*.5f;
            t.anchoredPosition=new Vector2(rect.center.x,-rect.center.y);
            t.sizeDelta=rect.size;
            t.localRotation=Quaternion.Euler(0,0,angle);
        }

        T Rent<T>(List<T> pool,int index) where T:Graphic
        {
            if (index==pool.Count)
            {
                var go = new GameObject(typeof(T).Name,typeof(RectTransform),typeof(CanvasRenderer),typeof(T));
                go.hideFlags=HideFlags.DontSave;
                go.transform.SetParent(canvas.transform,false);
                var item=go.GetComponent<T>();
                item.raycastTarget=false;pool.Add(item);
            }
            T value=pool[index];
            if(!value.gameObject.activeSelf)value.gameObject.SetActive(true);
            value.transform.SetAsLastSibling();
            return value;
        }

        void Line(float x,float y,float width,float height,Color color,float radius=0,float angle=0)
        {
            var item=Rent(shapes,shapeIndex++);
            item.sprite=radius>0?round:null;
            item.type=radius>0?Image.Type.Sliced:Image.Type.Simple;
            if(radius>0)item.pixelsPerUnitMultiplier=15/Mathf.Max(1,radius*s);
            item.color=color;
            Place(item.rectTransform,R(x,y,width,Mathf.Max(height,1/s)),angle);
        }

        void TextAt(string text,float x,float y,float width,float height,int size,Color color,
                    TextAnchor align=TextAnchor.MiddleLeft,bool bold=false)
        {
            var item=Rent(texts,textIndex++);
            item.font=font;item.fontSize=Mathf.Max(8,Mathf.RoundToInt(size*s));
            item.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            item.horizontalOverflow=HorizontalWrapMode.Overflow;
            item.verticalOverflow=VerticalWrapMode.Overflow;
            item.alignment=align;item.color=color;item.text=text;
            Place(item.rectTransform,R(x,y,width,height));
        }

        void Button(string label,Hit hit,int i,float x,float y,float width,float height,bool selected=false,int size=14)
        {
            if(selected) Line(x,y,width,height,accentBg,6);
            TextAt(label,x,y,width,height,size,selected?mint:ink,TextAnchor.MiddleCenter,selected);
            hits.Add(new Target(R(x,y,width,height),hit,i));
        }

        public void Refresh()
        {
            canvas.gameObject.SetActive(!lab.Hidden);
            if(lab.Hidden)return;
            textIndex=shapeIndex=0;hits.Clear();
            s=lab.Scale;w=Screen.width/s;h=Screen.height/s;
            bool narrow=lab.Narrow;
            float margin=narrow?20:35;
            // 三道错开的切片构成分层的标记。
            for(int i=0;i<3;i++)
            {
                Color col=i==0?mint:i==1?Rgb(0x55b69e):Rgb(0x358574);
                Line(margin+1,23+i*7,14,3.5f,col,1,-24);
                Line(margin+13,23+i*7,14,3.5f,col,1,24);
            }
            TextAt("LAYER LAB",margin+41,10,162,43,20,ink,TextAnchor.MiddleLeft,true);
            float tabs=narrow?70:100;
            float start=narrow?margin:(w-lab.examples.Length*tabs)*.5f;
            if(narrow)tabs=(w-2*margin)/lab.examples.Length;
            for(int i=0;i<lab.examples.Length;i++)
            {
                var example=lab.examples[i];
                Button(chinese?example.title:example.english,Hit.Sample,i,start+i*tabs,narrow?65:14,tabs-3,36,i==lab.Sample,narrow?16:15);
            }
            string focus=lab.Focus<0?L("跟随画质","Auto tier"):lab.Focus==3?L("自动 · 返回","Auto · All"):L("返回对比","Show all");
            Button(focus,Hit.Tier,lab.Focus<0?3:-1,w-margin-184,14,112,36,lab.Focus>=0,14);
            Line(w-margin-65,23,1,18,track);
            Button(L("重置","Reset"),Hit.Reset,0,w-margin-60,14,62,36,false,14);
            Line(margin,narrow?115:65,w-2*margin,1,divider);

            float cy=lab.CenterY/s, radius=lab.Radius/s, labelY=cy+radius+16;
            DrawLegend(narrow,cy-radius);
            for (int i=0;i<3;i++)
            {
                if(lab.Focus>=0 && lab.VisibleIndex!=i)continue;
                float cx=lab.PositionX(i)/s;
                bool isolate=i==2 && lab.FoldOnly;
                var cost=lab.Graph.Cost(isolate?Tier.FoldOnly:(Tier)i);
                float bw=lab.Focus<0?w*.306f:w*.61f;
                var title=isolate?L("只合并参数","Fold only"):(chinese?TiersCN:TiersEN)[i];
                TextAt(title,cx-bw*.5f,labelY,bw,27,18,ink,TextAnchor.MiddleCenter,true);
                var value=chinese?$"{cost.closures} 组光照  ·  {cost.textureReads} + {cost.closures} 次采样":
                    $"{cost.closures} BRDF  ·  {cost.textureReads} + {cost.closures} reads";
                TextAt(value,cx-bw*.5f,labelY+29,bw,21,13,faint,TextAnchor.MiddleCenter);
                TextAt(cost.groups,cx-bw*.5f,labelY+53,bw,20,12,mint,TextAnchor.MiddleCenter,true);
                hits.Add(new Target(R(cx-bw*.5f,labelY,bw,74),Hit.Tier,lab.Focus<0?i:-1));
            }

            float line=h-(narrow?195:144);
            Line(0,line,w,h-line,bar);Line(margin,line,w-2*margin,1,divider);
            float cell=narrow?(w-2*margin-182)/6:75;
            var names=chinese?ViewsCN:ViewsEN;
            for (int i=0;i<names.Length;i++)
                Button(names[i],Hit.View,i,margin+cell*i,line+12,cell-3,32,i==(int)lab.View,narrow?14:13);
            Button(L("只合并","Fold only"),Hit.Fold,0,w-margin-181,line+12,81,32,lab.FoldOnly,narrow?13:14);
            Button(lab.Spinning?L("暂停转灯","Pause"):L("自动转灯","Orbit light"),Hit.Spin,0,w-margin-99,line+12,99,32,lab.Spinning,14);
            if(!narrow)
            {
                string hint=lab.View switch
                {
                    Channel.Error=>L("逐通道绝对误差 ×4，黑色表示与完整档一致","4× absolute difference vs full"),
                    Channel.Normal or Channel.Roughness or Channel.F0=>L("显示合并到根节点的等效参数","Effective parameters at root"),
                    Channel.Mask=>L("显示图案贴图的 R 通道","Pattern texture, red channel"),
                    _=>lab.FoldOnly?L("右球保留全部贴图、各向异性和绒光","Right sphere retains detail maps, anisotropy and fuzz"):
                        L("拖动转球    ·    点球放大    ·    H 隐藏    ·    采样 = 材质 + 环境","Drag to turn    ·    Click to zoom    ·    H hides UI    ·    Reads = maps + IBL")
                };
                TextAt(hint,margin+6*cell+10,line+12,w-2*margin-6*cell-212,32,12,faint,TextAnchor.MiddleRight);
            }

            float gap=narrow?35:53;
            float sliderWidth=(w-2*margin-gap*(narrow?1:3))/(narrow?2:4);
            for(int i=0;i<4;i++)
            {
                float x=margin+(narrow?i%2:i)*(sliderWidth+gap);
                float y=line+(narrow?53+(i/2)*66:62);
                DrawSlider(i,x,y,sliderWidth);
            }
            for(int i=textIndex;i<texts.Count;i++)texts[i].gameObject.SetActive(false);
            for(int i=shapeIndex;i<shapes.Count;i++)shapes[i].gameObject.SetActive(false);
        }

        void DrawLegend(bool narrow,float limit)
        {
            var graph=lab.Graph;
            if(graph.labels==null || graph.swatches==null || graph.labels.Length==0)return;
            float top=narrow?115:65;
            if(limit-top<22)return;
            float center=(limit+top)*.5f;
            float step=Mathf.Min((w-44)/graph.labels.Length,118);
            for(int i=0;i<graph.labels.Length;i++)
            {
                string text=graph.labels[i]??"";
                if(!chinese && Array.Exists(text.ToCharArray(), c=>c>127))text="Layer";
                int max=Mathf.Max(1,(int)((step-44)/13));
                if(text.Length>max)text=text.Substring(0,max);
                float x=w*.5f+(i-(graph.labels.Length-1)*.5f)*step-(34+(chinese?13:7)*text.Length)*.5f;
                Line(x-1,center-5,10,10,track,5);
                Line(x,center-4,8,8,graph.swatches[i],4);
                TextAt(((char)('A'+i)).ToString(),x+15,center-11,16,22,13,mint,TextAnchor.MiddleLeft,true);
                TextAt(text,x+32,center-11,step-33,22,13,faint);
            }
        }

        public void UpdateLight()
        {
            if (!spinNumber || !spinHandle || !spinFill) return;
            int value=Mathf.RoundToInt(lab.Angle);
            if(spinValue!=value){spinValue=value;spinNumber.text=value+"°";}
            Rect r=sliders[3];
            float width=r.width*(lab.Angle+180)/360;
            float y=r.y+17*s;
            Place(spinFill.rectTransform,new Rect(r.x,y,width,3*s));
            Place(spinHandle.rectTransform,new Rect(r.x+width-6*s,y-4.5f*s,12*s,12*s));
        }

        void DrawSlider(int i,float x,float y,float width)
        {
            float t;
            string name,value;
            bool editable=true;
            switch(i)
            {
                case 0:t=lab.Blend;name=L("覆盖率","Coverage");value=t.ToString("0.00");editable=lab.Graph.Uses(Dial.Blend);break;
                case 1:t=lab.Varnish;name=L("清漆权重","Coat");value=t.ToString("0.00");editable=lab.Graph.Uses(Dial.Varnish);break;
                case 2:t=(lab.Shift+.32f)/.64f;name=L("粗糙度偏移","Roughness offset");value=lab.Shift.ToString("+0.00;-0.00;0.00");break;
                default:t=(lab.Angle+180)/360;name=L("主光方位","Light rotation");value=Mathf.RoundToInt(lab.Angle)+"°";break;
            }
            TextAt(name,x,y,width,23,14,editable?ink:dim);
            TextAt(editable?value:"—",x,y,width,23,14,editable?mint:dim,TextAnchor.MiddleRight);
            float left=x+5,right=width-10;
            Line(left,y+39,right,3,track,1.5f);
            if(!editable)return;
            Line(left,y+39,right*t,3,mint,1.5f);
            Line(left+right*t-6,y+34.5f,12,12,mint,6);
            if(i==3)
            {
                spinNumber=texts[textIndex-1];
                spinValue=Mathf.RoundToInt(lab.Angle);
                spinFill=shapes[shapeIndex-2];
                spinHandle=shapes[shapeIndex-1];
            }
            sliders[i]=R(left,y+22,right,36);
            hits.Add(new Target(R(x,y+21,width,39),Hit.Slider,i));
        }

        public bool Press(Vector2 p)
        {
            active=-1;
            foreach(var t in hits)
            {
                if(!t.rect.Contains(p))continue;
                switch(t.hit)
                {
                    case Hit.Sample:lab.Choose(t.index);break;
                    case Hit.View:lab.ShowChannel((Channel)t.index);break;
                    case Hit.Tier:lab.ShowTier(t.index);break;
                    case Hit.Reset:lab.ResetValues();break;
                    case Hit.Spin:lab.ToggleLight();break;
                    case Hit.Fold:lab.ToggleFold();break;
                    case Hit.Slider:active=t.index;Drag(p);break;
                }
                return true;
            }
            return false;
        }
        public void Drag(Vector2 p)
        {
            if(active>=0)lab.Adjust(active,(p.x-sliders[active].x)/sliders[active].width);
        }
        public void Release() => active=-1;

        public void Dispose()
        {
            canvas.gameObject.SetActive(false);
            Object.Destroy(canvas.gameObject);
            Object.Destroy(round);Object.Destroy(corners);
            if(customFont) Object.Destroy(font);
        }
    }
}
