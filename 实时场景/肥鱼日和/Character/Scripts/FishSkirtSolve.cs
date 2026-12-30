using System;
using Unity.Burst;

namespace DaFeiYu
{
    /// <summary>裙子一圈 16 条、每条 3 节，每条只在过骨盆轴的竖切面里转。每帧从站姿那条弧线重新算：加上弹簧的摆动 → 被腿（两串共 32 个球）顶到上面去 → 左右几条互相拉平 →
    /// 压在地面上，身子压着坐垫时压在坐垫上（坐着不够长的放长一点，摊平的压扁；侧躺压在身下的往里收）→ 书桌上便签本、铅笔、桌腿、便签纸挡着的，贴着它们垂下去 → 手、袖口、胸前蝴蝶结（15 个球）从镜头看被布挡着的，布往里收到它们后面，最多贴着腿 → 缓动。
    /// 看上一帧的只有两道缓动（手压出来的量 Red、Cut，和最后的角度，后者先垫一道 U）；直接就位、换房间、跳时间把 ease、ease2、up、down 给 1。
    /// 全用毫米和度；骨盆站姿坐标：x 她的左、y 背后、z 上，原点在脚下，骨盆高 Waist。</summary>
    [BurstCompile]
    public static unsafe class FishSkirtSolve
    {
        public const int N = 16, B = 32, Out = 15, Walls = 4, Head = N * 14 + B * 3 + 12 + Out * 4 + 5 + Walls * 7; const int M = 32;
        public const float Waist = 43.119f, AY = -5.3f; const float Deg = 57.29578f, Hang1 = -.5f, Hang2 = -.35f, Margin = .7f, Drop = 60, Sag = 5, Long = .4f, Ahead = 15, Soft = 4, Tear = 25, Toe = 5;
        const float Body = 7, Fold = 20, Foot = 2, Near = 6, Near1 = 10, Gap = 1.2f, Keep = .85f, Short = 5, Bend = .7f, In = 4;   // 第一节最多比站着往里收几度（再往里胸衣下角就穿出来了），蝴蝶结在前面时下两节最多比竖直往里折几度；第二节碰到脚时脚当粗几毫米，够得着的余量；手离布几毫米、贴地的最多压短到几成、第一节最短几毫米、蝴蝶结在布里面几毫米以内也推
        const float Shut = .3f, Sink = 6, Puff = 1;                                                    // 侧倒时垫面往外撑平几成；往里收的最多沉到垫面下几毫米；挡板往里收时腿外面灯笼裤算几毫米
        public struct State
        {
            public fixed float J[N * 8], L[N * 3], T0[N * 3], Q[B], Qt[B], To[B], Fw[12], G[Out * 4]; public float mx, my, mw, mh, sy; public fixed float W[Walls * 7];   // FishSkirt.bytes 的开头照这个次序：站姿关节 (r,z)、每节长、每节角、腿球半径、腿的真粗细（球心要从骨头往腿后面挪几毫米：大腿前面薄；左大腿、左小腿、右大腿、右小腿朝前是骨头自己的哪边）、外面的球（骨头局部坐标、半径）、坐垫高度图的位置和大小、烘图时坐垫的高度缩放、不动的挡板（便签本、铅笔、桌子右腿左腿：中心、一条边的方向、两边半宽、高）
            public fixed float D[9], H[3], C[B * 3], O[Out * 3], dyn[N * 3], Note[8], Fr[12];          // 这一帧：骨盆转动（行优先，站姿→房间）、骨盆位置、腿的 32 个球心、手和领结的 15 个球心、弹簧往外摆几度、便签纸（也是一块挡板，最后一个数是算几成，0 = 没有）、大腿小腿现在朝前的方向（Fw 转到骨盆坐标）
            public float ease, ease2, up, down, press;                                                // 缓动走多少（1 = 直接到位）：角度、它前面垫的那道、手压进去、手松开；坐垫现在的高度是烘图时的几倍（0 = 厨房，平地）
            public fixed float Th[N * 3], St[N * 3], Sq[N * 3], P[N * 8], Red[N * 3], Cut[N], U[N * 9];   // 结果：角度、伸长、压扁、关节 (r,z)；手压出来的：往里转几度、第一节短几毫米；垫的那道缓动
        }
        static float Clip(float a, float b, float c) => a > b ? a < c ? a : c : b;   // 坏数当 b，查表不会越界
        static float S(float a) { a = Clip(a, 0, 1); return a * a * (3 - 2 * a); }
        static float Plus(float a, float t) { a /= t; return a > 16 ? a * t : a < -16 ? 0 : t * MathF.Log(1 + MathF.Exp(a)); }   // 圆角的 max(0,a)
        static float Max2(float a, float b, float t) => a > b ? a + Plus(b - a, t) : b + Plus(a - b, t);
        static float Max3(float* a, int j) => MathF.Max(a[(2 * j + M - 1) % M], MathF.Max(a[2 * j], a[2 * j + 1]));   // 第 j 条和它左右半格的三条射线
        static float Mid(float* a, int m) => (a[m / 2] + a[(m / 2 + m % 2) % N]) * .5f;                               // 第 m 条射线在哪两条中间
        static float Sin(float a) => MathF.Sin(a / Deg); static float Cos(float a) => MathF.Cos(a / Deg); static float Atan(float y, float x) => MathF.Atan2(y, x) * Deg; static float Asin(float a) => MathF.Asin(MathF.Min(a, 1)) * Deg;
        static float Floor(State* s, float* map, float hold, float shut, float toe, float wx, float wy)   // 这里的地面多高：厨房 = 脚尖抬多少；书桌 = 坐垫托着的那几成
        {
            if (s->press == 0) return toe; if (hold == 0) return 0; int w = (int)s->mw; float cx = s->mw / 2, cy = s->mh / 2, g = Clip(cx + (wx - s->mx - cx) * shut, 0, w - 1.001f), h = Clip(cy + (wy - s->my - cy) * shut, 0, s->mh - 1.001f); int i = (int)g, o = (int)h * w + i; g -= i; h -= (int)h;
            return ((map[o] * (1 - g) + map[o + 1] * g) * (1 - h) + (map[o + w] * (1 - g) + map[o + w + 1] * g) * h) * hold;
        }
        /// <summary>站在离板中心 at 毫米、板半宽 half：长 l 的一节往那边转到几度，末端刚好碰到板的这一面。c、b：朝这一面去多少（水平、竖直）；擦着边的至少按 .6 算，真平行就碰不到。off 记下还有多远就过了板的另一面。</summary>
        static float Side(float at, float half, float c, float b, float l, ref float off)
        {
            float t = S(MathF.Abs(c) / .3f), g = c < 0 ? t : -t, e = MathF.Abs(at) * (1 - t); at *= g; b *= g; c = MathF.Max(MathF.Abs(c), MathF.Max(.6f * t, 1e-3f)); off = MathF.Min(off, half + at - e); return Atan(-c, -b) + MathF.Acos(Clip((half - at - e) / l / MathF.Sqrt(c * c + b * b), -1, 1)) * Deg;
        }
        /// <summary>返回 0 = 这一帧有坏数（NaN、无穷），什么都没改，还是上一帧的结果。</summary>
        [BurstCompile]
        public static int Run(State* s, float* map)
        {
            float* rA = stackalloc float[M * B], rB = stackalloc float[M * B], rZ = stackalloc float[M * B], rQ = stackalloc float[M * B], rW = stackalloc float[M * B], tA = stackalloc float[M * B], tB = stackalloc float[M * B], tZ = stackalloc float[M * B]; int* rK = stackalloc int[M * B], n = stackalloc int[M];
            float* oA = stackalloc float[M * Out], oB = stackalloc float[M * Out], oW = stackalloc float[M * Out], oH = stackalloc float[M * Out], oG = stackalloc float[M * Out], hot = stackalloc float[Out], ux = stackalloc float[M], uy = stackalloc float[M], vr = stackalloc float[M], vt = stackalloc float[M], eb = stackalloc float[M], fo = stackalloc float[N], ow = stackalloc float[N], lost = stackalloc float[N]; int* no = stackalloc int[M], oK = stackalloc int[M * Out];
            float* P = stackalloc float[N * 8], Th = stackalloc float[N * 3], St = stackalloc float[N * 3], Sq = stackalloc float[N * 3], Red = stackalloc float[N * 3], Cut = stackalloc float[N], v = stackalloc float[B], wt = stackalloc float[B], ex = stackalloc float[M], leg = stackalloc float[M], up = stackalloc float[M], pr = stackalloc float[M], pz = stackalloc float[M]; bool* need = stackalloc bool[M];
            float* wx = stackalloc float[N], wy = stackalloc float[N], wz = stackalloc float[N], bx = stackalloc float[N], by = stackalloc float[N], face = stackalloc float[N], shin = stackalloc float[M]; bool* got = stackalloc bool[M];
            float* free = stackalloc float[N], x = stackalloc float[N], y = stackalloc float[N], z = stackalloc float[N], prev = stackalloc float[N], nr = stackalloc float[N], ln = stackalloc float[N], sn = stackalloc float[N], cs = stackalloc float[N], dn = stackalloc float[N], toe = stackalloc float[N], lo = stackalloc float[N], hf = stackalloc float[N], red = stackalloc float[N], bot = stackalloc float[N * 2]; float* D = s->D, H = s->H, C = s->C;
            float bad = 0; for (int i = 0; i < 9 + 3 + B * 3 + Out * 3 + N * 3 + 8 + 12; i++) bad += D[i] * 0; if (!(bad == 0)) return 0;
            bool desk = s->press > 0; float nz = D[8], lay = Clip(1 - nz, 0, 1), over = 24 * S((lay - .03f) / .05f), sit = 0, shut = 1 - Shut * lay, hold = s->press; if (desk) hold *= S((22 + 5 * lay - H[2] + Floor(s, map, hold, shut, 0, H[0], H[1])) / 8);   // 骨盆离坐垫面近（坐着 7、侧躺 16 毫米；蹲在旁边 23、站着 40）才用坐垫托裙子
            float ex0 = desk ? -.454f : 0, ey0 = desk ? -.828f : -1, ez0 = desk ? .33f : 0, vx = D[0] * ex0 + D[3] * ey0 + D[6] * ez0, vy = D[1] * ex0 + D[4] * ey0 + D[7] * ez0, vz = D[2] * ex0 + D[5] * ey0 + D[8] * ez0;   // 从她看镜头在哪边（房间里是定的），转到骨盆坐标
            for (int j = 0; j < N; j++) { float a = j * 2 * MathF.PI / N; sn[j] = MathF.Sin(a); cs[j] = -MathF.Cos(a); nr[j] = D[6] * sn[j] + D[7] * cs[j]; bx[j] = D[0] * sn[j] + D[1] * cs[j]; by[j] = D[3] * sn[j] + D[4] * cs[j]; prev[j] = lost[j] = 0; face[j] = 1; P[j * 8] = s->J[j * 8]; P[j * 8 + 1] = s->J[j * 8 + 1]; dn[j] = Clip(Atan(-nr[j], MathF.Max(nz, .1f)), -20, 60); toe[j] = 0; }
            if (s->press == 0) for (int f = 12; f < B; f += 16)                                        // 厨房坐着、两只脚都伸在骨盆前面：脚正前方那几条抬高一点露出鞋尖，脚自己离地时再多抬一点；两侧和后面照样贴地
            {
                float on = S((-MathF.Max(C[12 * 3 + 1], C[28 * 3 + 1]) - 18) / 12), lift = Toe + .6f * Clip(H[2] + C[f * 3] * D[6] + C[f * 3 + 1] * D[7] + (C[f * 3 + 2] - Waist) * D[8] - 9, 0, 6), dx = C[f * 3 + 9], dy = C[f * 3 + 10] - AY;
                for (int j = 0; j < N; j++) if (dx * sn[j] + dy * cs[j] > 0) toe[j] = MathF.Max(toe[j], on * lift * S((16 - MathF.Abs(dy * sn[j] - dx * cs[j])) / 8));
            }
            for (int m = 0; m < M; m++)                                                                // 32 条射线各自碰得到哪些球
            {
                float a = m * 2 * MathF.PI / M, sx = ux[m] = MathF.Sin(a), sy = uy[m] = -MathF.Cos(a); n[m] = no[m] = 0; vr[m] = vx * sx + vy * sy; vt[m] = vy * sx - vx * sy;
                for (int k = 0; k < B; k++) { float cx = C[k * 3], cy = C[k * 3 + 1] - AY, q = s->Q[k] + Margin, b = MathF.Abs(cy * sx - cx * sy), to = s->To[k], ta = cx, tb = cy, tz = C[k * 3 + 2]; if (to > 0) { float* f = s->Fr + (k / 16 * 2 + (k % 16 < 7 ? 0 : 1)) * 3; ta -= f[0] * to; tb -= f[1] * to; tz -= f[2] * to; }
                    float t = MathF.Abs(tb * sx - ta * sy); if (b >= 1.3f * q && t >= 1.3f * (s->Qt[k] + .7f + Foot)) continue; int o = m * B + n[m]++; rK[o] = k; rA[o] = cx * sx + cy * sy; tA[o] = ta * sx + tb * sy; tB[o] = t; tZ[o] = tz; rZ[o] = C[k * 3 + 2]; rW[o] = S((1.3f * q - b) / (.45f * q)); b = MathF.Min(b, .85f * q); rQ[o] = MathF.Sqrt(q * q - b * b); }
                for (int k = 0; k < Out; k++) { float cx = s->O[k * 3], cy = s->O[k * 3 + 1] - AY, q = s->G[k * 4 + 3] + Gap, b = cy * sx - cx * sy, w = S((1.05f * q - MathF.Abs(b)) / (.4f * q)); if (w <= 0) continue; int o = m * Out + no[m]++; oK[o] = k; oA[o] = cx * sx + cy * sy; oB[o] = b; oW[o] = w; }
            }
            for (int k = 0; k < 3; k++)
            {
                float hang = k == 0 ? 0 : k == 1 ? Hang1 : Hang2, lm = 0, cap = k == 0 ? 98 : 112, thick = k == 0 ? 1 : k == 1 ? 1.6f : .9f, pad = thick + 1.5f * k * MathF.Min(hold, 1);
                for (int j = 0; j < N; j++) { int o = j * 3 + k; lm = MathF.Max(lm, s->L[o]); free[j] = s->T0[o] + hang * MathF.Min(prev[j], 60) - lay * (s->T0[o] - 10) - 12 * nr[j] + s->dyn[o]; if (k == 0) { float b = s->T0[o] - Body; free[j] = b + Plus(free[j] - b, 1.5f); } }   // 第一节贴着上衣下摆
                float far = lm + (k < 2 ? Ahead : 9), near = lm + (k == 1 ? Near1 : Near); bool hit = false;
                for (int m = 0; m < M; m++)                                                            // 被腿抬起多少度
                {
                    int a = m / 2, b = (a + m % 2) % N, c = 0; float fr = Mid(free, m), top = -60, sum = 0; pr[m] = (P[a * 8 + k * 2] + P[b * 8 + k * 2]) * .5f; pz[m] = (P[a * 8 + k * 2 + 1] + P[b * 8 + k * 2 + 1]) * .5f;
                    for (int o = m * B, e = o + n[m]; o < e; o++)
                    {
                        if (rW[o] <= 0) continue; float da = rA[o] - pr[m], dz = pz[m] - rZ[o], rho = rQ[o], w = S((da + rho) / 4); if (w <= 0) continue; float d = MathF.Sqrt(da * da + dz * dz + 1e-9f); w *= S((far - d + rho) / 7); if (w <= 0) continue;
                        float g = (cap - Plus(cap - Atan(da, dz) - Asin(rho / d), 3) - fr) * (w *= rW[o]); wt[c] = w; v[c++] = g; top = MathF.Max(top, g);
                    }
                    for (int i = 0; i < c; i++) sum += wt[i] * MathF.Exp((v[i] - top) / 2); ex[m] = c == 0 ? 0 : Plus(top + 2 * MathF.Log(sum), Soft);
                }
                for (int j = 0; j < N; j++) { float a = Max3(ex, j); z[j] = a + 1.5f * MathF.Log(MathF.Exp((ex[(2 * j + M - 1) % M] - a) / 1.5f) + MathF.Exp((ex[2 * j] - a) / 1.5f) + MathF.Exp((ex[2 * j + 1] - a) / 1.5f)); }
                for (int j = 0; j < N; j++) { float a = z[(j + N - 1) % N], b = z[(j + 1) % N]; x[j] = free[j] + Max2(Max2(z[j], Max2(a, b, 1.5f) - Drop, 1.5f), -Max2(-a, -b, 1) - Sag, 1.5f); }   // 左右拉平
                if (k == 1) { float top = -1e9f, sum = 0; for (int j = 0; j < N; j++) top = MathF.Max(top, prev[j]); for (int j = 0; j < N; j++) sum += MathF.Exp((prev[j] - top) / 4); sit = S((top + 4 * MathF.Log(sum) - 15) / 30); }
                for (int j = 0; j < N; j++)                                                            // 压在地面、坐垫上
                {
                    int o = j * 3 + k, p = j * 8 + k * 2; float r = P[p], h = P[p + 1] - Waist, l = s->L[o], st = 1; wx[j] = D[1] * AY + D[2] * h + H[0] + r * bx[j]; wy[j] = D[4] * AY + D[5] * h + H[1] + r * by[j]; wz[j] = D[7] * AY + D[8] * h + H[2] + r * nr[j];
                    hf[j] = wz[j] - Floor(s, map, hold, shut, toe[j], wx[j], wy[j]);
                    if (k > 0) { float u = l * Cos(x[j]) + (k == 1 ? s->L[j * 3 + 2] * Cos(s->T0[j * 3 + 2]) : 0), m = (hf[j] - .8f) / MathF.Max(u, 4) - 1; st = 1 + sit * (Plus(m, .03f) - Plus(m - Long, .03f)); }
                    l *= st; if (k > 0) l += lost[j] * (k == 1 ? .6f : .4f); ln[j] = l; Sq[o] = x[j];     // 第一节短掉的补给下面两节，裙摆不跟着变短
                    float amp = MathF.Sqrt(nr[j] * nr[j] + nz * nz), al = Atan(nr[j], -nz); if (al < 0) al += 360;
                    for (int it = 0; it < 2; it++)
                    {
                        float a = x[j], to = a, si = Sin(a), co = -Cos(a), half = 0;
                        for (int i = desk ? 1 : 2; i < 3; i++)                                         // 坐垫是鼓的：这一节的中间和末端都不许低于它
                        {
                            float u = l * i / 2; half = MathF.Acos(Clip((Floor(s, map, hold, shut, toe[j], wx[j] + u * (si * bx[j] + co * D[2]), wy[j] + u * (si * by[j] + co * D[5])) + pad - wz[j]) / u / amp, -1, .15f)) * Deg; to = MathF.Max(to, a + Plus(al - half - a, 4));
                        }
                        if (it == 0) face[j] = MathF.Min(face[j], S((140 + over - 250 * lay * lay - al + half) / 24));   // 往外要翻过头的（侧躺压在身下的）朝里收；上一节收了，下面的跟着收
                        x[j] = MathF.Min(to * face[j] + (1 - face[j]) * (a - MathF.Min(Plus(a - (al - 360 + half), 1.5f), Plus(a - 10, 3))), 112 + over);
                    }
                }
                for (int j = 0; j < N; j++) z[j] = x[j] - free[j];
                for (int m = 0; m < M; m++) got[m] = false;
                for (int j = 0; j < N; j++)
                {
                    int o = j * 3 + k; float a = x[j] + Plus(Max2(z[(j + N - 1) % N], z[(j + 1) % N], 1.5f) - Tear - z[j], 1.5f); Sq[o] = 1 - .8f * S((a - Sq[o]) / 25);
                    if (desk)                                                                          // 便签本、铅笔、桌腿、便签纸：照站着的样子垂下去、裙边会低过板顶的，朝着它去的几条不许越过去，最多收到贴着腿；多出来的布压短
                    {
                        float l = ln[j], m = 1 + .5f * k + (k > 0 && (j + 2) % N < 5 && j != 0 ? 4 : 0), low = 0, on = 0; for (int q = k + 1; q < 3; q++) low += s->L[j * 3 + q] * Cos(s->T0[j * 3 + q]);   // m：花边多厚，前面两侧挂着蝴蝶结的几条再厚 4
                        for (int i = 0; i <= Walls; i++)
                        {
                            float* w = i < Walls ? s->W + i * 7 : s->Note; float win = i < Walls ? 1 : w[7]; if (win <= 0) continue; float X = w[2], Y = w[3], eu = bx[j] * X + by[j] * Y, ev = by[j] * X - bx[j] * Y, len = MathF.Sqrt(eu * eu + ev * ev) + 1e-6f, dx = wx[j] - w[0], dy = wy[j] - w[1], off = 1e9f, end = wz[j] + l * (Sin(a) * nr[j] - Cos(a) * nz) - low; if (end >= w[6]) continue;
                            float lim = MathF.Max(MathF.Max(Side(dx * X + dy * Y, w[4] + m + 8 * MathF.Abs(ev) / len, eu, D[2] * X + D[5] * Y, l, ref off), Side(dy * X - dx * Y, w[5] + m + 8 * MathF.Abs(eu) / len, ev, D[5] * X - D[2] * Y, l, ref off)), -90), leg0 = -10; lim += 90 * S((lim - 60) / 30); if (off <= 0 || a < lim - 32) continue;   // 顺着这一面走的，板算宽一些（管着两条中间的布）
                            for (int q = -1; q < 2; q++)                                               // 贴着腿和灯笼裤最多能收到哪
                            {
                                int e = (2 * j + M + q) % M; if (!got[e])
                                {
                                    got[e] = true; shin[e] = -60; for (int c = e * B, f = c + n[e]; c < f; c++)
                                    {
                                        float r = s->Qt[rK[c]] + .7f + Puff, g = S((1.3f * r - tB[c]) / (.45f * r)); if (g <= 0) continue; float h = MathF.Min(tB[c], .85f * r), rho = MathF.Sqrt(r * r - h * h), da = tA[c] - pr[e], dz = pz[e] - tZ[c], d = MathF.Sqrt(da * da + dz * dz + 1e-9f);
                                        g *= S((lm + Near1 - d + rho) / 7) * S((da + rho + 4) / 4); if (g > 0) shin[e] = MathF.Max(shin[e], Atan(da, dz) + Asin(rho / d) - 60 * (1 - g));
                                    }
                                }
                                leg0 = MathF.Max(leg0, shin[e]);
                            }
                            win *= S(off / 8) * S((w[6] - end) / 5) * MathF.Max(Plus(a - lim, 2) - Plus(leg0 - lim, 2), 0); a -= win; on = MathF.Max(on, S(win / 8));
                        }
                        float c0 = MathF.Max(Cos(a) * nz - Sin(a) * nr[j], .02f); l -= on * Plus(l - MathF.Max((wz[j] - thick) / c0, .25f * l), .5f); ln[j] = l - (1 - face[j]) * Plus(l - MathF.Max((hf[j] + Sink) / c0, .25f * l), .5f);
                    }
                    if (k == 0) { float b = s->T0[o] - Body; a = b + Plus(a - b, 1.5f); }
                    y[j] = a;                                                                          // 手还没压之前
                }
                for (int i = 0; i < Out; i++) hot[i] = 0;
                for (int m = 0; m < M; m++)                                                            // 手、袖口、胸前蝴蝶结挡着：要往里收几度。布比它靠近镜头才收；布正对镜头时只要让到它后面一点点，斜着才要让出它整个粗细
                {
                    ex[m] = eb[m] = 0; if (no[m] == 0) continue; float a = Mid(y, m), si = Sin(a), co = Cos(a), nv = co * vr[m] + si * vz, flat = MathF.Max(si * vr[m] - co * vz, 0), slim = Clip(nv, 0, 1); slim = MathF.Sqrt(1 - slim * slim);
                    for (int o = m * Out, e = o + no[m]; o < e; o++)
                    {
                        int i = oK[o]; float r = s->G[i * 4 + 3], q = r + Gap, b = MathF.Min(MathF.Abs(oB[o]), .85f * q), da = oA[o] - pr[m], dz = pz[m] - s->O[i * 3 + 2], d = MathF.Sqrt(da * da + dz * dz + 1e-9f), into = i < 8 ? 0 : In * S((55 - a) / 15) * S(dz / 5);
                        float w = oW[o] * S(1 + into + 2 * da / q) * S(1.5f + dz / MathF.Sqrt(q * q - b * b)) * S(((i < 8 ? 12 : 4) * flat - 2 - (da * co - dz * si) * nv - oB[o] * vt[m]) / 4); oG[o] = 0; if (w <= 0) continue; b = MathF.Min(b, .85f * r); float rho = MathF.Sqrt(r * r - b * b) * slim + Gap; w *= S((far - d + rho) / 7); if (w <= 0) continue;
                        oG[o] = w; oH[o] = Atan(MathF.Max(da, into > 0 ? -9 * into : 0), dz) - Asin(rho / d); w *= Plus(a - oH[o], 2); ex[m] = MathF.Max(ex[m], w); hot[i] = MathF.Max(hot[i], w); if (i > 7) eb[m] = MathF.Max(eb[m], w);
                    }
                }
                for (int m = 0; m < M; m++) { need[m] = k < 2; leg[m] = -60; up[m] = 0; }
                for (int j = 0; j < N; j++) { z[j] = Max3(ex, j); ow[j] = S(Max3(eb, j) / 10); fo[j] = 0; }
                for (int i = 0; i < Out; i++) if (hot[i] > 0) for (int j = 0; j < N; j++)               // 两条中间的布在这个球前面、又正好挡着它：旁边那条也跟着让
                {
                    int m = 2 * j + 1; float cx = s->O[i * 3], cy = s->O[i * 3 + 1] - AY, t = cy * ux[m] - cx * uy[m], a = Mid(y, m) / Deg, g = MathF.Min(MathF.Max(pz[m] - s->O[i * 3 + 2], 0) * MathF.Tan(MathF.Min(a, 1.4f)), lm * MathF.Max(MathF.Sin(a), 0)) - cx * ux[m] - cy * uy[m] + pr[m], w = g * vr[m] - t * vt[m];
                    fo[j] = MathF.Max(fo[j], S(hot[i] / 5) * S((s->G[i * 4 + 3] - MathF.Sqrt(MathF.Max(g * g + t * t - w * w, 0))) / 2) * S((w + 2) / 3));
                }
                for (int j = 0; j < N; j++)                                                            // x：这一帧要往里收几度；没碰到、上次也没有剩的，后面就不算了
                {
                    int i = (j + N - 1) % N; x[j] = MathF.Max(z[j], MathF.Max(z[i] - 90 * (1 - fo[i]), z[(j + 1) % N] - 90 * (1 - fo[j]))); if (x[j] > 0 || s->Red[j * 3 + k] > 0 || k == 0 && s->Cut[j] > 0) hit = need[(2 * j + M - 1) % M] = need[2 * j] = need[2 * j + 1] = true;
                }
                for (int m = 0; m < M; m++) if (need[m])                                               // 贴着腿最多能收到哪（leg，用腿的真粗细）；第一节贴腿垂下去时膝盖顶出来多少（up）
                {
                    float uc = k == 0 && hit ? Cos(Mid(dn, m)) : 0, us = k == 0 && hit ? Sin(Mid(dn, m)) : 0; for (int o = m * B, e = o + n[m]; o < e; o++)
                    {
                        float q = s->Qt[rK[o]] + .7f + (k == 1 && rK[o] % 16 > 11 ? Foot : 0), w = S((1.3f * q - tB[o]) / (.45f * q)); if (w <= 0) continue; float h = MathF.Min(tB[o], .85f * q), rho = MathF.Sqrt(q * q - h * h), da = tA[o] - pr[m], dz = pz[m] - tZ[o], d = MathF.Sqrt(da * da + dz * dz + 1e-9f);
                        w *= S((near - d + rho) / 7) * S((da + rho + (k > 0 ? 6 : 0)) / 4); if (w <= 0) continue; leg[m] = MathF.Max(leg[m], cap - Plus(cap - Atan(da, dz) - Asin(rho / d), 3) - 60 * (1 - w)); up[m] = MathF.Max(up[m], (rho + da * uc - dz * us) * w);
                    }
                }
                if (k == 1) for (int m = 0; m < M; m++) leg[m] += Bend * Mid(Cut, m);                  // 第一节折短的地方布是弯的，膝盖会从弯里顶出来：每短 1 毫米多让几度
                for (int j = 0; j < N; j++) { lo[j] = MathF.Max(leg[2 * j], k > 0 ? dn[j] - Fold * ow[j] : s->T0[j * 3] - Body); red[j] = Red[j * 3 + k] = 0; if (k == 0) Cut[j] = 0; }
                if (hit) for (int j = 0; j < N; j++)
                {
                    int o = j * 3 + k; float a = y[j], to = lo[j]; if (k > 0) { float c = (hf[j] - (thick + 1.5f * k) * MathF.Min(hold, 1)) / (Keep * ln[j]); to = MathF.Max(to, MathF.Acos(Clip(c, -1, 1)) * Deg - Atan(nr[j], nz) - 90 * S((c - 1) * 5)); }   // 离得高就不管
                    x[j] = MathF.Max(a - x[j], MathF.Min(to, a)); float t = a - x[j], was = s->Red[o]; t = was + (t - was) * (t > was ? s->up : s->down); Red[o] = t = t < .01f ? 0 : t; red[j] = MathF.Min(t, MathF.Max(a - lo[j], 0));
                    if (k == 0) red[j] *= 1 - MathF.Min(hold, 1) * (j == 0 ? .7f : j == 2 || j == 14 ? 1 : 0);   // 坐在桌边时斜前方两条（挂着裙侧蝴蝶结）、正前那条少推：第一节压低了第二节要翘起来翻过大腿，蝴蝶结就从电脑里顶出来
                }
                if (hit) for (int j = 0; j < N; j++) { int i = (j + 1) % N; free[j] = MathF.Max(leg[2 * j + 1] + 2 - (y[j] - red[j] + y[i] - red[i]) * .5f, 0) / MathF.Max((red[j] + red[i]) * .5f, .01f); }   // 两条中间的布也不许低过腿：压得多的那条多让
                if (hit) for (int j = 0; j < N; j++) { red[j] *= 1 - MathF.Min(MathF.Max(free[j], free[(j + N - 1) % N]), 1); ow[j] = 1 - ow[j] * (1 - S((leg[2 * j] - 10) / 30)); }   // 手挡着的再短 1 毫米；蝴蝶结推的不用，下一节也不加长
                if (k == 0 && hit)                                                                     // 转到贴腿还挡着：第一节在膝盖上边沿就折下去
                {
                    for (int m = 0; m < M; m++)
                    {
                        float a = Mid(x, m); ex[m] = 0; for (int o = m * Out, e = o + no[m]; o < e; o++) if (oG[o] > 0) ex[m] = MathF.Max(ex[m], (a - oH[o]) * oG[o]);
                        up[m] = up[m] / MathF.Max(Sin(a - Mid(dn, m)), .2f) - .5f;
                    }
                    for (int j = 0; j < N; j++) free[j] = MathF.Max(up[2 * j + 1] - (up[2 * j] + up[(2 * j + 2) % M]) / 2, 0);
                    for (int j = 0; j < N; j++) { float t = S(Max3(ex, j) / 12) * Plus(ln[j] - MathF.Max(up[2 * j] + MathF.Max(free[j], free[(j + N - 1) % N]) - ow[j], Short), .7f), was = s->Cut[j]; t = was + (t - was) * (t > was ? s->up : s->down); ln[j] -= Cut[j] = t < .01f ? 0 : t; lost[j] = Cut[j] * ow[j]; }
                }
                for (int j = 0; j < N; j++)
                {
                    int o = j * 3 + k, p = j * 8 + k * 2; float a = y[j] - red[j], l = ln[j], was = l * (Cos(y[j]) * nz - Sin(y[j]) * nr[j]);
                    l -= S(red[j] / 6) * Plus(l - MathF.Max(MathF.Max(MathF.Max(hf[j] - thick, was), desk ? 2.5f : -1e9f) / MathF.Max(Cos(a) * nz - Sin(a) * nr[j], desk ? .02f : .2f), .25f * l), .5f);   // 压陡以后别比原来垂得更低，地面以上不管
                    Sq[o] *= 1 - .7f * S(MathF.Max(red[j] / 12, k == 0 ? Cut[j] / 5 : 0)); if (k < 2) bot[j * 2 + k] = MathF.Min(k == 0 ? lo[j] : Max3(leg, j), a);
                    Th[o] = a; St[o] = l / s->L[o]; prev[j] = a - s->T0[o]; P[p + 2] = P[p] + Sin(a) * l; P[p + 3] = P[p + 1] - Cos(a) * l;
                }
            }
            for (int o = 0; o < N * 3; o++) bad += (Th[o] + St[o] + Sq[o] + Red[o] + Cut[o / 3] + bot[o * 2 / 3]) * 0; if (!(bad == 0)) return 0;
            for (int j = 0; j < N; j++)                                                                // 缓动，再从腰口往下接起来
            {
                float r = s->P[j * 8] = s->J[j * 8], h = s->P[j * 8 + 1] = s->J[j * 8 + 1]; s->Cut[j] = Cut[j];
                for (int k = 0; k < 3; k++)
                {
                    int o = j * 3 + k; float* u = s->U + o * 3; s->Red[o] = Red[o]; u[0] += (Th[o] - u[0]) * s->ease2; u[1] += (St[o] - u[1]) * s->ease2; u[2] += (Sq[o] - u[2]) * s->ease2; float a = s->Th[o] + (u[0] - s->Th[o]) * s->ease, l = s->L[o] * (s->St[o] += (u[1] - s->St[o]) * s->ease); if (k < 2) a += Plus(bot[j * 2 + k] - a, 1);   // 跟得慢时上两节也不许低过大腿
                    s->Th[o] = a; s->Sq[o] += (u[2] - s->Sq[o]) * s->ease; s->P[j * 8 + k * 2 + 2] = r += Sin(a) * l; s->P[j * 8 + k * 2 + 3] = h -= Cos(a) * l;
                }
            }
            return 1;
        }
    }
}
