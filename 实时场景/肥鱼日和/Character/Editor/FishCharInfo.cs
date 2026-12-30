// 大肥鱼角色：工程体检（批处理入口）。只读，不改资产。
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaFeiYu.EditorTools
{
    public static class FishCharInfo
    {
        public const string Fbx = "Assets/DaFeiYu3D/Character/Model/DeepSeek.fbx";

        public static void Ping()
        {
            var s = new StringBuilder();
            s.AppendLine($"[INFO] Unity {Application.unityVersion}  colorSpace={QualitySettings.activeColorSpace}  quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            s.AppendLine($"[INFO] pipeline={(GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.name : "none")}  device={SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}");
            s.AppendLine($"[INFO] aniso={QualitySettings.anisotropicFiltering}  skinWeights={QualitySettings.skinWeights}  gpuSkinning={PlayerSettings.gpuSkinning}");
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            if (!go) { s.AppendLine("[INFO] FBX missing"); Debug.Log(s.ToString()); return; }
            int verts = 0, tris = 0;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(r => r.name))
            {
                var m = r.sharedMesh; int t = 0; for (int i = 0; i < m.subMeshCount; i++) t += (int)m.GetIndexCount(i) / 3;
                verts += m.vertexCount; tris += t;
                string fmt = string.Join(",", new[] { VertexAttribute.Normal, VertexAttribute.Color, VertexAttribute.TexCoord0, VertexAttribute.TexCoord1, VertexAttribute.TexCoord2, VertexAttribute.TexCoord3 }
                    .Select(a => m.HasVertexAttribute(a) ? a + ":" + m.GetVertexAttributeFormat(a) + "x" + m.GetVertexAttributeDimension(a) : a + ":-"));
                s.AppendLine($"[INFO] {r.name}: verts {m.vertexCount} tris {t} shapes {m.blendShapeCount} bones {r.bones.Length} readable {m.isReadable} {fmt}");
            }
            s.AppendLine($"[INFO] total verts {verts} tris {tris}");
            Debug.Log(s.ToString());
        }
    }
}
