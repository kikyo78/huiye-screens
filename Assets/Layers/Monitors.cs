using UnityEngine;

/// <summary>The three computers on the table: CPU load as a curve, a listing, graphics card load as bars. Redrawn only a few times a second.</summary>
public class Monitors
{
    const int W = 84, H = 64; readonly Texture2D t = new(W * 3, H, TextureFormat.RGBA32, false, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; readonly Color32[] px = new Color32[W * 3 * H]; readonly float[] cpu = new float[66], gpu = new float[14]; float next;
    public Texture Picture => t;
    static readonly Color32 Green = new(98, 255, 170, 255), Amber = new(255, 190, 92, 255), Blue = new(140, 235, 255, 255), Off = new(6, 12, 10, 255);
    void Dot(int m, int x, int y, Color32 c) { if (x >= 0 && x < W && y >= 0 && y < H) px[y * W * 3 + m * W + x] = c; }
    public void Update(float s)
    {
        if (s < next && next - s < 1) return; next = s + .25f; for (int i = 0; i < px.Length; i++) px[i] = Off;
        float c = Readings.Get("CPULOAD"), g = Readings.Get("GPULOAD"); c = float.IsNaN(c) ? 30 + 20 * Mathf.Sin(s) : c; g = float.IsNaN(g) ? 40 + 25 * Mathf.Sin(s * .7f) : g;
        System.Array.Copy(cpu, 1, cpu, 0, cpu.Length - 1); cpu[^1] = c; System.Array.Copy(gpu, 1, gpu, 0, gpu.Length - 1); gpu[^1] = g;
        int step = (int)(s * 4); for (int r = 0; r < 9; r++) { int line = step / 14 + r, n = 5 + (line * 37 + 11) % 15, ind = line * 7 % 3 * 3; if (r == 8) n = Mathf.Min(n, step % 14 + 1); for (int k = 0; k < n; k++) for (int q = 0; q < 6; q++) if ((line * 73 + k * 31 + q * 17) % 5 > 1) Dot(0, 8 + ind + k * 3 + q % 2, 55 - r * 6 - q / 2, Green); }
        for (int i = 0; i < cpu.Length; i++) { int y = 8 + (int)(cpu[i] * .46f), y1 = i > 0 ? 8 + (int)(cpu[i - 1] * .46f) : y; for (int k = Mathf.Min(y, y1); k <= Mathf.Max(y, y1) + 1; k++) Dot(1, 9 + i, k, Amber); }
        for (int i = 0; i < gpu.Length; i++) for (int y = 0; y < 3 + gpu[i] * .44f; y++) if (y % 3 < 2) for (int k = 0; k < 4; k++) Dot(2, 8 + i * 5 + k, 8 + y, Blue);
        t.SetPixels32(px); t.Apply(false);
    }
    public void Close() => Object.DestroyImmediate(t);
}
