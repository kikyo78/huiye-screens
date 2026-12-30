using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>DaikokuView 里画车流的那一半：什么车在哪由 DaikokuTraffic 算，这里把它们画进一张和格子图一样大的透明图（着色器 DaikokuPA/Traffic），合成时垫在主车下面。</summary>
public sealed partial class DaikokuView
{
    static readonly string[] Skies = { "夜", "黄昏", "白天" };      // 车流网.bytes 里三套光的次序
    [StructLayout(LayoutKind.Sequential)] struct Corner { public Vector3 p; public uint n, m, w; }
    readonly DaikokuRide[] rides = new DaikokuRide[DaikokuTraffic.Most]; int rideN; DaikokuRoads roads; Mesh fleet; Texture2DArray around; float[] along; Material ride; RenderTexture trafficTex;
    readonly Vector4[] roadA = new Vector4[DaikokuTraffic.Most], roadB = new Vector4[DaikokuTraffic.Most], roadC = new Vector4[DaikokuTraffic.Most], roadD = new Vector4[DaikokuTraffic.Most], rideLight = new Vector4[20], suns = new Vector4[2], paint = new Vector4[4];

    /// <summary>这一刻画面里有哪些普通车。素材没读完或者没有就是 0 台。没露出来的不算，这样没车经过的时候画面就不用重画。</summary>
    int Ride(float hour, double seconds, bool live, in DaikokuState s) { if (roads == null && box.Roads != null) Fleet(box.Roads, box.Fleet); int all = roads == null ? 0 : DaikokuTraffic.Fill(roads, hour, seconds, live, s, rides); rideN = 0; for (int i = 0; i < all; i++) if (Seen(rides[i])) rides[rideN++] = rides[i]; return rideN; }
    /// <summary>车身连同车灯照到的地方有没有落在画面里（宽松地算）。</summary>
    bool Seen(in DaikokuRide r)
    {
        var c = roads.车[r.car]; float back = c.长 / 2 * r.scale + .5f, ahead = back + (r.lamps ? 14 * r.scale : 0), side = c.宽 / 2 * r.scale + 1, top = c.高 * r.scale + .3f; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
        for (int k = 0; k < 8; k++) { float f = (k & 1) > 0 ? ahead : -back, w = (k & 2) > 0 ? side : -side; var q = Cell(new Vector3(r.ox + r.fx * f - r.fy * w, r.oy + r.fy * f + r.fx * w, r.oz + r.fz * f + ((k & 4) > 0 ? top : 0))); x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y); }
        return x1 > 0 && x0 < W && y1 > 0 && y0 < H;
    }
    void Fleet(DaikokuRoads r, byte[] data)
    {
        const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers; int at = r.点数 * 24, end = at + r.边数 * 2;
        fleet = new Mesh { name = "大黑PA 车流", hideFlags = HideFlags.DontSave }; fleet.SetVertexBufferParams(r.点数, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2));
        fleet.SetVertexBufferData(MemoryMarshal.Cast<byte, Corner>(data.AsSpan(0, at)).ToArray(), 0, 0, r.点数, 0, quiet); fleet.SetIndexBufferParams(r.边数, IndexFormat.UInt16); fleet.SetIndexBufferData(MemoryMarshal.Cast<byte, ushort>(data.AsSpan(at, r.边数 * 2)).ToArray(), 0, 0, r.边数, quiet); fleet.subMeshCount = r.车.Length;
        for (int i = 0; i < r.车.Length; i++) { var c = r.车[i]; fleet.SetSubMesh(i, new SubMeshDescriptor(c.边起, c.边数) { baseVertex = c.点起, firstVertex = c.点起, vertexCount = c.点数, bounds = new Bounds(Vector3.zero, Vector3.one * 60) }, quiet); }
        fleet.bounds = new Bounds(Vector3.zero, Vector3.one * 60); fleet.UploadMeshData(true); int n = 3 * r.光数 * 30; var half = MemoryMarshal.Cast<byte, ushort>(data.AsSpan(end)); along = new float[n]; for (int i = 0; i < n; i++) along[i] = Mathf.HalfToFloat(half[i]);
        around = new Texture2DArray(r.天宽, r.天高, 3, TextureFormat.RGBAHalf, true, true) { name = "大黑PA 桥上四周", filterMode = FilterMode.Trilinear, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; int one = r.天宽 * r.天高 * 4; for (int i = 0; i < 3; i++) around.SetPixelData(half.Slice(n + i * one, one).ToArray(), 0, i); around.Apply(true, true);
        ride = new Material(Resources.Shader("DaikokuPA/Traffic")) { hideFlags = HideFlags.DontSave }; trafficTex = RT(W, H, RenderTextureFormat.ARGBHalf, "车流", 16, 4); roads = r;
    }
    /// <summary>画车流。要在 FogA、Depth、PlateA 这些全局属性设好以后调。</summary>
    void Traffic(in DaikokuState s, Sky A, Sky B, float power)
    {
        mix.SetFloat(I.TrafficOn, rideN > 0 ? 1 : 0); mix.SetTexture(I.Traffic, trafficTex ? trafficTex : Texture2D.blackTexture); if (rideN == 0) return; ride.SetTexture(I.Taxi, box.Taxi); float m = s.mix; int la = Array.IndexOf(Skies, s.lightA), lb = Array.IndexOf(Skies, s.lightB);
        bool a = A.lamps[3] == 0, b = B.lamps[3] == 0; suns[0] = new Vector4(A.lamps[0], A.lamps[1], A.lamps[2], a ? b ? 1 - m : 1 : 0); suns[1] = new Vector4(B.lamps[0], B.lamps[1], B.lamps[2], b ? a ? m : 1 : 0); Shader.SetGlobalVectorArray(I.Sun, suns); Shader.SetGlobalVector(I.SkyAt, new Vector4(la, lb, m)); Shader.SetGlobalTexture(I.Sky, around);
        var sun = suns[0].w >= suns[1].w ? suns[0] : suns[1]; var road = new Vector4(sun.x * ua.x + sun.y * ua.y, sun.x * ub.x + sun.y * ub.y, sun.z + lean * sun.y, sun.w > 0 ? 1 : 0); cb.SetGlobalVector(I.RoadSun, road); Vector4 guest = default, guestAt = default;
        for (int i = 0; i < rideN; i++)
        {
            ref var r = ref rides[i]; var c = roads.车[r.car]; Lit(r, .5f, la, lb, m, 0); float up = Mathf.Max(.02f, .282095f * rideLight[0].y + .488603f * rideLight[2].y + .630784f * rideLight[6].y), direct = Mathf.Max(0, rideLight[9].y) * Mathf.Max(0, sun.z) * sun.w;
            roadA[i] = new Vector4(r.ox, r.oy, r.oz, r.scale); roadB[i] = new Vector4(r.fx, r.fy, r.fz, r.lamps && c.灯远 > 0 ? 1.7f * c.灯远 * power * (r.lane == roads.道.Length - 1 ? Mathf.SmoothStep(0, 1, (r.s + c.长 / 2 - 6.8f) / 1.45f) : 1) : 0);   // 最后一条道是从玻璃外面开进来的（DaikokuTraffic.Guest 从车头 6.8 米处起步）：头半秒慢慢亮，不然车还没露头，路面先整片闪一下
            roadC[i] = new Vector4(c.长 / 2, c.宽 / 2, c.高, c.腰); roadD[i] = new Vector4(direct / (up + direct), 0, 0, 0);
            if (r.lane == roads.道.Length - 1) { guest = new Vector4(r.ox, r.oy, r.fx, r.fy); guestAt = new Vector4(c.长 / 2, c.宽 / 2, 1, 0); }   // 剪影人拿这个比前后
        }
        mix.SetVector(I.Guest, guest); mix.SetVector(I.GuestAt, guestAt);
        cb.SetGlobalVectorArray(I.RoadA, roadA); cb.SetGlobalVectorArray(I.RoadB, roadB); cb.SetGlobalVectorArray(I.RoadC, roadC); cb.SetGlobalVectorArray(I.RoadD, roadD); To(trafficTex, new Vector4(0, 0, W, H)); cb.DrawProcedural(Matrix4x4.identity, ride, 0, MeshTopology.Triangles, rideN * 6);
        for (int i = 0; i < rideN; i++)
        {
            ref var r = ref rides[i]; var c = roads.车[r.car]; Lit(r, 1, la, lb, m, 0); Lit(r, 0, la, lb, m, 10); cb.SetGlobalVectorArray(I.RideLight, rideLight); var f = new Vector3(r.fx, r.fy, r.fz); var y = new Vector3(f.y, -f.x, 0).normalized; var z = -Vector3.Cross(f, y); float k = r.scale; bool open = false, inside = k <= .9f;
            var to = Rows(f.x * k, y.x * k, z.x * k, r.ox, f.y * k, y.y * k, z.y * k, r.oy, f.z * k, 0, z.z * k, r.oz); if (k > .9f) for (int j = 0; j < 4; j++) { var w = World(to.MultiplyPoint3x4(new Vector3((j & 1) > 0 ? c.长 / 2 : -c.长 / 2, (j & 2) > 0 ? c.宽 / 2 : -c.宽 / 2, 0))); float gap = w.y - Glass(w.x); open |= gap < 0; inside |= gap > -.1f; } if (!inside) continue;   // open：正穿过玻璃，要切开；四个角都出去了就不画
            paint[0] = Tint(c.漆, r.paint); paint[1] = Tint(c.漆2, r.paint); paint[1].w = c.车厢亮; paint[2] = Tint(c.柜, r.paint); paint[3] = Tint(c.牌, r.paint);
            if (c.箱 != null && c.箱.Length > 0) { int coat = DaikokuTraffic.Paint(c.漆, r.paint / 65536f) / 4; paint[0].w = r.lamps && DaikokuTraffic.Vacant(r.paint) ? 1 : 0; paint[2].w = coat + 1; paint[3].w = c.箱[coat]; }   // 出租车
            cb.SetGlobalVectorArray(I.Paint, paint); cb.SetGlobalMatrix(I.Ride, to); cb.SetGlobalVector(I.RideAt, new Vector4(c.长 / 2, r.lamps ? 1 : 0, r.roll, open ? 1 : 0)); cb.DrawMesh(fleet, Matrix4x4.identity, ride, r.car, 1); if (open) { bool own = string.IsNullOrEmpty(c.剖); Slice(own ? c.名 : c.剖, to, new Vector4(0, 0, W, H), paint[0], own ? paint[1] : null); }
        }
    }
    static Vector4 Tint(float[] table, int seed) { int i = DaikokuTraffic.Paint(table, seed / 65536f); return i < 0 ? new Vector4(.5f, .5f, .5f, 0) : new Vector4(table[i], table[i + 1], table[i + 2], 0); }
    /// <summary>这台车在 t（1 = 车头，0 = 车尾）那一点受到的光，十个系数放进 rideLight 的 to 起。</summary>
    void Lit(in DaikokuRide r, float t, int la, int lb, float m, int to)
    {
        var d = roads.道[r.lane]; float f = Mathf.Clamp((r.s + (t - .5f) * roads.车[r.car].长 * r.scale) / d.光步, 0, d.光数 - 1.001f); int i = (int)f, all = roads.光数 * 30; f -= i;
        for (int k = 0; k < 10; k++) { Vector4 v = default; for (int c = 0; c < 3; c++) { int j = (d.光起 + i) * 30 + k * 3 + c; float x = Mathf.Lerp(along[la * all + j], along[la * all + j + 30], f); if (m > 0) x = Mathf.Lerp(x, Mathf.Lerp(along[lb * all + j], along[lb * all + j + 30], f), m); v[c] = x; } rideLight[to + k] = v; }
    }
    void FleetClose() { if (trafficTex) { trafficTex.Release(); UnityEngine.Object.DestroyImmediate(trafficTex); } UnityEngine.Object.DestroyImmediate(fleet); UnityEngine.Object.DestroyImmediate(around); UnityEngine.Object.DestroyImmediate(ride); }
}
