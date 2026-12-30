using System;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace GhostOf.Editor
{
    // Deformed positions in metres. Normals, UVs and tangent signs are captured per draw.
    // TEXCOORD1 keeps the original projection for depth-tested light transfer.
    [ScriptedImporter(1, "ghmesh")]
    public sealed class ArmourMeshImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var r = new BinaryReader(File.OpenRead(ctx.assetPath));
            if (r.ReadUInt32() != 0x314d4847) throw new InvalidDataException("Expected GHM1");
            int count = r.ReadInt32(), indices = r.ReadInt32();
            if (count <= 0 || indices <= 0 || indices % 3 != 0 || r.BaseStream.Length != 12L + count * 68L + indices * 4L)
                throw new InvalidDataException("Invalid geometry data");
            Vector3 V() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var tangents = new Vector4[count];
            var uv = new Vector2[count];
            var capture = new Vector4[count];
            var colors = new Color32[count];
            var tris = new int[indices];
            for (int i = 0; i < count; ++i)
            {
                positions[i] = V();
                normals[i] = V();
                tangents[i] = new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                capture[i] = new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                colors[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            }
            for (int i = 0; i < indices; ++i) tris[i] = r.ReadInt32();
            var mesh = new Mesh
            {
                name = Path.GetFileNameWithoutExtension(ctx.assetPath),
                indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = positions, normals = normals, tangents = tangents, uv = uv, colors32 = colors
            };
            mesh.SetUVs(1, capture);
            mesh.SetTriangles(tris, 0, true);
            ctx.AddObjectToAsset("geometry", mesh);
            ctx.SetMainObject(mesh);
        }
    }
}

