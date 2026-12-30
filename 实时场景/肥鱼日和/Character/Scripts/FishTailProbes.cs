using UnityEngine;

namespace DaFeiYu
{
    /// <summary>
    /// 尾鳍底部探针（编辑器 FishCharSetup 从 WhaleTail 网格预烘，筛选条件同原 WhaleTailPat：根空间 z≥.37、y≤.119、主骨在 Tail03 之下）。
    /// 运行版重布线后要重烘一次。
    /// </summary>
    public sealed class FishTailProbes : ScriptableObject
    {
        public string joint = "Tail03";
        public string[] boneNames;      // 用到的骨
        public Matrix4x4[] bindposes;   // 与 boneNames 一一对应
        public Vector3[] points;        // 网格空间顶点
        public int[] bones;             // 每个探针 4 个，指向 boneNames
        public float[] weights;         // 每个探针 4 个
        public int[] keep;              // 运行时用的精简子集：静止姿态下按 0.006 BU 网格每格只留最低的一个（贴地包络不变，计算量约 1/8）
    }
}
