using System;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ShediaoLogin.Editor
{
    /// <summary>Preserve the D3D block payload, mip chain and SRV colour space from the frame.</summary>
    [ScriptedImporter(1, "sdtex")]
    public sealed class CaptureTextureImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var file = File.ReadAllBytes(ctx.assetPath);
            using var reader = new BinaryReader(new MemoryStream(file, false));
            if (reader.ReadUInt32() != 0x31544453) throw new InvalidDataException("Expected SDT1");
            int w = reader.ReadInt32(), h = reader.ReadInt32();
            int levels = reader.ReadInt32(), layers = reader.ReadInt32();
            int format = reader.ReadInt32(), flags = reader.ReadInt32();
            var kind = format switch
            {
                71 => TextureFormat.DXT1,
                77 => TextureFormat.DXT5,
                83 => TextureFormat.BC5,
                98 => TextureFormat.BC7,
                28 => TextureFormat.RGBA32,
                87 => TextureFormat.BGRA32,
                61 => TextureFormat.R8,
                65 => TextureFormat.Alpha8,
                10 => TextureFormat.RGBAHalf,
                54 => TextureFormat.RHalf,
                _ => throw new InvalidDataException($"Unknown SD texture format {format}")
            };
            bool linear = (flags & 1) == 0;
            int offset = (int)reader.BaseStream.Position;
            Texture result;
            if (layers == 1)
            {
                var tex = new Texture2D(w, h, kind, levels, linear);
                var bytes = tex.GetRawTextureData<byte>();
                if (bytes.Length != file.Length - offset)
                    throw new InvalidDataException($"SD mip data length mismatch {bytes.Length} vs {file.Length - offset}");
                Unity.Collections.NativeArray<byte>.Copy(file, offset, bytes, 0, bytes.Length);
                tex.Apply(false, true);
                result = tex;
            }
            else
            {
                // Array stores a compact set of the original BC3 slices, each followed by its mips.
                if (kind != TextureFormat.DXT5) throw new InvalidDataException("Expected BC3 array");
                var arr = new Texture2DArray(w, h, layers, kind, levels, linear);
                for (int layer = 0; layer < layers; layer++)
                for (int mip = 0; mip < levels; mip++)
                {
                    arr.SetPixelData(file, mip, layer, offset);
                    offset += 16 * ((Math.Max(w >> mip, 1) + 3) / 4) * ((Math.Max(h >> mip, 1) + 3) / 4);
                }
                if (offset != file.Length) throw new InvalidDataException("SD array length mismatch");
                arr.Apply(false, true);
                result = arr;
            }
            result.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            result.filterMode = levels > 1 ? FilterMode.Trilinear : FilterMode.Bilinear;
            result.anisoLevel = levels > 1 ? 4 : 1;
            result.wrapMode = (flags & 2) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ctx.AddObjectToAsset("texture", result);
            ctx.SetMainObject(result);
        }
    }
}
