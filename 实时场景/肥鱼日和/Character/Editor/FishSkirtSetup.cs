using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DaFeiYu
{
    /// <summary>给角色加上裙子的 48 根骨和换好权重的网格（FishSkirt 用）。搭角色（FishCharSetup.Build）和搭场景（FishSetup.Build）时各调一次，重复跑结果一样。
    /// 不动 FBX：按顶点位置对上 Data~/skirt_weights.bin（出数.py 写的），把网格另存一份 FishUniform.asset。</summary>
    public static class FishSkirtSetup
    {
        const string Root = "Assets/DaFeiYu3D/", MeshPath = Root + "Character/Model/FishUniform.asset", DataPath = Root + "Character/Model/FishSkirt.bytes";
        static void Need(bool ok, string msg) { if (!ok) throw new System.Exception("裙子：" + msg); }
        public static void Bake(GameObject root, StringBuilder log)
        {
            var ch = root.GetComponentInChildren<FishCharacter>(true); var all = ch.GetComponentsInChildren<Transform>(true); Transform F(string n) => all.First(t => t.name == n);
            var k = ch.GetComponent<FishSkirt>(); if (!k) k = ch.gameObject.AddComponent<FishSkirt>(); ch.skirt = k;
            if (!k.cloth) { k.cloth = F("Uniform").GetComponent<SkinnedMeshRenderer>(); k.plain = k.cloth.sharedMesh; k.plainBones = k.cloth.bones; k.plainBox = k.cloth.localBounds; }
            k.data = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath); Need(k.data, "没有 " + DataPath); k.hips = F("Hips"); k.legs = new[] { "Thigh.L", "Shin.L", "Foot.L", "Thigh.R", "Shin.R", "Foot.R" }.Select(F).ToArray(); k.press = new[] { "Forearm.L", "Hand.L", "Forearm.R", "Hand.R", "Chest" }.Select(F).ToArray();
            // 骨头：全部平挂在骨盆下（会沿自己的两个方向伸缩，不能一节套一节），先摆成站姿
            var f = new float[k.data.bytes.Length / 4]; System.Buffer.BlockCopy(k.data.bytes, 0, f, 0, f.Length * 4); int n = FishSkirtSolve.N; k.bones = new Transform[n * 3]; int hip = System.Array.IndexOf(k.plainBones, k.hips); Need(hip >= 0, "Uniform 没绑骨盆");
            var bind = k.plain.bindposes.ToList(); Need(bind.Count == k.plainBones.Length, "绑定矩阵和骨头数对不上");
            for (int j = 0; j < n; j++) for (int i = 0; i < 3; i++)
            {
                string name = $"Bell{j:00}{"abc"[i]}"; var t = k.hips.Find(name); if (!t) { t = new GameObject(name).transform; t.SetParent(k.hips, false); t.gameObject.layer = k.hips.gameObject.layer; }
                var (p, q) = FishSkirt.Pose(j, f[n * 11 + j * 3 + i], f[j * 8 + i * 2], f[j * 8 + i * 2 + 1]); t.SetLocalPositionAndRotation(p, q); t.localScale = Vector3.one; k.bones[j * 3 + i] = t; bind.Add(Matrix4x4.TRS(p, q, Vector3.one).inverse * bind[hip]);
            }
            // 网格：裙子那几件换权重，灯笼裤藏在裙子里的上半截收瘦
            var m = Object.Instantiate(k.plain); m.name = "FishUniform"; var v = m.vertices; var w = m.boneWeights; var rows = new Dictionary<Vector3, (Vector3 p, BoneWeight w, bool cloth)>(); var hit = new HashSet<Vector3>(); int cloths = 0, slims = 0, first = k.plainBones.Length; var mix = new float[n * 3, first]; (int b, float w)[] Four(BoneWeight g) => new[] { (g.boneIndex0, g.weight0), (g.boneIndex1, g.weight1), (g.boneIndex2, g.weight2), (g.boneIndex3, g.weight3) };
            using (var r = new BinaryReader(File.OpenRead(Root + "Data~/skirt_weights.bin")))
            {
                Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) + Vector3.zero;   // +0：把 −0 变成 0，好当键
                for (int c = r.ReadInt32(); c > 0; c--) { Vector3 a = V(), b = V(); var g = r.ReadBytes(4).Select(x => x == 48 ? hip : k.plainBones.Length + x).ToArray(); rows[a] = (b, new BoneWeight { boneIndex0 = g[0], boneIndex1 = g[1], boneIndex2 = g[2], boneIndex3 = g[3], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() }, g[0] != k.plainBones.Length + 255); }
            }
            for (int i = 0; i < v.Length; i++) { var key = v[i] + Vector3.zero; if (!rows.TryGetValue(key, out var x)) continue; bool one = hit.Add(key); if (x.cloth) { if (one) foreach (var a in Four(x.w)) if (a.b >= first) foreach (var b in Four(w[i])) mix[a.b - first, b.b] += a.w * b.w; w[i] = x.w; cloths++; } else { v[i] = x.p; slims++; } }
            Need(hit.Count == rows.Count, $"模型和 skirt_weights.bin 对不上：{rows.Count} 个位置只找到 {hit.Count} 个（模型改过就重跑 出数.py）");
            // 每根新骨管的那些点原来跟着哪几根旧骨（FishSkirt 淡回旧裙子时用）
            var olds = new List<FishSkirt.Old>(); var sum = new float[n * 3]; for (int o = 0; o < n * 3; o++) { float full = 0; for (int b = 0; b < first; b++) full += mix[o, b]; for (int b = 0; b < first; b++) { mix[o, b] = mix[o, b] > .01f * full ? mix[o, b] : 0; sum[o] += mix[o, b]; } Need(sum[o] > 0, "这根新骨没管着点 " + k.bones[o].name); }
            for (int b = 0; b < first; b++) { var go = bind[b] * bind[hip].inverse; for (int o = 0; o < n * 3; o++) if (mix[o, b] > 0) { float y = mix[o, b] / sum[o]; Vector3 p = k.bones[o].localPosition, c = go.MultiplyPoint3x4(p); var q = k.bones[o].localRotation; olds.Add(new FishSkirt.Old { from = b, to = o, w = y, p = c * y, x = (go.MultiplyPoint3x4(p + q * new Vector3(1, 0, 0)) - c) * y, y = (go.MultiplyPoint3x4(p + q * Vector3.up) - c) * y }); } }
            k.olds = olds.ToArray();
            // 跟着裙骨的点：法线、切线两格改存布面里两条垂直的方向（切线 w=-1 作记号），着色器蒙完叉乘出朝向（FishCelCore.hlsl 的 clothNormal）。直接蒙法线，裙骨一压扁就歪
            var nor = m.normals; var tan = new Vector4[v.Length]; Need(nor.Length == v.Length && m.tangents.Length == 0, "制服应该有法线、没有切线"); Need(bind.All(b => b.determinant > 0), "绑定矩阵有镜像，叉乘会反");
            for (int i = 0; i < v.Length; i++) { tan[i] = new Vector4(1, 0, 0, 1); if (!Four(w[i]).Any(x => x.w > 0 && x.b >= first)) continue; var along = Vector3.Cross(nor[i], Mathf.Abs(nor[i].z) < .9f ? Vector3.forward : Vector3.right).normalized; var across = Vector3.Cross(nor[i], along); nor[i] = along; tan[i] = new Vector4(across.x, across.y, across.z, -1); }
            m.normals = nor; m.tangents = tan;
            m.vertices = v; m.boneWeights = w; m.bindposes = bind.ToArray(); m.bounds = k.plain.bounds;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath); if (old) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); m = old; } else AssetDatabase.CreateAsset(m, MeshPath);
            var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(m); k.mesh = m;   // 运行时不留 CPU 拷贝
            log.AppendLine($"裙子：48 根骨，{cloths} 个顶点换权重，{slims} 个顶点收瘦");
        }
    }
}
