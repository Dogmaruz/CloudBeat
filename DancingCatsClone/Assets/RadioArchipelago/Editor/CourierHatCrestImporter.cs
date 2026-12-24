using System;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Fold only the raised tips into the space under a closed hat. A blend shape
    // keeps the original unadorned silhouettes, UVs and Blink frames untouched.
    sealed class CourierHatCrestImporter : AssetPostprocessor
    {
        public const string Models = "Assets/RadioArchipelago/Imported/Modular/Characters/";
        public static bool NeedsFold(string id) => id == "Miro" || id == "Tiko" || id == "Lumen" ||
            id == "Rumi" || id == "Vela" || id == "Piko" || id == "Fira";
        public override int GetPostprocessOrder() => 100; // After blink and topology repairs.

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(Models, StringComparison.Ordinal) ||
                !assetPath.EndsWith("/Model.fbx", StringComparison.Ordinal)) return;
            string id = assetPath.Substring(Models.Length).Split('/')[0];
            if (!NeedsFold(id)) return;
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/CourierHatCrestImporter.cs");
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!skin || !skin.sharedMesh) return;
            var mesh = skin.sharedMesh;
            if (mesh.GetBlendShapeIndex(CourierHatCrest.Shape) >= 0) return;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var positions = new Vector3[vertices.Length];
            var directions = new Vector3[vertices.Length];
            var local = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var inverse = local.inverse;
            var toNormal = inverse.transpose;
            var fromNormal = local.transpose;
            for (int i = 0; i < vertices.Length; ++i)
            {
                var point = local.MultiplyPoint3x4(vertices[i]);
                if (point.y <= 1.38f) continue;
                var folded = Fold(id, point);
                if ((folded - point).sqrMagnitude < 1e-14f) continue;
                positions[i] = inverse.MultiplyVector(folded - point);

                // Transport the source normals through the same smooth mapping.
                // Recalculating them from triangle adjacency would mark UV seams.
                const float step = .0002f;
                Vector3 dx = (Fold(id, point + Vector3.right * step) - folded) / step;
                Vector3 dy = (Fold(id, point + Vector3.up * step) - folded) / step;
                Vector3 dz = (Fold(id, point + Vector3.forward * step) - folded) / step;
                Vector3 n = toNormal.MultiplyVector(normals[i]);
                Vector3 transported = Vector3.Cross(dy,dz) * n.x + Vector3.Cross(dz,dx) * n.y + Vector3.Cross(dx,dy) * n.z;
                directions[i] = fromNormal.MultiplyVector(transported).normalized - normals[i];
            }
            mesh.AddBlendShapeFrame(CourierHatCrest.Shape, 100, positions, directions, null);
        }

        // Soft monotonic compression. Adjacent cross sections stay in order and
        // vertex copies on opposite sides of a UV seam get identical displacements.
        static float Press(float value, float start, float amount)
        {
            float d = Mathf.Max(0, value - start);
            return value - amount * d * d / (d + .075f);
        }

        static Vector3 Fold(string id, Vector3 p)
        {
            float Ease(float a, float b, float value) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,value));
            if (id == "Lumen") p.y = Press(p.y, 1.55f, .86f);
            else if (id == "Fira") p.y = Press(p.y, 1.8f, .7f);
            else if (id == "Rumi")
            {
                float ears = Ease(1.38f, 1.56f, p.y);
                p.x = Mathf.Sign(p.x) * Press(Mathf.Abs(p.x), .515f, .95f * ears);
            }
            else if (id == "Piko" || id == "Vela")
            {
                bool piko = id == "Piko";
                float tips = Ease(1.53f, piko ? 1.78f : 1.72f, p.y);
                p.x = Mathf.Sign(p.x) * Press(Mathf.Abs(p.x), piko ? .24f : .335f, .95f * tips);
                p.y = Press(p.y, 1.68f, piko ? .85f : .76f);
            }
            else if (id == "Miro" || id == "Tiko")
            {
                // Both curls project diagonally past the visor and goggles.
                bool miro = id == "Miro";
                float tip = Ease(miro ? 1.60f : 1.64f, miro ? 1.73f : 1.77f, p.y);
                float radius = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                if (radius > 0)
                {
                    float scale = Press(radius, miro ? .27f : .355f, .975f * tip) / radius;
                    p.x *= scale;
                    p.z *= scale;
                }
                p.y = Press(p.y, miro ? 1.72f : 1.76f, miro ? .55f : .48f);
            }
            return p;
        }
    }
}
