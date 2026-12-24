using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoastalSanctuary.Editor
{
    internal static class TopazSkinBinding
    {
        // WHY: The supplied Topaz has only the companion skeleton. Guinaifen shares her centimetre-scale rest pose.
        internal static void Apply(GameObject model, GameObject donor, string folder)
        {
            var body = model.GetComponentsInChildren<MeshFilter>().Single(m => m.name == "Body");
            var reference = donor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(m => m.name == "Body");
            var main = reference.transform.parent.Find("Main");
            var companion = body.transform.parent.Find("Main");
            if (!main || !companion || !companion.Find("pig_Root_M"))
                throw new InvalidOperationException("Unrecognized Topaz hierarchy.");

            Object.DestroyImmediate(companion.gameObject);
            var rig = Object.Instantiate(main, body.transform.parent, false);
            rig.name = "Main";
            var joints = rig.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
            foreach (var part in model.GetComponentsInChildren<MeshFilter>())
                if (part != body) part.transform.SetParent(joints["Head_M"], true);

            var mesh = Object.Instantiate(body.sharedMesh);
            mesh.name = "topaz_Body";
            mesh.bindposes = reference.sharedMesh.bindposes;
            mesh.boneWeights = TransferWeights(reference.sharedMesh, mesh.vertices);
            AssetDatabase.CreateAsset(mesh, folder + "/" + mesh.name + ".asset");

            var node = body.gameObject;
            var renderer = node.GetComponent<MeshRenderer>();
            var materials = renderer.sharedMaterials;
            Object.DestroyImmediate(renderer);
            Object.DestroyImmediate(body);
            var skin = node.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = reference.bones.Select(b => joints[b.name]).ToArray();
            skin.rootBone = rig;
            skin.sharedMaterials = materials;
            skin.localBounds = mesh.bounds;
        }

        private static BoneWeight[] TransferWeights(Mesh source, Vector3[] target)
        {
            Vector3[] points = source.vertices;
            BoneWeight[] weights = source.boneWeights;
            var order = Enumerable.Range(0, points.Length).OrderBy(i => points[i].y).ToArray();
            var result = new BoneWeight[target.Length];
            var nearest = new (float distance, int index)[4];
            var influence = new Dictionary<int, float>(16);
            int start = 0;
            foreach (int v in Enumerable.Range(0, target.Length).OrderBy(i => target[i].y))
            {
                var point = target[v];
                while (start < order.Length && points[order[start]].y < point.y) start++;
                Array.Fill(nearest, (float.PositiveInfinity, -1));
                // WHY: Search outwards in height order so distant rows can be discarded without scanning the whole mesh.
                for (int step = -1; step <= 1; step += 2)
                {
                    for (int k = step < 0 ? start - 1 : start; k >= 0 && k < order.Length; k += step)
                    {
                        var delta = points[order[k]] - point;
                        if (delta.y * delta.y > nearest[3].distance) break;
                        float d = delta.sqrMagnitude;
                        if (d >= nearest[3].distance) continue;
                        int at = 3;
                        while (at > 0 && d < nearest[at - 1].distance)
                        {
                            nearest[at] = nearest[at - 1];
                            at--;
                        }
                        nearest[at] = (d, order[k]);
                    }
                }

                influence.Clear();
                foreach (var (distance, index) in nearest)
                {
                    var w = weights[index];
                    float factor = 1f / Mathf.Max(distance, 0.0001f);
                    Add(w.boneIndex0, w.weight0 * factor);
                    Add(w.boneIndex1, w.weight1 * factor);
                    Add(w.boneIndex2, w.weight2 * factor);
                    Add(w.boneIndex3, w.weight3 * factor);
                }
                var top = influence.OrderByDescending(p => p.Value).Take(4).ToArray();
                float sum = top.Sum(p => p.Value);
                Array.Resize(ref top, 4);
                result[v] = new BoneWeight
                {
                    boneIndex0 = top[0].Key, weight0 = top[0].Value / sum,
                    boneIndex1 = top[1].Key, weight1 = top[1].Value / sum,
                    boneIndex2 = top[2].Key, weight2 = top[2].Value / sum,
                    boneIndex3 = top[3].Key, weight3 = top[3].Value / sum
                };
            }
            return result;

            void Add(int bone, float weight)
            {
                if (weight <= 0f) return;
                influence.TryGetValue(bone, out float previous);
                influence[bone] = previous + weight;
            }
        }
    }
}
