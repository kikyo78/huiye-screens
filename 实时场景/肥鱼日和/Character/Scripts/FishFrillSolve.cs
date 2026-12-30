using System;
using Unity.Burst;

namespace DaFeiYu
{
    /// <summary>手臂压到肩带上时：肩带（连同水手领靠它的半边）往领子那边让，肩花边贴着袖子立起来、搭在袖子上面。每边 11 站，每站两根骨（带、花）。
    /// 只看当前姿势，不看上一帧。手臂横抬过肩、袖子把整个肩头盖住时让也让不开，慢慢放手；手臂往前伸、挡在肩带前面时也放手（再让就整条躲到手臂后面，肩头光秃秃）。
    /// 坐标：网格绑定姿势的空间，跟着胸骨走，毫米。每站 u 往手臂、v 离开身子、a 顺着肩带。</summary>
    [BurstCompile]
    public static unsafe class FishFrillSolve
    {
        public const int N = 11, Rings = 23, Col = 24, K = Rings * Col, Bones = N * 4, Skins = 8;   // 站数、每边袖子取样点（23 圈，一圈 24 点）、骨头数、要几个矩阵（骨盆、脊柱，左肩、上臂、前臂，右肩、上臂、前臂；都已换到胸骨里）
        public const int Side = 3 + N * 5 + 3 * N * 10 + 3 * K * 4;                                    // FishFrill.bytes 一边几个数，次序见 Run 里的指针
        const float Deg = 57.29578f, Thick = 1.3f, Give = 7, Most = 80, Reach = 2.8f, Slope = .65f, Extra = 8, Let = 9, LetWide = 11, One = 6, OneWide = 6.5f, Fore = 14, ForeWide = 20;
        static float S(float a) { a = a < 0 ? 0 : a > 1 ? 1 : a; return a * a * (3 - 2 * a); }
        static float Abs(float a) => a < 0 ? -a : a; static float Pos(float a) => a > 0 ? a : 0; static float Max(float a, float b) => a > b ? a : b;
        static float Plus(float a, float t) { a /= t; return a > 16 ? a * t : a < -16 ? 0 : t * MathF.Log(1 + MathF.Exp(a)); }   // 圆角的 max(0,a)
        static void Even(float* x, float d)                                                            // 顺着肩带抹匀：两边的邻居最多差 d，再 1:2:1；两头当 0
        {
            float* y = stackalloc float[N + 2]; y[0] = y[N + 1] = 0; for (int i = 0; i < N; i++) y[i + 1] = Max(x[i], Max(i > 0 ? x[i - 1] : 0, i < N - 1 ? x[i + 1] : 0) - d);
            for (int i = 0; i < N; i++) x[i] = (y[i] + 2 * y[i + 1] + y[i + 2]) * .25f;
        }
        static void Quat(float* o, float* c, float* x, float* y)                                       // 位置 + 三根轴 (x, y, x×y) → 位置、四元数
        {
            float zx = x[1] * y[2] - x[2] * y[1], zy = x[2] * y[0] - x[0] * y[2], zz = x[0] * y[1] - x[1] * y[0]; o[0] = c[0]; o[1] = c[1]; o[2] = c[2]; float* q = o + 3; float tr = x[0] + y[1] + zz, r;
            if (tr > 0) { r = MathF.Sqrt(tr + 1) * 2; q[3] = r / 4; q[0] = (y[2] - zy) / r; q[1] = (zx - x[2]) / r; q[2] = (x[1] - y[0]) / r; }
            else if (x[0] > y[1] && x[0] > zz) { r = MathF.Sqrt(1 + x[0] - y[1] - zz) * 2; q[3] = (y[2] - zy) / r; q[0] = r / 4; q[1] = (y[0] + x[1]) / r; q[2] = (zx + x[2]) / r; }
            else if (y[1] > zz) { r = MathF.Sqrt(1 + y[1] - x[0] - zz) * 2; q[3] = (zx - x[2]) / r; q[0] = (y[0] + x[1]) / r; q[1] = r / 4; q[2] = (zy + y[2]) / r; }
            else { r = MathF.Sqrt(1 + zz - x[0] - y[1]) * 2; q[3] = (x[1] - y[0]) / r; q[0] = (zx + x[2]) / r; q[1] = (zy + y[2]) / r; q[2] = r / 4; }
        }
        /// <summary>data：FishFrill.bytes；m：Skins 个 3×4 矩阵（行优先，绑定姿势 → 现在）；o：Bones × (位置 3, 四元数 4)，次序 左带 左花 右带 右花。</summary>
        [BurstCompile]
        public static void Run(float* data, float* m, float* o)
        {
            float* q = stackalloc float[K * 3], A = stackalloc float[K], P = stackalloc float[Col], R = stackalloc float[Col], U = stackalloc float[Col], V = stackalloc float[Col], c = stackalloc float[N * 3], t = stackalloc float[N * 3], l = stackalloc float[N * 3], n = stackalloc float[N * 3], x = stackalloc float[N], y = stackalloc float[N + 2], f = stackalloc float[N], keep = stackalloc float[N], one = stackalloc float[12], ring = stackalloc float[Rings * 4], cap = stackalloc float[Rings];
            for (int i = 0; i < 12; i++) one[i] = i % 5 == 0 ? 1 : 0;                                  // 胸骨自己
            for (int side = 0; side < 2; side++)
            {
                float* d = data + side * Side, arc = d + 1, at = d + 3, half = at + N, droop = half + N, m0 = droop + N, f0 = m0 + N, body = f0 + N, skin = body + 3 * N * 10; float sg = d[0];
                for (int i = 0; i < K * 3; i++) q[i] = 0;
                for (int b = 0; b < 3; b++)
                {
                    float* M = m + (2 + side * 3 + b) * 12, w = skin + b * K * 4, px = w + K, py = px + K, pz = py + K;
                    for (int r = 0; r < 3; r++) { float a0 = M[r * 4], a1 = M[r * 4 + 1], a2 = M[r * 4 + 2], a3 = M[r * 4 + 3]; float* e = q + r * K; for (int k = 0; k < K; k++) e[k] += a0 * px[k] + a1 * py[k] + a2 * pz[k] + a3 * w[k]; }
                }
                for (int j = 0; j < Rings; j++)                                                        // 每圈的圈心、半径：够不着的整圈跳过
                {
                    float* p = q + j * Col; float a = 0, b = 0, e = 0, r2 = 0; for (int k = 0; k < Col; k++) { a += p[k]; b += p[K + k]; e += p[2 * K + k]; }
                    a /= Col; b /= Col; e /= Col; for (int k = 0; k < Col; k++) { float x0 = p[k] - a, y0 = p[K + k] - b, z0 = p[2 * K + k] - e; r2 = Max(r2, x0 * x0 + y0 * y0 + z0 * z0); }
                    ring[j] = a; ring[Rings + j] = b; ring[Rings * 2 + j] = e; ring[Rings * 3 + j] = MathF.Sqrt(r2);
                }
                for (int i = 0; i < N; i++)                                                            // 不让的时候每站在哪、朝哪；袖子压过来要让几毫米
                {
                    float* C = c + i * 3, T = t + i * 3, L = l + i * 3, H = n + i * 3; for (int r = 0; r < 3; r++) C[r] = T[r] = L[r] = 0;
                    for (int b = 0; b < 3; b++)
                    {
                        float* M = b < 2 ? m + b * 12 : one, p = body + (b * N + i) * 10;
                        for (int r = 0; r < 3; r++) { float* e = M + r * 4; C[r] += e[0] * p[1] + e[1] * p[2] + e[2] * p[3] + e[3] * p[0]; T[r] += e[0] * p[4] + e[1] * p[5] + e[2] * p[6]; L[r] += e[0] * p[7] + e[1] * p[8] + e[2] * p[9]; }
                    }
                    Unit(T); float z = L[0] * T[0] + L[1] * T[1] + L[2] * T[2]; for (int r = 0; r < 3; r++) L[r] -= T[r] * z; Unit(L); Cross(H, T, L, sg);
                    float top = -60, sum = 0, h = half[i] + Thick;
                    Look(ring, Rings, Rings, C, T, L, H, P, U, V); int first = 0;                       // 每圈最多能要多少；从最多的那圈算起，差得远的整圈跳过
                    for (int j = 0; j < Rings; j++) { float r = ring[Rings * 3 + j], a = Pos(Abs(P[j]) - r - 2), lo = Pos(.2f - V[j] - r), hi = Pos(V[j] - r - 3.2f); cap[j] = h - U[j] + r - .8f * a * a - 6 * lo * lo - .6f * hi * hi; }
                    for (int j = 1; j < Rings; j++) if (cap[j] > cap[first]) first = j;
                    for (int s1 = -1; s1 < Rings; s1++)
                    {
                        int j = s1 < 0 ? first : s1, o0 = j * Col; if (s1 == first) continue; if (cap[j] < top - 3) { cap[j] = -1e9f; continue; } Look(q + o0, K, Col, C, T, L, H, P, U, V); float* w = A + o0;
                        for (int k = 0; k < Col; k++) { float far = Pos(Abs(P[k]) - 2), lo = Pos(.2f - V[k]), hi = Pos(V[k] - 3.2f); w[k] = h - U[k] - .8f * far * far - 6 * lo * lo - .6f * hi * hi; }
                        float best = -60; for (int k = 0; k < Col; k++) best = Max(best, w[k]); cap[j] = best; top = Max(top, best);
                    }
                    for (int j = 0; j < Rings; j++) if (cap[j] > top - 3) for (int k = j * Col, e = k + Col; k < e; k++) if (A[k] > top - 3) sum += MathF.Exp((A[k] - top) * 5);
                    x[i] = sum > 0 ? top + .2f * MathF.Log(sum) : top;
                }
                float big = Max(x[4], Max(x[5], x[6])), all = 0; for (int i = 4; i < 7; i++) all += MathF.Exp((x[i] - big) * 2); all = 1 - S((big + .5f * MathF.Log(all) - Let) / LetWide);
                all *= 1 - S((-ring[Rings + 12] + ring[12] * (side == 0 ? .25f : -.25f) - Fore) / ForeWide);   // 上臂中段往前伸了几毫米，减去往外张开的四分之一
                for (int i = 0; i < N; i++) f[i] = 1 - S((x[i] - One) / OneWide);                      // 要让的比能让的多：那一站放手；顺着肩带抹匀，最多比旁边多留 .35，再 1:2:1
                for (int i = 0; i < N; i++) y[i + 1] = MathF.Min(f[i], MathF.Min(f[i > 0 ? i - 1 : i], f[i < N - 1 ? i + 1 : i]) + .35f);
                y[0] = y[1]; y[N + 1] = y[N]; for (int i = 0; i < N; i++) { keep[i] = all * (y[i] + 2 * y[i + 1] + y[i + 2]) * .25f; x[i] = Pos(Plus(x[i], .3f) - Plus(x[i] - Give, .3f) - m0[i]); }
                Even(x, 1.5f);
                for (int i = 0; i < N; i++) { float end = MathF.Min(at[i] - arc[0], arc[1] - at[i]) * Slope; x[i] = (x[i] - Plus(x[i] - end, .3f) + Plus(-end, .3f)) * keep[i]; y[i + 1] = x[i]; }
                y[0] = y[N + 1] = 0;
                for (int i = 0; i < N; i++)                                                            // 让开；再看花边要立几度
                {
                    float* C = c + i * 3, T = t + i * 3, L = l + i * 3, H = n + i * 3; float dy = y[i] - y[i + 2], ds = (i < N - 1 ? at[i + 1] : arc[1]) - (i > 0 ? at[i - 1] : arc[0]), r1 = 1 / MathF.Sqrt(dy * dy + ds * ds), co = ds * r1, si = dy * r1, s = x[i], mid = (i - 5) / 2.6f, lift = (.02f + .055f * Pos(1 - mid * mid)) * s * s;   // 肩头那几站多抬一点，不然立领从肩带里戳出来
                    for (int r = 0; r < 3; r++) { C[r] += lift * H[r] - s * L[r]; float a = T[r], b = L[r]; T[r] = a * co + b * si; L[r] = b * co - a * si; }
                    float top = -1e9f, sum = 0, h = half[i] - .2f; int got = 0;
                    Look(ring, Rings, Rings, C, T, L, H, P, U, V); for (int j = 0; j < Rings; j++) { float u = U[j] - h, v = V[j], r = ring[Rings * 3 + j], a = Abs(P[j]) - r; cap[j] = Max(a - 5, MathF.Sqrt(u * u + v * v) - r - 5.2f); }
                    for (int j = 0; j < Rings; j++)
                    {
                        if (cap[j] > 0) continue; Look(q + j * Col, K, Col, C, T, L, H, P, U, V);
                        for (int k = 0; k < Col; k++) { float far = Pos(Abs(P[k]) - 2), u = U[k] - h, v = V[k], rho = MathF.Sqrt(u * u + v * v), over = Pos(rho - Reach); P[k] = 40 * far * far + 60 * over * over; U[k] = Max(u, -.3f * Pos(v)) + .3f; R[k] = .4f / Max(rho, .6f); }
                        for (int k = 0; k < Col; k++) if (P[k] < 330) { float v = (MathF.Atan2(V[k], U[k]) + MathF.Asin(R[k])) * Deg - droop[i] - P[k]; A[got++] = v; top = Max(top, v); }
                    }
                    for (int k = 0; k < got; k++) if (A[k] > top - 60) sum += MathF.Exp((A[k] - top) * .25f); f[i] = got == 0 ? 0 : Pos(Plus(top += 4 * MathF.Log(sum), 5) - Plus(top - Most, 5) - f0[i]);
                }
                Even(f, 25);
                for (int i = 0; i < N; i++)
                {
                    float* C = c + i * 3, T = t + i * 3, L = l + i * 3, H = n + i * 3; float* a = o + (side * 2 * N + i) * 7; Quat(a, C, T, L);
                    float g = (f[i] + Extra * f[i] / (f[i] + Extra)) * keep[i] / Deg, co = MathF.Cos(g), si = MathF.Sin(g), h = half[i] - .2f; for (int r = 0; r < 3; r++) { C[r] += L[r] * h; L[r] = L[r] * co + H[r] * si; }
                    Quat(a + N * 7, C, T, L);
                }
            }
        }
        static void Unit(float* a) { float r = 1 / MathF.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]); a[0] *= r; a[1] *= r; a[2] *= r; }
        static void Cross(float* o, float* a, float* b, float s) { o[0] = (a[1] * b[2] - a[2] * b[1]) * s; o[1] = (a[2] * b[0] - a[0] * b[2]) * s; o[2] = (a[0] * b[1] - a[1] * b[0]) * s; }
        static void Look(float* q, int step, int count, float* c, float* t, float* l, float* n, float* A, float* U, float* V)   // 一圈取样点（或者各圈的圈心）在这一站里的 a、u、v
        {
            float cx = c[0], cy = c[1], cz = c[2], t0 = t[0], t1 = t[1], t2 = t[2], l0 = l[0], l1 = l[1], l2 = l[2], n0 = n[0], n1 = n[1], n2 = n[2]; float* Y = q + step, Z = Y + step;
            for (int k = 0; k < count; k++) { float x = q[k] - cx, y = Y[k] - cy, z = Z[k] - cz; A[k] = x * t0 + y * t1 + z * t2; U[k] = x * l0 + y * l1 + z * l2; V[k] = x * n0 + y * n1 + z * n2; }
        }
    }
}
