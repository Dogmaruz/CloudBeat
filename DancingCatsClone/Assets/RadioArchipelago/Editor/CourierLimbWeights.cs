using System;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Keep the supplied T-pose and original FBX editable. Apply the same envelopes to
    // both sides of each 2.1 m body at import, before Unity packages the GPU skin.
    sealed class CourierLimbWeights : AssetPostprocessor
    {
        const string Models = "Assets/RadioArchipelago/Imported/Modular/Characters/";

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(Models, StringComparison.Ordinal) ||
                !assetPath.EndsWith("/Model.fbx", StringComparison.Ordinal)) return;

            // Invalidate only the character imports when these envelopes change.
            // A global model-importer version bump would reimport all island FBXs.
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/CourierLimbWeights.cs");
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!skin || !skin.sharedMesh) return;
            var bones = skin.bones;
            if (bones.Length != 7) return;
            int Find(string name) => Array.FindIndex(bones, t => t && t.name == name);
            int torso = Find("body"), head = Find("head"), root = Find("root");
            int leftArm = Find("arm.L"), rightArm = Find("arm.R");
            int leftFoot = Find("foot.L"), rightFoot = Find("foot.R");
            if (torso < 0 || head < 0 || root < 0 || leftArm < 0 || rightArm < 0 || leftFoot < 0 || rightFoot < 0)
                return;

            // Work in the model's rest frame. The Blender importer applies a scale of
            // 100 to the armature as well as a separate axis conversion to the mesh.
            var frame = model.transform.worldToLocalMatrix;
            var local = frame * skin.transform.localToWorldMatrix;
            Vector3 Joint(int index) => frame.MultiplyPoint3x4(bones[index].position);
            Vector3 origin = Joint(root), upper = Joint(head);
            float height = (upper - origin).y / .57f;
            if (Mathf.Abs(height - 2.1f) > .01f) return;
            Vector3 armL = Joint(leftArm), armR = Joint(rightArm), footL = Joint(leftFoot), footR = Joint(rightFoot);
            var mesh = skin.sharedMesh;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            bool patched = HasOriginalSeams(assetPath, mesh);
            if (patched) SealSeams(mesh, local, vertices, assetPath == Models + "Piko/Model.fbx");
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = local.MultiplyPoint3x4(vertices[i]);
                bool left = (p.x - origin.x) * (armL.x - origin.x) > 0;
                float y = p.y - origin.y;
                float influence;
                int limb;
                if (y < .42f)
                {
                    // The old horizontal band also moved the entire underside of the
                    // belly. A rounded ankle socket keeps the opposite heel independent.
                    limb = left ? leftFoot : rightFoot;
                    Vector3 delta = p - (left ? footL : footR);
                    float radius = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
                    influence = (1 - Ease(.096f, .37f, y))
                        * (1 - Ease(.13f, .32f, radius - .25f * y))
                        * Ease(0, .154f, Mathf.Abs(p.x - origin.x));
                }
                else
                {
                    // Widen the shoulder blend around its full circumference. Softening
                    // only along X pinches the underarm when the paw swings down by 55°.
                    limb = left ? leftArm : rightArm;
                    Vector3 a = left ? armL : armR;
                    Vector3 d = p - a;
                    float radius = Mathf.Sqrt(d.y * d.y + d.z * d.z);
                    float reach = d.x * Mathf.Sign(a.x - origin.x);
                    influence = Ease(-.125f - radius * .26f, .26f + radius * .36f, reach)
                        * (1 - Ease(.15f, .43f, radius));
                }

                // Preserve body_author.py's original neck distribution, including the
                // Blink region. Leave untouched vertices outside both sets of envelopes.
                BoneWeight old = weights[i];
                if (!patched && influence == 0 && old.boneIndex0 != limb && old.boneIndex1 != limb && old.boneIndex2 != limb) continue;
                float skull = Ease(.53f * height, .66f * height, y) * (1 - influence);
                float body = Mathf.Max(0, 1 - influence - skull);
                int b0 = limb, b1 = torso, b2 = head;
                Sort(ref b0, ref influence, ref b1, ref body);
                Sort(ref b1, ref body, ref b2, ref skull);
                Sort(ref b0, ref influence, ref b1, ref body);
                weights[i] = new BoneWeight {
                    boneIndex0 = b0, weight0 = influence,
                    boneIndex1 = b1, weight1 = body,
                    boneIndex2 = b2, weight2 = skull
                };
            }
            mesh.boneWeights = weights;
        }

        // These are the two original triangulations with open seams. Do not
        // apply their local corrections to a future replacement mesh.
        internal static bool HasOriginalSeams(string path, Mesh mesh) => mesh.subMeshCount == 1 &&
            (path == Models + "Piko/Model.fbx" && mesh.GetIndexCount(0) == 91754 * 3 ||
             path == Models + "Rumi/Model.fbx" && mesh.GetIndexCount(0) == 91633 * 3);

        static void SealSeams(Mesh mesh, Matrix4x4 local, Vector3[] vertices, bool piko)
        {
            // Close tiny clusters of open edges beneath Piko's eye, at Rumi's
            // cheeks and ear. Keep the existing UVs on each side of the seams.
            // Each patch has a single exterior ring. Collapse its damaged centre,
            // then omit only the triangles whose endpoints now coincide.
            var inverse = local.inverse;
            var group = new byte[vertices.Length];
            void Patch(byte id, Vector3 centre, float radius)
            {
                var vertex = inverse.MultiplyPoint3x4(centre);
                for (int i = 0; i < vertices.Length; i++)
                {
                    if ((local.MultiplyPoint3x4(vertices[i]) - centre).sqrMagnitude >= radius * radius) continue;
                    group[i] = id;
                    vertices[i] = vertex;
                }
            }
            if (piko)
                Patch(1, new Vector3(.23517f, 1.20169f, .42679f), .00689f);
            else
            {
                Patch(1, new Vector3(-.47448f, 1.19713f, .36313f), .00335f);
                Patch(2, new Vector3(.49836f, 1.60048f, .04255f), .01307f);
                Patch(3, new Vector3(.47986f, 1.16238f, .37108f), .01008f);
            }
            int write = 0;
            var tris = mesh.triangles;
            bool Joined(int a, int b) => group[a] != 0 && group[a] == group[b];
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                if (Joined(a, b) || Joined(b, c) || Joined(c, a)) continue;
                tris[write++] = a; tris[write++] = b; tris[write++] = c;
            }
            if (write == tris.Length) return;
            mesh.vertices = vertices;
            mesh.SetTriangles(tris, 0, write, 0, false);
            // Only the eye patch lies inside a blend shape. Give all coincident
            // copies the same displacement so blinking cannot open the seam.
            if (!piko || mesh.blendShapeCount != 1 || mesh.GetBlendShapeFrameCount(0) != 1) return;
            string name = mesh.GetBlendShapeName(0);
            float value = mesh.GetBlendShapeFrameWeight(0, 0);
            var delta = new Vector3[vertices.Length];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector3[vertices.Length];
            mesh.GetBlendShapeFrameVertices(0, 0, delta, normals, tangents);
            var average = Vector3.zero;
            int count = 0;
            for (int i = 0; i < vertices.Length; i++) if (group[i] != 0) { average += delta[i]; count++; }
            average /= count;
            for (int i = 0; i < vertices.Length; i++) if (group[i] != 0) delta[i] = average;
            mesh.ClearBlendShapes();
            mesh.AddBlendShapeFrame(name, value, delta, normals, tangents);
        }

        static float Ease(float from, float to, float value)
        {
            float t = Mathf.InverseLerp(from, to, value);
            return t * t * (3 - 2 * t);
        }

        static void Sort(ref int a, ref float x, ref int b, ref float y)
        {
            if (x >= y) return;
            (x, y) = (y, x);
            (a, b) = (b, a);
        }
    }
}
