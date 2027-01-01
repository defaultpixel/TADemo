using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static System.MathF;

namespace LayerLab.Editor
{
    // 直接构造可复现的标量场。所有通道是线性数据，没有烘进灯光或视角。
    public static class PatternBake
    {
        const int W = 2048, H = 1024;
        const string Folder = LayerBuild.Root + "Art/";
        enum Sample { Enamel, Brocade, Patina }
        struct Field
        {
            public float r, g, b, a, height, top;
            public Field(float r, float g, float b, float a, float height, float top)
            {
                this.r = r; this.g = g; this.b = b; this.a = a;
                this.height = height; this.top = top;
            }
        }

        static float Sat(float x) => Min(1,Max(0,x));
        static float S(float a, float b, float x) { float t=Sat((x-a)/(b-a)); return t*t*(3-2*t); }
        static float Wrap(float x) => x - Floor(x+.5f);
        static float Band(float x, float width, float aa=.004f) => S(width+aa,width-aa,Abs(x));
        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)x*0x9E3779B1u + (uint)y*0x85EBCA77u;
                h = (h ^ (h >> 16)) * 0x7FEB352Du;
                h = (h ^ (h >> 15)) * 0x846CA68Bu;
                return ((h ^ (h >> 16)) >> 8) * (1f/16777216f);
            }
        }

        // 水平周期恰好一整圈，球体 UV 接缝两侧使用同一组噪声格点。
        static float Noise(float u, float v, int k)
        {
            float x=u*2*k, y=v*k;
            int ix=(int)Floor(x), iy=(int)Floor(y);
            float fx=S(0,1,x-ix), fy=S(0,1,y-iy);
            int lo=((ix%(2*k))+2*k)%(2*k), hi=(lo+1)%(2*k);
            return (Hash(lo,iy)*(1-fx)+Hash(hi,iy)*fx)*(1-fy) +
                   (Hash(lo,iy+1)*(1-fx)+Hash(hi,iy+1)*fx)*fy;
        }

        static Field Enamel(float u, float v, float grain)
        {
            // 错列扇面与掐丝。前一行的扇面遮挡后一行，扇心的金线沿曲线变化。
            float x=u*12, y=(v-.5f)*12+.31f;
            int j=(int)Floor(y);
            float px=0, py=0, r=0;
            for (int row=j-1;row<=j;row++)
            {
                px=Wrap(x-row*.5f);
                py=(y-row)*.5f;
                r=Sqrt(px*px+py*py);
                if (r<.716f) break;
            }
            float noise=Noise(u,v,42)-.5f;
            r+=noise*.0025f;
            float phi=Atan2(px,py);
            float border=Max(Band(r-.701f,.0145f), Band(r-.652f,.0075f));
            float fine=Max(Band(r-.457f,.006f),Band(r-.395f,.009f));
            float ray=Sin(phi*17);
            float arc=.497f+.11f*Pow(Abs(ray),1.2f);
            float petals=Band(r-arc,.008f);
            float stalk=Band(Cos(phi*17)*r,.045f)*S(.52f,.56f,r)*S(.66f,.62f,r);
            float gold=Max(Max(border,fine),Max(petals,stalk));
            float cell=S(.622f,.455f,r)*.8f+.18f*Sin(phi*17)*Sin(phi*17)+.17f*Cos(44*r);
            float pigment=Sat(.14f+.72f*cell+.22f*noise+.25f*Noise(u,v,10));
            float rim=Band(r-.701f,.033f,.012f);
            float level=.48f+.14f*Cos(46*r)+.16f*grain+.12f*noise-.22f*(rim-gold);
            float height=2.15f*gold-.54f*rim+.11f*Cos(70*r)+.095f*grain+.2f*noise;
            return new Field(gold,pigment,level,.98f,height,.07f*gold+.11f*noise+.023f*grain);
        }

        static Field Brocade(float u, float v, float grain)
        {
            // 方胜纹与八瓣织花。底布和金线的经纬方向不同。
            float x=u*10, y=(v-.5f)*5;
            float a=Wrap(x+y), b=Wrap(y-x);
            float px=.5f*(a-b), py=.5f*(a+b);
            float r=Sqrt(px*px+py*py), angle=Atan2(py,px);
            float edge=Max(Abs(a),Abs(b));
            float frame=Max(Band(edge-.48f,.007f),Band(edge-.425f,.0045f));
            float sector=Cos(angle*8);
            float contour=.215f+.058f*sector+.012f*Cos(angle*16);
            float petal=S(.007f,-.007f,r-contour)*S(.068f,.079f,r);
            float vein=Band(r-.119f-.046f*sector,.013f);
            float center=Max(Band(r-.05f,.007f),S(.034f,.025f,r));
            float hole=Band(Sin(angle*4)*r,.009f)*S(.065f,.135f,r);
            float flowers=Max(center,petal*(1-.97f*hole)*(1-.75f*vein));
            float leaf=Max(Band(r-.291f-.028f*Cos(8*angle),.0055f),Band(r-.332f-.041f*Cos(4*angle),.008f));
            float gold=Max(Max(flowers,frame),leaf);
            float warp=Sin(2*PI*(u*406+v*92)), weft=Cos(2*PI*(u*38-v*228));
            float filaments=Cos(2*PI*(u*275+v*188)+2*Sin(16*angle));
            float fabric=.56f*warp+.28f*weft+.16f*grain;
            float threads=fabric*(1-gold)+filaments*gold;
            float satin=Sat(.48f+.28f*Cos(18*r)+.13f*Cos(4*angle)+.28f*(Noise(u,v,7)-.5f));
            return new Field(gold,satin,.5f+.24f*threads+.12f*grain,.94f,
                2.45f*gold+.34f*threads+.08f*grain,.1f*threads);
        }

        static Field Patina(float u,float v,float grain)
        {
            float cloud=Noise(u,v,5)*.4f+Noise(u,v,11)*.22f+Noise(u,v,27)*.15f+
                        Noise(u,v,56)*.10f+Noise(u,v,123)*.08f+Noise(u,v,254)*.05f;
            float flakes=Noise(u,v,160)-.5f;
            float pits=S(.67f,.86f,Noise(u,v,72)+.22f*grain);
            float corrosion=S(.43f,.57f,cloud+.04f*grain+.1f*flakes);
            float edge=Band(cloud-.505f,.031f,.02f);
            float brush=Noise(u,v*7,87)-.5f;
            float scratches=Band(Wrap(31*u+v*44+.4f*Noise(u,v,16)),.026f)*S(.57f,.72f,Noise(u,v,31));
            float h=.6f*corrosion+.52f*flakes+.13f*grain-.86f*pits-.66f*scratches+.20f*brush;
            return new Field(corrosion,Sat((cloud-.49f)*4+.33f+flakes*.74f),
                .54f+.26f*grain-.32f*edge+.28f*flakes-.24f*pits+.22f*brush,
                Sat(.79f+.26f*brush-.62f*scratches),h,.2f*h);
        }

        static byte Byte(float x) => (byte)(Sat(x)*255+.5f);

        static void Save(string name, Color32[] data)
        {
            var texture = new Texture2D(W,H,TextureFormat.RGBA32,false,true);
            texture.SetPixels32(data);
            texture.Apply(false);
            string file=Folder+name+".png";
            File.WriteAllBytes(file, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(file);
            importer.sRGBTexture=false;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency=false;
            importer.mipmapEnabled=true;
            importer.wrapModeU=TextureWrapMode.Repeat;
            importer.wrapModeV=TextureWrapMode.Clamp;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.maxTextureSize=W;
            importer.filterMode=FilterMode.Trilinear;
            importer.anisoLevel=4;
            importer.SaveAndReimport();
        }

        [MenuItem("Tools/Layer Lab/Rebuild pattern maps")]
        public static void Rebuild()
        {
            var data=new Field[W*H];
            var control=new Color32[W*H];
            var slope=new Color32[W*H];
            foreach(Sample sample in Enum.GetValues(typeof(Sample)))
            {
                Parallel.For(0,H,y=>
                {
                    for(int x=0;x<W;x++)
                    {
                        float u=(x+.5f)/W,v=(y+.5f)/H,noise=Hash(x,y)-.5f;
                        Field f=sample==Sample.Enamel?Enamel(u,v,noise):sample==Sample.Brocade?Brocade(u,v,noise):Patina(u,v,noise);
                        data[y*W+x]=f;
                        control[y*W+x]=new Color32(Byte(f.r),Byte(f.g),Byte(f.b),Byte(f.a));
                    }
                });
                Parallel.For(0,H,y=>
                {
                    for(int x=0;x<W;x++)
                    {
                        Field left=data[y*W+(x+W-1)%W], right=data[y*W+(x+1)%W];
                        Field down=data[Math.Max(0,y-1)*W+x], up=data[Math.Min(H-1,y+1)*W+x];
                        slope[y*W+x]=new Color32(Byte(.5f+.25f*(left.height-right.height)),Byte(.5f+.25f*(down.height-up.height)),
                                                Byte(.5f+.25f*(left.top-right.top)),Byte(.5f+.25f*(down.top-up.top)));
                    }
                });
                Save(sample+"Pattern",control);
                Save(sample+"Slopes",slope);
            }
        }
    }
}
