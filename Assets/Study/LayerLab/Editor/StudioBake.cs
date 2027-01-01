using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static System.MathF;

namespace LayerLab.Editor
{
    // 与实验用地面、背景解耦的照明标定环境。模拟矩形柔光箱和两条轮廓灯。
    // 每个 mip 单独积分 GGX，避免把普通等比缩小当作粗糙反射。
    public static class StudioBake
    {
        const int Size = 128;
        const string FileName = LayerBuild.Root + "Art/NorthRoom.asset";

        static Vector3 Direction(int face, float u, float v)
        {
            switch (face)
            {
                case 0: return new Vector3(1,-v,-u).normalized;
                case 1: return new Vector3(-1,-v,u).normalized;
                case 2: return new Vector3(u,1,v).normalized;
                case 3: return new Vector3(u,-1,-v).normalized;
                case 4: return new Vector3(u,-v,1).normalized;
                default: return new Vector3(-u,-v,-1).normalized;
            }
        }

        readonly struct Panel
        {
            readonly Vector3 n, t, b, energy;
            readonly float width, height;
            public Panel(Vector3 direction, float width, float height, Vector3 energy)
            {
                n = direction.normalized;
                t = Vector3.Cross(Vector3.up,n).normalized;
                b = Vector3.Cross(n,t);
                this.width = width;
                this.height = height;
                this.energy = energy;
            }

            public Vector3 Sample(Vector3 r)
            {
                float z = Vector3.Dot(n,r);
                if (z < .01f) return Vector3.zero;
                float x = Abs(Vector3.Dot(r,t) / z), y = Abs(Vector3.Dot(r,b) / z);
                float d = Max(x - width, y - height);
                float w = Min(1,Max(0,.5f - d * 24));
                return energy * (w * w * (3 - 2 * w));
            }
        }

        static readonly Panel[] Boxes =
        {
            new Panel(new Vector3(-.72f, .94f, -.65f), .53f, .23f, new Vector3(4.8f, 5.1f, 5.4f)),
            new Panel(new Vector3(-.68f, .34f, -.73f), .39f, .033f, new Vector3(1.6f, 1.8f, 2.1f)),
            new Panel(new Vector3(.9f,.18f,.46f), .17f, .87f, new Vector3(3.8f, 2.7f, 1.72f)),
            new Panel(new Vector3(-.86f,.22f,.83f), .085f, 1.4f, new Vector3(2.8f, 3.75f, 5.7f)),
            new Panel(new Vector3(.2f,.52f,1f), .77f, .145f, new Vector3(2.0f, 2.5f, 3.55f)),
            new Panel(new Vector3(.1f,-.67f,-1f), .96f, .11f, new Vector3(.34f, .285f, .245f))
        };

        static Vector3 Room(Vector3 r)
        {
            float sky = Max(0,r.y + .08f);
            Vector3 v = new Vector3(.019f, .023f, .033f)
                        + new Vector3(.28f,.36f,.48f) * (sky*sky)
                        + new Vector3(.052f,.045f,.045f) * Max(0,-r.y);
            foreach (var box in Boxes) v += box.Sample(r);
            return v;
        }

        // 为法线等于视线的预积分构造切线空间的 L 方向。n·l 的权重归一化。
        static Vector3[] ReflectionSamples(int count, float roughness)
        {
            var samples = new Vector3[count];
            float a2 = roughness*roughness*roughness*roughness;
            for (int k=0;k<count;k++)
            {
                float u = (k + .5f) / count;
                float phi = k * 2.39996323f; // 黄金角序列
                float z = Sqrt((1-u)/(1+(a2-1)*u));
                float xy = 2*z*Sqrt(Max(0,1-z*z));
                samples[k] = new Vector3(xy*Cos(phi),xy*Sin(phi),2*z*z-1);
            }
            return samples;
        }

        [MenuItem("Tools/Layer Lab/Rebuild studio lighting")]
        public static void Rebuild()
        {
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(FileName);
            bool create = !cube;
            if (create) cube = new Cubemap(Size, TextureFormat.RGBAHalf, true) { name = "NorthRoom" };
            cube.wrapMode = TextureWrapMode.Clamp;
            cube.filterMode = FilterMode.Trilinear;
            for (int mip=0;mip<8;mip++)
            {
                int size = Size >> mip;
                var directions = ReflectionSamples(mip == 0 ? 1 : mip < 3 ? 192 : 640, mip/7f);
                var faces = new Color[6][];
                Parallel.For(0,6,f =>
                {
                    var pixels = new Color[size*size];
                    for (int y=0;y<size;y++)
                    for (int x=0;x<size;x++)
                    {
                        var n = Direction(f,(2*x+1f)/size-1,(2*y+1f)/size-1);
                        var t = Vector3.Cross(Abs(n.y) < .99f ? Vector3.up : Vector3.forward,n).normalized;
                        var b = Vector3.Cross(n,t);
                        Vector3 total = Vector3.zero;
                        float weights = 0;
                        foreach (var l in directions)
                        {
                            if (l.z <= 0) continue;
                            total += Room(t*l.x + b*l.y + n*l.z) * l.z;
                            weights += l.z;
                        }
                        total /= weights;
                        pixels[y*size+x] = new Color(total.x,total.y,total.z,1);
                    }
                    faces[f] = pixels;
                });
                for (int f=0;f<6;f++) cube.SetPixels(faces[f],(CubemapFace)f,mip);
            }
            cube.Apply(false,false);
            if (create) AssetDatabase.CreateAsset(cube, FileName);
            EditorUtility.SetDirty(cube);
            AssetDatabase.SaveAssetIfDirty(cube);
        }
    }
}
