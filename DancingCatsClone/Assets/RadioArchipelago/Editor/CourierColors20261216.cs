using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>Builds shared colourways while retaining the existing fitted sockets for each courier.</summary>
    public static class CourierColors20261216
    {
        const string Root = "Assets/RadioArchipelago/Content/Modular/";
        const string Scarf = "scarf_NoriBlue";

        const CourierEquipmentKind Cloth = CourierEquipmentKind.Scarf;

        public static void Build(CourierCatalog catalog)
        {

            foreach (string model in new[] {"NoriBlue", "TikoCoral"})
            {
                var source = catalog.FindEquipment("scarf_" + model, Cloth).prefab;
                if (source.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh.GetBlendShapeIndex("FoldAtBack") >= 0)
                    continue;
                AssetDatabase.ImportAsset("Assets/RadioArchipelago/Imported/Modular/Scarves/" + model + "/Model.fbx",
                    ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
            var scarf = catalog.FindEquipment(Scarf, Cloth);
            if (scarf?.prefab == null)
                throw new InvalidDataException("Missing Nori scarf.");
            var entries = new List<CourierEquipmentDefinition>(catalog.equipment);
            var additions = new List<CourierEquipmentDefinition>();
            Add(scarf, "Mint", "Мятный шарф", new Color32(58, 181, 139, 255));
            Add(scarf, "Honey", "Медовый шарф", new Color32(226, 151, 38, 255));
            Add(scarf, "Lilac", "Сиреневый шарф", new Color32(166, 106, 205, 255));
            foreach (var hero in catalog.entries) Fit(hero, additions);
            catalog.equipment = entries.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);

            void Add(CourierEquipmentDefinition source, string name, string label, Color colour)
            {
                string key = "scarf_" + name;
                string path = Root + "Scarves/" + name + ".prefab";
                var copy = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(source.prefab));
                try
                {
                    copy.name = name;
                    DyeScarf(copy, name, colour);
                    PrefabUtility.SaveAsPrefabAsset(copy, path, out bool ok);
                    if (!ok) throw new IOException("Could not save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(copy); }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var item = new CourierEquipmentDefinition
                {
                    id = key, kind = source.kind, displayName = label, prefab = prefab,
                    icon = ModularCourierAssetBuilder.IconForPrefab(prefab, "Scarves_" + name)
                };
                int index = entries.FindIndex(e => e?.id == key);
                if (index < 0) entries.Add(item); else entries[index] = item;
                additions.Add(item);
            }
        }

        static void Fit(CourierDefinition hero, List<CourierEquipmentDefinition> additions)
        {
            string path = AssetDatabase.GetAssetPath(hero.prefab);
            var copy = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var profile = copy.GetComponent<CourierWardrobeRig>().profile;
                var fits = new List<CourierEquipmentFit>(profile.equipmentFits);
                bool changed = false;
                foreach (var item in additions)
                {
                    string template = Scarf;
                    var source = profile.FindFit(template);
                    if (source == null) throw new InvalidDataException(hero.assetId + " needs a fit for " + template);
                    // Copy every harness and axis parameter, never change the source fit or an existing hat.
                    var fit = new CourierEquipmentFit();
                    EditorUtility.CopySerializedManagedFieldsOnly(source, fit);
                    fit.equipmentId = item.id;
                    int index = fits.FindIndex(f => f?.equipmentId == item.id);
                    if (index < 0) fits.Add(fit);
                    else if (JsonUtility.ToJson(fits[index]) == JsonUtility.ToJson(fit)) continue;
                    else fits[index] = fit;
                    changed = true;
                }
                if (!changed) return;
                profile.equipmentFits = fits.ToArray();
                PrefabUtility.SaveAsPrefabAsset(copy, path, out bool ok);
                if (!ok) throw new IOException("Could not update " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(copy); }
        }

        static void DyeScarf(GameObject root, string name, Color dye)
        {
            var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var cloth = new Material(skin.sharedMaterial);
            // Divide out the measured median of NoriBlue's albedo. A colour multiplier
            // retains the actual woven texture, roughness, normal map and original UVs.
            Color fabric = new Color32(107, 151, 190, 255);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            if (linear) { fabric = fabric.linear; dye = dye.linear; }
            var tint = new Color(dye.r / fabric.r, dye.g / fabric.g, dye.b / fabric.b);
            cloth.SetColor("_BaseColor", linear ? tint.gamma : tint);

            string path = Root + "Materials/Scarves_" + name + ".mat";
            cloth.name = "Scarves_" + name;
            var prior = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!prior) { AssetDatabase.CreateAsset(cloth, path); skin.sharedMaterial = cloth; }
            else
            {
                EditorUtility.CopySerialized(cloth, prior);
                UnityEngine.Object.DestroyImmediate(cloth);
                EditorUtility.SetDirty(prior);
                AssetDatabase.SaveAssetIfDirty(prior);
                skin.sharedMaterial = prior;
            }
        }
    }
}
