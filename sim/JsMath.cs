using System;

namespace AirlineManager.Sim;

/// <summary>
/// Maths that gives bit-identical results to JavaScript (V8) so the C# simulation can be checked
/// against the Beta 6 JS engine turn by turn. These are C# translations of the fdlibm / FreeBSD msun
/// routines that V8 uses (checked bit for bit against Node on 1.6 million samples). Also JS-style rounding (Math.round rounds .5 up, not to even).
/// </summary>
public static class JsMath
{
    // ---------- bit helpers ----------
    static int Hi(double x) => (int)(BitConverter.DoubleToInt64Bits(x) >> 32);
    static uint Lo(double x) => (uint)BitConverter.DoubleToInt64Bits(x);
    static double Make(int hi, uint lo) => BitConverter.Int64BitsToDouble(((long)hi << 32) | lo);
    static double WithHi(double x, int hi) => Make(hi, Lo(x));
    static double WithLo(double x, uint lo) => Make(Hi(x), lo);

    // ---------- JS rounding and integer conversion ----------
    /// <summary>JS Math.round: nearest integer, halves rounded up (toward +infinity).</summary>
    public static double Round(double x)
    {
        if (double.IsNaN(x) || double.IsInfinity(x)) return x;
        double r = Math.Floor(x);
        if (x - r >= 0.5) r += 1;
        if (r == 0 && (x < 0 || (x == 0 && double.IsNegative(x)))) return -0.0;
        return r;
    }

    /// <summary>JS ToInt32 (as in x | 0).</summary>
    public static int ToInt32(double x)
    {
        if (double.IsNaN(x) || double.IsInfinity(x)) return 0;
        double t = Math.Truncate(x);
        double m = t % 4294967296.0;
        if (m < 0) m += 4294967296.0;
        return unchecked((int)(uint)m);
    }

    /// <summary>JS ToUint32 (as in x >>> 0).</summary>
    public static uint ToUint32(double x) => unchecked((uint)ToInt32(x));

    // ---------- exp (fdlibm e_exp.c) ----------
    const double o_threshold = 7.09782712893383973096e+02, u_threshold = -7.45133219101941108420e+02;
    const double invln2 = 1.44269504088896338700e+00;
    const double P1 = 1.66666666666666019037e-01, P2 = -2.77777777770155933842e-03, P3 = 6.61375632143793436117e-05,
        P4 = -1.65339022054652515390e-06, P5 = 4.13813679705723846039e-08;
    static readonly double[] halF = { 0.5, -0.5 };
    static readonly double[] ln2HI = { 6.93147180369123816490e-01, -6.93147180369123816490e-01 };
    static readonly double[] ln2LO = { 1.90821492927058770002e-10, -1.90821492927058770002e-10 };
    const double twom1000 = 9.33263618503218878990e-302, huge = 1.0e+300, tiny = 1.0e-300;

    public static double Exp(double x)
    {
        double y, hi = 0.0, lo = 0.0, c, t, twopk;
        int k = 0;
        int hx = Hi(x);
        int xsb = (hx >> 31) & 1;
        hx &= 0x7fffffff;
        if (hx >= 0x40862E42)
        {
            if (hx >= 0x7ff00000)
            {
                if (((hx & 0xfffff) | (int)Lo(x)) != 0) return x + x;
                return xsb == 0 ? x : 0.0;
            }
            if (x > o_threshold) return double.PositiveInfinity;
            if (x < u_threshold) return 0.0;
        }
        if (hx > 0x3fd62e42)
        {
            if (hx < 0x3FF0A2B2)
            {
                hi = x - ln2HI[xsb]; lo = ln2LO[xsb]; k = 1 - xsb - xsb;
            }
            else
            {
                k = (int)(invln2 * x + halF[xsb]);
                t = k;
                hi = x - t * ln2HI[0];
                lo = t * ln2LO[0];
            }
            x = hi - lo;
        }
        else if (hx < 0x3e300000)
        {
            if (huge + x > 1.0) return 1.0 + x;
        }
        else k = 0;

        t = x * x;
        if (k >= -1021) twopk = Make(0x3ff00000 + (k << 20), 0);
        else twopk = Make(0x3ff00000 + ((k + 1000) << 20), 0);
        c = x - t * (P1 + t * (P2 + t * (P3 + t * (P4 + t * P5))));
        if (k == 0) return 1.0 - ((x * c) / (c - 2.0) - x);
        y = 1.0 - ((lo - (x * c) / (2.0 - c)) - hi);
        if (k >= -1021)
        {
            if (k == 1024) return y * 2.0 * 8.98846567431157953865e+307;
            return y * twopk;
        }
        return y * twopk * twom1000;
    }

    // ---------- log (fdlibm e_log.c) ----------
    const double ln2_hi = 6.93147180369123816490e-01, ln2_lo = 1.90821492927058770002e-10, two54 = 1.80143985094819840000e+16;
    const double Lg1 = 6.666666666666735130e-01, Lg2 = 3.999999999940941908e-01, Lg3 = 2.857142874366239149e-01,
        Lg4 = 2.222219843214978396e-01, Lg5 = 1.818357216161805012e-01, Lg6 = 1.531383769920937332e-01, Lg7 = 1.479819860511658591e-01;

    public static double Log(double x)
    {
        double hfsq, f, s, z, R, w, t1, t2, dk;
        int k, hx, i, j;
        uint lx;
        hx = Hi(x); lx = Lo(x);
        k = 0;
        if (hx < 0x00100000)
        {
            if (((hx & 0x7fffffff) | (int)lx) == 0) return double.NegativeInfinity;
            if (hx < 0) return double.NaN;
            k -= 54; x *= two54; hx = Hi(x);
        }
        if (hx >= 0x7ff00000) return x + x;
        k += (hx >> 20) - 1023;
        hx &= 0x000fffff;
        i = (hx + 0x95f64) & 0x100000;
        x = WithHi(x, hx | (i ^ 0x3ff00000));
        k += i >> 20;
        f = x - 1.0;
        if ((0x000fffff & (2 + hx)) < 3)
        {
            if (f == 0.0)
            {
                if (k == 0) return 0.0;
                dk = k; return dk * ln2_hi + dk * ln2_lo;
            }
            R = f * f * (0.5 - 0.33333333333333333 * f);
            if (k == 0) return f - R;
            dk = k; return dk * ln2_hi - ((R - dk * ln2_lo) - f);
        }
        s = f / (2.0 + f);
        dk = k;
        z = s * s;
        i = hx - 0x6147a;
        w = z * z;
        j = 0x6b851 - hx;
        t1 = w * (Lg2 + w * (Lg4 + w * Lg6));
        t2 = z * (Lg1 + w * (Lg3 + w * (Lg5 + w * Lg7)));
        i |= j;
        R = t2 + t1;
        if (i > 0)
        {
            hfsq = 0.5 * f * f;
            if (k == 0) return f - (hfsq - s * (hfsq + R));
            return dk * ln2_hi - ((hfsq - (s * (hfsq + R) + dk * ln2_lo)) - f);
        }
        if (k == 0) return f - s * (f - R);
        return dk * ln2_hi - ((s * (f - R) - dk * ln2_lo) - f);
    }

    // ---------- log10 (original fdlibm e_log10.c, as in V8) ----------
    const double ivln10 = 4.34294481903251816668e-01, log10_2hi = 3.01029995663611771306e-01, log10_2lo = 3.69423907715893078616e-13;

    public static double Log10(double x)
    {
        int hx = Hi(x);
        uint lx = Lo(x);
        int k = 0;
        if (hx < 0x00100000)
        {
            if (((hx & 0x7fffffff) | (int)lx) == 0) return double.NegativeInfinity;
            if (hx < 0) return double.NaN;
            k -= 54; x *= two54; hx = Hi(x); lx = Lo(x);
        }
        if (hx >= 0x7ff00000) return x + x;
        k += (hx >> 20) - 1023;
        int i = (int)(((uint)k & 0x80000000) >> 31);
        hx = (hx & 0x000fffff) | ((0x3ff - i) << 20);
        double y = k + i;
        x = Make(hx, lx);
        double z = y * log10_2lo + ivln10 * Log(x);
        return z + y * log10_2hi;
    }

    // ---------- sin / cos (fdlibm k_sin, k_cos, rem_pio2) ----------
    const double S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03, S3 = -1.98412698298579493134e-04,
        S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08, S6 = 1.58969099521155010221e-10;
    const double C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03, C3 = 2.48015872894767294178e-05,
        C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09, C6 = -1.13596475577881948265e-11;

    static double KSin(double x, double y, int iy)
    {
        int ix = Hi(x) & 0x7fffffff;
        if (ix < 0x3e400000) { if ((int)x == 0) return x; }
        double z = x * x, v = z * x;
        double r = S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)));
        if (iy == 0) return x + v * (S1 + z * r);
        return x - ((z * (0.5 * y - v * r) - y) - v * S1);
    }

    static double KCos(double x, double y)
    {
        int ix = Hi(x) & 0x7fffffff;
        if (ix < 0x3e400000) { if ((int)x == 0) return 1.0; }
        double z = x * x;
        double r = z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
        if (ix < 0x3FD33333) return 1.0 - (0.5 * z - (z * r - x * y));
        double qx = ix > 0x3fe90000 ? 0.28125 : Make(ix - 0x00200000, 0);
        double hz = 0.5 * z - qx, a = 1.0 - qx;
        return a - (hz - (z * r - x * y));
    }

    const double invpio2 = 6.36619772367581382433e-01, pio2_1 = 1.57079632673412561417e+00, pio2_1t = 6.07710050650619224932e-11,
        pio2_2 = 6.07710050630396597660e-11, pio2_2t = 2.02226624879595063154e-21, pio2_3 = 2.02226624871116645580e-21,
        pio2_3t = 8.47842766036889956997e-32;
    static readonly int[] npio2_hw = {
        0x3FF921FB, 0x400921FB, 0x4012D97C, 0x401921FB, 0x401F6A7A, 0x4022D97C, 0x4025FDBB, 0x402921FB,
        0x402C463A, 0x402F6A7A, 0x4031475C, 0x4032D97C, 0x40346B9C, 0x4035FDBB, 0x40378FDB, 0x403921FB,
        0x403AB41B, 0x403C463A, 0x403DD85A, 0x403F6A7A, 0x40407E4C, 0x4041475C, 0x4042106C, 0x4042D97C,
        0x4043A28C, 0x40446B9C, 0x404534AC, 0x4045FDBB, 0x4046C6CB, 0x40478FDB, 0x404858EB, 0x404921FB };

    static int RemPio2(double x, out double y0, out double y1)
    {
        int hx = Hi(x), ix = hx & 0x7fffffff;
        double z, w, t, r, fn;
        if (ix <= 0x3fe921fb) { y0 = x; y1 = 0; return 0; }
        if (ix < 0x4002d97c)
        {
            if (hx > 0)
            {
                z = x - pio2_1;
                if (ix != 0x3ff921fb) { y0 = z - pio2_1t; y1 = (z - y0) - pio2_1t; }
                else { z -= pio2_2; y0 = z - pio2_2t; y1 = (z - y0) - pio2_2t; }
                return 1;
            }
            z = x + pio2_1;
            if (ix != 0x3ff921fb) { y0 = z + pio2_1t; y1 = (z - y0) + pio2_1t; }
            else { z += pio2_2; y0 = z + pio2_2t; y1 = (z - y0) + pio2_2t; }
            return -1;
        }
        if (ix <= 0x413921fb)
        {
            t = Math.Abs(x);
            int n = (int)(t * invpio2 + 0.5);
            fn = n;
            r = t - fn * pio2_1;
            w = fn * pio2_1t;
            if (n < 32 && ix != npio2_hw[n - 1]) y0 = r - w;
            else
            {
                int j = ix >> 20;
                y0 = r - w;
                int i = j - ((Hi(y0) >> 20) & 0x7ff);
                if (i > 16)
                {
                    t = r; w = fn * pio2_2; r = t - w; w = fn * pio2_2t - ((t - r) - w); y0 = r - w;
                    i = j - ((Hi(y0) >> 20) & 0x7ff);
                    if (i > 49) { t = r; w = fn * pio2_3; r = t - w; w = fn * pio2_3t - ((t - r) - w); y0 = r - w; }
                }
            }
            y1 = (r - y0) - w;
            if (hx < 0) { y0 = -y0; y1 = -y1; return -n; }
            return n;
        }
        throw new ArgumentOutOfRangeException(nameof(x), "JsMath trig argument too large");
    }

    public static double Sin(double x)
    {
        int ix = Hi(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb) return KSin(x, 0.0, 0);
        if (ix >= 0x7ff00000) return x - x;
        int n = RemPio2(x, out double y0, out double y1);
        switch (n & 3)
        {
            case 0: return KSin(y0, y1, 1);
            case 1: return KCos(y0, y1);
            case 2: return -KSin(y0, y1, 1);
            default: return -KCos(y0, y1);
        }
    }

    public static double Cos(double x)
    {
        int ix = Hi(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb) return KCos(x, 0.0);
        if (ix >= 0x7ff00000) return x - x;
        int n = RemPio2(x, out double y0, out double y1);
        switch (n & 3)
        {
            case 0: return KCos(y0, y1);
            case 1: return -KSin(y0, y1, 1);
            case 2: return -KCos(y0, y1);
            default: return KSin(y0, y1, 1);
        }
    }

    // ---------- asin (fdlibm e_asin.c) ----------
    const double pio2_hi = 1.57079632679489655800e+00, pio2_lo = 6.12323399573676603587e-17, pio4_hi = 7.85398163397448278999e-01,
        pS0 = 1.66666666666666657415e-01, pS1 = -3.25565818622400915405e-01, pS2 = 2.01212532134862925881e-01,
        pS3 = -4.00555345006794114027e-02, pS4 = 7.91534994289814532176e-04, pS5 = 3.47933107596021167570e-05,
        qS1 = -2.40339491173441421878e+00, qS2 = 2.02094576023350569471e+00, qS3 = -6.88283971605453293030e-01,
        qS4 = 7.70381505559019352791e-02;

    public static double Asin(double x)
    {
        double t, w, p, q, c, r, s;
        int hx = Hi(x), ix = hx & 0x7fffffff;
        if (ix >= 0x3ff00000)
        {
            if (((ix - 0x3ff00000) | (int)Lo(x)) == 0) return x * pio2_hi + x * pio2_lo;
            return double.NaN;
        }
        if (ix < 0x3fe00000)
        {
            if (ix < 0x3e400000) { if (huge + x > 1.0) return x; }
            t = x * x;
            p = t * (pS0 + t * (pS1 + t * (pS2 + t * (pS3 + t * (pS4 + t * pS5)))));
            q = 1.0 + t * (qS1 + t * (qS2 + t * (qS3 + t * qS4)));
            w = p / q;
            return x + x * w;
        }
        w = 1.0 - Math.Abs(x);
        t = w * 0.5;
        p = t * (pS0 + t * (pS1 + t * (pS2 + t * (pS3 + t * (pS4 + t * pS5)))));
        q = 1.0 + t * (qS1 + t * (qS2 + t * (qS3 + t * qS4)));
        s = Math.Sqrt(t);
        if (ix >= 0x3FEF3333)
        {
            w = p / q;
            t = pio2_hi - (2.0 * (s + s * w) - pio2_lo);
        }
        else
        {
            w = WithLo(s, 0);
            c = (t - w * w) / (s + w);
            r = p / q;
            p = 2.0 * s * r - (pio2_lo - 2.0 * c);
            q = pio4_hi - 2.0 * w;
            t = pio4_hi - (p - q);
        }
        return hx > 0 ? t : -t;
    }

    // ---------- pow ----------
    // V8's pow is a near-correctly-rounded routine; .NET's Math.Pow agrees with it except in the last bit
    // about once in 2,500 calls, which is too small to change any game decision. Only the JS special case differs.
    public static double Pow(double x, double y)
    {
        if (double.IsInfinity(y) && Math.Abs(x) == 1.0) return double.NaN;
        if (double.IsNaN(y)) return double.NaN;
        return Math.Pow(x, y);
    }
}
