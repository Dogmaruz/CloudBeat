using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>Finish the seven imported hats without rebuilding meshes, fitted prefabs or catalog entries.</summary>
    public static class CloudHatFabric
    {
        const string Content = "Assets/RadioArchipelago/Content/";
        const string Materials = Content + "Modular/Materials/";
        const string NormalPath = Materials + "HatStitchNormal.png";
        const int TileSize = 128;

        // UVs cover the entire accessory atlas. Keep the existing sculpted braid on the
        // beanie legible and use a finer, quieter weave on the visor and aviator goggles.
        static readonly (string name, float repeats, float strength)[] Hats =
        {
            ("AmberBeret", 27f, .73f),
            ("AviatorCap", 36f, .35f),
            ("ExplorerHat", 32f, .48f),
            ("NavigatorCap", 33f, .52f),
            ("ObservatoryCap", 25f, .81f),
            ("SailorBeret", 28f, .68f),
            ("SignalBeanie", 21f, .95f)
        };

        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Apply hat fabric in Edit Mode.");
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>(Content + "CourierCatalog.asset");
            if (!catalog || catalog.entries.Length == 0) throw new InvalidDataException("Missing courier catalog.");

            var materials = new Material[Hats.Length];
            var items = new CourierEquipmentDefinition[Hats.Length];
            int overrides = 0;
            // Validate every active fit before the first write. Only shared materials change.
            for (int i = 0; i < Hats.Length; i++)
            {
                string name = Hats[i].name;
                var item = items[i] = catalog.FindEquipment("hat_" + name, CourierEquipmentKind.Hat);
                var mat = materials[i] = AssetDatabase.LoadAssetAtPath<Material>(Materials + "Hats_" + name + ".mat");
                if (!mat || mat.shader.name != "Universal Render Pipeline/Lit" ||
                    !mat.GetTexture("_BaseMap") || !mat.GetTexture("_BumpMap"))
                    throw new InvalidDataException("Missing original Lit material or textures for " + name);
                if (item == null || !item.prefab || !item.icon ||
                    AssetDatabase.GetAssetPath(item.icon) != Content + "Modular/Icons/Hats_" + name + ".png")
                    throw new InvalidDataException("Missing original hat or icon for " + name);
                CheckMaterial(item.prefab, mat);
                foreach (var hero in catalog.entries)
                {
                    var fit = hero.prefab.GetComponent<CourierWardrobeRig>()?.profile?.FindFit(item.id);
                    if (fit == null) throw new InvalidDataException("Missing fit for " + hero.assetId + "/" + item.id);
                    if (!fit.prefabOverride) continue;
                    CheckMaterial(fit.prefabOverride, mat);
                    overrides++;
                }
            }

            var normal = StitchNormal();
            Undo.RecordObjects(materials, "Apply matte fabric to imported hats");
            for (int i = 0; i < Hats.Length; i++)
            {
                var mat = materials[i];
                mat.SetTexture("_MetallicGlossMap", null);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Smoothness", .075f);
                mat.SetFloat("_SpecularHighlights", 0f);
                mat.SetFloat("_EnvironmentReflections", 0f);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

                // URP Lit samples both detail maps with _DetailAlbedoMap_ST. Its default
                // linear-grey detail albedo leaves the imported colours and badges intact.
                mat.SetTexture("_DetailNormalMap", normal);
                mat.SetFloat("_DetailNormalMapScale", Hats[i].strength);
                mat.SetTextureScale("_DetailAlbedoMap", Vector2.one * Hats[i].repeats);
                mat.SetFloat("_DetailAlbedoMapScale", 1f);
                mat.DisableKeyword("_DETAIL_SCALED");
                mat.EnableKeyword("_DETAIL_MULX2");
                mat.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
            }
            for (int i = 0; i < Hats.Length; i++)
            {
                var item = items[i];
                string path = AssetDatabase.GetAssetPath(item.icon);
                string guid = AssetDatabase.AssetPathToGUID(path);
                var icon = ModularCourierAssetBuilder.IconForPrefab(item.prefab, "Hats_" + Hats[i].name);
                if (!icon || item.icon != icon || AssetDatabase.AssetPathToGUID(path) != guid)
                    throw new InvalidDataException("Hat icon reference changed at " + path);
            }
            Debug.Log($"CLOUD_HAT_FABRIC PASS {Hats.Length} materials and icons, " +
                      $"{Hats.Length * catalog.entries.Length} fits including {overrides} shared overrides.");
        }

        static void CheckMaterial(GameObject prefab, Material material)
        {
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            if (!renderers.Any(r => r.sharedMaterials.Contains(material)))
                throw new InvalidDataException(prefab.name + " does not use " + material.name);
        }

        // Each stitch is a pair of tapered yarn strands. The periodic height and its
        // derivatives meet at the edges, including when generating the coarsest mips.
        static float Height(float u, float v)
        {
            u = Mathf.Repeat(u, 1f) - .5f;
            v = Mathf.Repeat(v, 1f);
            float envelope = Mathf.Sin(v * Mathf.PI);
            float strand = .09f + .24f * v;
            float a = (u - strand) / .125f, b = (u + strand) / .125f;
            float yarn = Mathf.Exp(-a * a) + Mathf.Exp(-b * b);
            float ply = 1f + .085f * Mathf.Cos(2f * Mathf.PI * (8f * u + 3f * v));
            return envelope * envelope * yarn * ply;
        }

        static Texture2D StitchNormal()
        {
            const float step = 4f / TileSize;
            var pixels = new Color32[TileSize * TileSize];
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float u = (x + .5f) * step, v = (y + .5f) * step;
                var n = new Vector3(Height(u - step, v) - Height(u + step, v),
                    Height(u, v - step) - Height(u, v + step), 1.65f).normalized;
                pixels[y * TileSize + x] = new Color(.5f + .5f * n.x, .5f + .5f * n.y, .5f + .5f * n.z);
            }
            var texture = new Texture2D(TileSize, TileSize, TextureFormat.RGBA32, false, true);
            byte[] png;
            try
            {
                texture.SetPixels32(pixels);
                texture.Apply(false);
                png = texture.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
            if (!File.Exists(NormalPath) || !File.ReadAllBytes(NormalPath).SequenceEqual(png))
            {
                File.WriteAllBytes(NormalPath, png);
                AssetDatabase.ImportAsset(NormalPath, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(NormalPath);
            importer.textureType = TextureImporterType.NormalMap;
            importer.convertToNormalmap = false;
            importer.sRGBTexture = false;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 2;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = TileSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            if (!imported || imported.mipmapCount < 2) throw new InvalidDataException(NormalPath);
            return imported;
        }
    }
}
