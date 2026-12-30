using System;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace GhostOf.Editor
{
    // Source texture rows and mesh UVs both follow the native top-left convention.
    // Keep the source block data as-is, including the authored mip chain.
    [ScriptedImporter(1, "ghtex")]
    public sealed class ArmourTextureImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] file = File.ReadAllBytes(ctx.assetPath);
            using var reader = new BinaryReader(new MemoryStream(file, false));
            if (reader.ReadUInt32() != 0x31544847) throw new InvalidDataException("Expected GHT1");
            int w = reader.ReadInt32(), h = reader.ReadInt32(), levels = reader.ReadInt32();
            int format = reader.ReadInt32(), flags = reader.ReadInt32();
            var kind = format switch
            {
                71 => TextureFormat.DXT1, 77 => TextureFormat.DXT5,
                80 => TextureFormat.BC4, 83 => TextureFormat.BC5, 98 => TextureFormat.BC7,
                61 => TextureFormat.R8, 49 => TextureFormat.RG16, 28 => TextureFormat.RGBA32,
                54 => TextureFormat.RHalf, 34 => TextureFormat.RGHalf, 10 => TextureFormat.RGBAHalf,
                _ => throw new InvalidDataException($"Unsupported texture format {format}")
            };
            var tex = new Texture2D(w, h, kind, levels, (flags & 1) == 0)
            {
                name = Path.GetFileNameWithoutExtension(ctx.assetPath),
                filterMode = levels > 1 ? FilterMode.Trilinear : FilterMode.Bilinear,
                wrapMode = (flags & 2) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                anisoLevel = levels > 1 ? 4 : 1
            };
            var data = tex.GetRawTextureData<byte>();
            int offset = (int)reader.BaseStream.Position;
            if (data.Length != file.Length - offset)
                throw new InvalidDataException($"Unexpected data length for {kind} at {w} x {h}");
            Unity.Collections.NativeArray<byte>.Copy(file, offset, data, 0, data.Length);
            tex.Apply(false, true);
            ctx.AddObjectToAsset("map", tex);
            ctx.SetMainObject(tex);
        }
    }
}

