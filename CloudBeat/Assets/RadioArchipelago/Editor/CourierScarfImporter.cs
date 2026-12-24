using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Behind the neck only, fold the loop into the gap under the backpack.
    // The scarf knot, drape and freely animated front tails are unchanged.
    sealed class CourierScarfImporter : AssetPostprocessor
    {
        const string Models = "Assets/RadioArchipelago/Imported/Modular/Scarves/";
        void OnPostprocessModel(GameObject model)
        {
            if (assetPath != Models+"NoriBlue/Model.fbx" && assetPath != Models+"TikoCoral/Model.fbx") return;
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/CourierScarfImporter.cs");
            var fabric = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!fabric || !fabric.sharedMesh) return;
            var mesh = fabric.sharedMesh;
            if (mesh.GetBlendShapeIndex("FoldAtBack") >= 0) return;
            var vertices = mesh.vertices;
            var offsets = new Vector3[vertices.Length];
            float yaw = assetPath.Contains("TikoCoral") ? -155f : -152f;
            var local = Matrix4x4.Rotate(Quaternion.Euler(0,yaw,0)) *
                model.transform.worldToLocalMatrix * fabric.transform.localToWorldMatrix;
            var forward = local.inverse.MultiplyVector(Vector3.forward);
            for (int i=0; i<vertices.Length; i++)
            {
                var point = local.MultiplyPoint3x4(vertices[i]);
                if (point.z >= 0) continue;
                // Keep the side folds over the straps. The compressed depth is
                // monotone so even the inner surface stays behind the outer fold.
                float shoulder = Mathf.InverseLerp(.21f,.47f,Mathf.Abs(point.x));
                float inward = Mathf.SmoothStep(.57f,.17f,shoulder);
                offsets[i] = forward * (Mathf.Max(0,-point.z-.024f) * inward);
            }
            mesh.AddBlendShapeFrame("FoldAtBack",100,offsets,null,null);
        }
    }
}
