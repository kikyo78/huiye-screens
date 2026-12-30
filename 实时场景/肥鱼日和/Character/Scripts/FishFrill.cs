using System;
using UnityEngine;

namespace DaFeiYu
{
    /// <summary>肩带、肩花边的 44 根骨：手臂压过来时肩带往领子那边让，花边贴着袖子立起来（算法在 FishFrillSolve）。FishCharacter.Tick 每帧调一次，只看当前姿势。
    /// 骨头都挂在胸骨下的「FrillRoot」里，它的局部空间 = 网格绑定姿势的空间、毫米。</summary>
    [DisallowMultipleComponent]
    public sealed unsafe class FishFrill : MonoBehaviour
    {
        [Header("FishFrillSetup.Bake 填")]
        public Transform root; public Transform[] from, bones; public Matrix4x4[] bind; public TextAsset data;   // from：骨盆、脊柱，左肩、上臂、前臂，右边三个；bind：它们的绑定矩阵 × 毫米
        public bool on = true;   // false = 骨头停在站姿（大肥鱼.json 的 frill）
        float[] d; readonly float[] m = new float[FishFrillSolve.Skins * 12], o = new float[FishFrillSolve.Bones * 7];
        public void Tick()
        {
            if (d == null) { var b = data.bytes; d = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, d, 0, b.Length); }
            var inv = root.worldToLocalMatrix;
            for (int i = 0, k = 0; i < from.Length; i++) { var s = on ? inv * from[i].localToWorldMatrix * bind[i] : Matrix4x4.identity; m[k++] = s.m00; m[k++] = s.m01; m[k++] = s.m02; m[k++] = s.m03; m[k++] = s.m10; m[k++] = s.m11; m[k++] = s.m12; m[k++] = s.m13; m[k++] = s.m20; m[k++] = s.m21; m[k++] = s.m22; m[k++] = s.m23; }
            fixed (float* D = d, M = m, O = o) FishFrillSolve.Run(D, M, O);
            for (int i = 0, k = 0; i < bones.Length; i++, k += 7) bones[i].SetLocalPositionAndRotation(new Vector3(o[k], o[k + 1], o[k + 2]), new Quaternion(o[k + 3], o[k + 4], o[k + 5], o[k + 6]));
        }
    }
}
