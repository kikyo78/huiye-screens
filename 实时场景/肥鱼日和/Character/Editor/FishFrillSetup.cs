using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using DaFeiYu.EditorTools;

namespace DaFeiYu
{
    /// <summary>给角色加上肩带、肩花边的 44 根骨和换好权重的网格（FishFrill 用）。搭角色（FishCharSetup.Build）和搭场景（FishSetup.Build）时各调一次，重复跑结果一样。
    /// 不动 FBX：按顶点位置对上 Data~/frill_weights.bin（出数.py 写的），把网格另存一份 FishUniformFrill.asset，Uniform 换成它。
    /// 要在 FishSkirtSetup.Bake 前面跑：裙子拿 Uniform 现在的网格当底，再加它自己的 48 根骨。</summary>
    public static class FishFrillSetup
    {
        const string Root = "Assets/DaFeiYu3D/", MeshPath = Root + "Character/Model/FishUniformFrill.asset", DataPath = Root + "Character/Model/FishFrill.bytes"; const float MM = .006195f;
        static void Need(bool ok, string msg) { if (!ok) throw new System.Exception("肩花边：" + msg); }
        public static void Bake(string prefab, StringBuilder log) { using var e = new PrefabUtility.EditPrefabContentsScope(prefab); Bake(e.prefabContentsRoot, log); }
        public static void Bake(GameObject go, StringBuilder log)
        {
            var ch = go.GetComponentInChildren<FishCharacter>(true); var all = ch.GetComponentsInChildren<Transform>(true); Transform F(string n) => all.First(t => t.name == n);
            var k = ch.GetComponent<FishFrill>(); if (!k) k = ch.gameObject.AddComponent<FishFrill>(); ch.frill = k; k.data = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath); Need(k.data && k.data.bytes.Length == FishFrillSolve.Side * 8, "FishFrill.bytes 没有或大小不对");
            var cloth = F("Uniform").GetComponent<SkinnedMeshRenderer>(); var src = AssetDatabase.LoadAssetAtPath<GameObject>(FishCharInfo.Fbx).GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Uniform").sharedMesh;
            var bind = src.bindposes.ToList(); int old = bind.Count; var bones = cloth.bones.Take(old).ToList(); int At(string n) { int i = bones.FindIndex(b => b && b.name == n); Need(i >= 0, "Uniform 没有骨头 " + n); return i; }
            var mm = Matrix4x4.Scale(Vector3.one * MM); string[] arm = { "Shoulder.L", "UpperArm.L", "Forearm.L", "Shoulder.R", "UpperArm.R", "Forearm.R" }, body = { "Hips", "Spine", "Chest" };
            var need = body.Take(2).Concat(arm).Select(At).ToArray(); k.from = need.Select(i => bones[i]).ToArray(); k.bind = need.Select(i => bind[i] * mm).ToArray();
            // 根：胸骨下面，局部空间 = 网格绑定姿势的空间、毫米
            var chest = bones[At("Chest")]; var at = bind[At("Chest")] * mm; Transform Node(string n, Transform p) { var t = p.Find(n); if (!t) { t = new GameObject(n).transform; t.SetParent(p, false); t.gameObject.layer = p.gameObject.layer; } return t; }
            k.root = Node("FrillRoot", chest); k.root.SetLocalPositionAndRotation(at.GetColumn(3), at.rotation); k.root.localScale = at.lossyScale; var back = Matrix4x4.TRS(k.root.localPosition, k.root.localRotation, k.root.localScale); for (int i = 0; i < 16; i++) Need(Mathf.Abs(back[i] - at[i]) < 1e-5f, "胸骨的绑定矩阵不是等比的");
            var m = Object.Instantiate(src); m.name = "FishUniformFrill"; var v = m.vertices; var w = m.boneWeights; var rows = new Dictionary<Vector3, BoneWeight>(); var hit = new HashSet<Vector3>(); int count = 0; k.bones = new Transform[FishFrillSolve.Bones];
            using (var r = new BinaryReader(File.OpenRead(Root + "Data~/frill_weights.bin")))
            {
                Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) + Vector3.zero;   // +0：把 −0 变成 0，好当键
                for (int i = 0; i < k.bones.Length; i++)
                {
                    var p = V(); var q = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); int j = i % (FishFrillSolve.N * 2), s = j % FishFrillSolve.N; var t = Node((j < FishFrillSolve.N ? "Band" : "Frill") + "LR"[i / (FishFrillSolve.N * 2)] + s.ToString("00"), k.root);
                    t.SetLocalPositionAndRotation(p, q); t.localScale = Vector3.one; k.bones[i] = t; bones.Add(t); bind.Add(Matrix4x4.TRS(p, q, Vector3.one).inverse * mm.inverse);
                }
                var id = body.Select(At).ToArray();
                for (int c = r.ReadInt32(); c > 0; c--) { var p = V(); var g = r.ReadBytes(4).Select(x => x < FishFrillSolve.Bones ? old + x : id[x - FishFrillSolve.Bones]).ToArray(); rows[p] = new BoneWeight { boneIndex0 = g[0], boneIndex1 = g[1], boneIndex2 = g[2], boneIndex3 = g[3], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() }; }
            }
            for (int i = 0; i < v.Length; i++) { var key = v[i] + Vector3.zero; if (!rows.TryGetValue(key, out var x)) continue; hit.Add(key); w[i] = x; count++; }
            Need(hit.Count == rows.Count, $"模型和 frill_weights.bin 对不上：{rows.Count} 个位置只找到 {hit.Count} 个（模型改过就重跑 出数.py）");
            m.boneWeights = w; m.bindposes = bind.ToArray(); m.bounds = src.bounds;
            var was = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath); if (was) { EditorUtility.CopySerialized(m, was); Object.DestroyImmediate(m); m = was; } else AssetDatabase.CreateAsset(m, MeshPath);
            var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(m);   // 运行时不留 CPU 拷贝
            cloth.sharedMesh = m; cloth.bones = bones.ToArray(); k.Tick();
            // 裙子先装过的话，它记着的「原来的网格」要换成这一份（按名字找，没装裙子也能编译）
            foreach (var c in ch.GetComponents<MonoBehaviour>()) if (c && c.GetType().Name == "FishSkirt") { var s = new SerializedObject(c); if (!s.FindProperty("cloth").objectReferenceValue) continue; s.FindProperty("plain").objectReferenceValue = m; var a = s.FindProperty("plainBones"); a.arraySize = bones.Count; for (int i = 0; i < bones.Count; i++) a.GetArrayElementAtIndex(i).objectReferenceValue = bones[i]; s.ApplyModifiedPropertiesWithoutUndo(); }
            log.AppendLine($"肩花边：{k.bones.Length} 根骨，{count} 个顶点换权重");
        }
    }
}
