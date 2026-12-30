using UnityEngine;

/// <summary>一台车的网格、贴图和轴。DaikokuImport.Make 从 FBX 和贴图做成 Resources/Daikoku/车_<名>.asset，异步读这一个就全带进来。
/// 网格顶点是 Unity 轴（车轴的 −y,z,x），以自己的轴心为原点；下面的位置和转轴都是车轴：x 前、y 左、z 上，米，右手系。</summary>
public class DaikokuModel : ScriptableObject
{
    public Mesh body, glass, popL, popR;            // 没有跳灯的车 popL、popR 是 null
    public Mesh[] wheel = new Mesh[4];              // 左前、右前、左后、右后
    public Texture 色, 法, 质, 灯, 警灯;             // 警灯只有警车有
    public Texture[] 涂 = { };                       // 另外几套涂装，只换「色」；警车没有
    public Vector3[] hub = new Vector3[4];          // 轮心，顺序同 wheel
    public Vector3 hingeL, hingeR, axisL, axisR;    // 跳灯的铰链和转轴
    public float popAngle;                          // 抬到顶转多少度，按右手系绕转轴为正
    public Mesh lampBase, lampCover, armA, armB;    // 警车会升的灯条：座（不透明）、红罩（玻璃）；剪式支臂 甲（左高右低）、乙（右高左低），以臂中点的销轴为原点、水平摆放。别的车都是 null
    public Vector3 armAt; public float armLength, armLow, armHigh;   // 收起时臂的中点；臂多长；收起、升到顶时和水平面夹几度

    /// <summary>编号是 run 的这一台穿哪套：原色或者「涂」里的一套，从开进来到开走都不变。</summary>
    public Texture Skin(long run) { int k = DaikokuShow.Coat(run, 涂.Length + 1); return k == 0 ? 色 : 涂[k - 1]; }
    /// <summary>灯条升了几成（0–1）→ 抬高多少米；degrees：支臂和水平面的夹角。两头左右对称地往里收，所以臂的中点正好抬一半。</summary>
    public float Lift(float k, out float degrees)
    {
        float low = Mathf.Sin(armLow * Mathf.Deg2Rad), s = Mathf.Lerp(low, Mathf.Sin(armHigh * Mathf.Deg2Rad), k); degrees = Mathf.Asin(s) * Mathf.Rad2Deg; return armLength * (s - low);
    }
}
