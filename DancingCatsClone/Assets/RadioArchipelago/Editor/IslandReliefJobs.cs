using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RadioArchipelago.Editor
{
    /// <summary>Island import helpers shared by the public levels.</summary>
    public static class IslandReliefJobs
    {
        public const string ScenePath = IslandAbyssJobs.ScenePath;
        public const string ContentPath = "Assets/RadioArchipelago/Content/Islands/EmeraldRelief";
        internal static void Attach(GameObject model, Transform parent, string name, Func<string, Material> materialFor = null)
        {
            if (model == null) throw new InvalidOperationException("Relief FBX failed to import");
            var basis = new GameObject(name).transform; basis.SetParent(parent, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, parent.gameObject.scene); instance.transform.SetParent(basis, false);
            var anchors = instance.GetComponentsInChildren<Transform>(true);
            Transform origin = anchors.First(t => t.name == "RA_Origin"), north = anchors.First(t => t.name == "RA_North10");
            float yaw = Vector3.SignedAngle(north.position - origin.position, Vector3.back, Vector3.up);
            instance.transform.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * instance.transform.localRotation;
            if (anchors.First(t => t.name == "RA_X10").position.x < 0) basis.localScale = new Vector3(-1, 1, 1);
            foreach (var anchor in new[] { ("RA_Origin", Vector3.zero), ("RA_X10", new Vector3(10, 0, 0)), ("RA_North10", new Vector3(0, 0, -10)) })
                if (Vector3.Distance(anchors.First(t => t.name == anchor.Item1).position, anchor.Item2) > .002f)
                    throw new InvalidOperationException("Relief coordinate anchor mismatch: " + anchor.Item1);
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => (materialFor ?? MaterialFor)(m.name)).ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.On; renderer.receiveShadows = true;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        private static Material MaterialFor(string sourceName)
        {
            string name = Regex.Replace(sourceName.Replace(" (Instance)", ""), @"\.\d{3}$", "");
            string path = ContentPath + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                string source = name.Contains("StepTreads") ? "RA_Emerald_Wood" : name.Contains("BridgeDeck") ? "RA_Emerald_Rocks" : name;
                var original = AssetDatabase.LoadAssetAtPath<Material>(IslandPilotJobs.ContentPath + "/" + source + ".mat");
                material = original != null ? new Material(original) : new Material(Shader.Find("RadioArchipelago/Island Surface"));
                if (original == null)
                {
                    material.SetColor("_BaseColor", Color.white);
                    material.SetFloat("_Cull", name.Contains("Foliage") ? 0 : 2);
                    material.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(IslandPilotJobs.ImportPath + "/rock_albedo.png"));
                    material.SetFloat("_DetailStrength", name.Contains("Rocks") ? .65f : name.Contains("Terrain") ? .32f : 0);
                    material.SetFloat("_DetailScale", .35f);
                }
                material.name = name; AssetDatabase.CreateAsset(material, path);
            }
            bool ground = name.Contains("Terrain") || name.Contains("Road") || name.Contains("Bridge") || name.Contains("StepTreads");
            material.SetFloat("_ProtectGameplaySurface", ground ? 1 : 0);
            material.enableInstancing = true; EditorUtility.SetDirty(material);
            return material;
        }

        internal static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play Mode and wait for compilation before relief authoring");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene before relief authoring");
        }
    }
}
