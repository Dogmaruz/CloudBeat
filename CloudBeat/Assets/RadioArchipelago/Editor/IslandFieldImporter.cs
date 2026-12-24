using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // The bake lives in ArtSource/RadioArchipelago/Tools/bake_island_weather.py.
    // Upload once on import so the mobile player never has to build or retain a CPU volume.
    [ScriptedImporter(3, "islandfield")]
    public sealed class IslandFieldImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            var bytes = File.ReadAllBytes(context.assetPath);
            string name = Path.GetFileNameWithoutExtension(context.assetPath);
            Texture field;
            if (name == "CloudOptics" && bytes.Length == 88 * 60 * 48 * 5 * 2)
            {
                var volume = new Texture3D(88, 60, 48 * 5, TextureFormat.RG16, false);
                volume.SetPixelData(bytes, 0);
                volume.wrapMode = TextureWrapMode.Clamp;
                volume.filterMode = FilterMode.Bilinear;
                volume.Apply(false, true);
                field = volume;
            }
            else if ((name == "WeatherField" && bytes.Length == 512 * 512 * 4) ||
                     (name == "CloudSea" && bytes.Length == 2048 * 512 * 4))
            {
                var surface = new Texture2D(bytes.Length / (512 * 4), 512, TextureFormat.RGBA32, true, true);
                surface.SetPixelData(bytes, 0);
                surface.wrapMode = TextureWrapMode.Repeat;
                if (name == "CloudSea") surface.wrapModeV = TextureWrapMode.Clamp;
                surface.filterMode = FilterMode.Trilinear;
                surface.Apply(true, true);
                field = surface;
            }
            else throw new InvalidDataException("Invalid baked island data: " + context.assetPath);
            field.name = name;
            context.AddObjectToAsset("Field", field);
            context.SetMainObject(field);
        }
    }
}
