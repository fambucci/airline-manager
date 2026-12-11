using System;
using System.Collections.Generic;

namespace AirlineManager.Sim;

/// <summary>The game's random numbers (what Math.random is in the JS). Mulberry32, so a seed replays a game exactly.</summary>
public sealed class JsRandom
{
    int _s;
    public JsRandom(int seed) { _s = seed; }
    public int State { get => _s; set => _s = value; }

    public long Count;
    public double Next()
    {
        Count++;
        unchecked
        {
            _s = _s + 0x6D2B79F5;
            int t = Imul(_s ^ (int)((uint)_s >> 15), 1 | _s);
            t = (t + Imul(t ^ (int)((uint)t >> 7), 61 | t)) ^ t;
            return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
        }
    }

    static int Imul(int a, int b) => unchecked(a * b);
}

/// <summary>A table keyed by year, interpolated linearly in between (the JS "interp").</summary>
public sealed class YearTable
{
    public readonly double[] Keys, Vals;
    double _ly = double.NaN, _lv;

    public YearTable(IEnumerable<KeyValuePair<double, double>> pairs)
    {
        var l = new List<KeyValuePair<double, double>>(pairs);
        l.Sort((a, b) => a.Key.CompareTo(b.Key));
        Keys = new double[l.Count]; Vals = new double[l.Count];
        for (int i = 0; i < l.Count; i++) { Keys[i] = l[i].Key; Vals[i] = l[i].Value; }
    }

    public double this[double y] => At(y);

    public double At(double y)
    {
        if (y == _ly) return _lv;
        double v = At0(y);
        _ly = y; _lv = v;
        return v;
    }

    double At0(double y)
    {
        if (y <= Keys[0]) return Vals[0];
        int n = Keys.Length - 1;
        if (y >= Keys[n]) return Vals[n];
        for (int i = 0; i < n; i++)
        {
            double a = Keys[i], b = Keys[i + 1];
            if (y >= a && y <= b) return Vals[i] + (Vals[i + 1] - Vals[i]) * (y - a) / (b - a);
        }
        return double.NaN;
    }

    /// <summary>The value stored at exactly this year (for tables like CPI indexed by whole years).</summary>
    public double Exact(double year)
    {
        int i = Array.BinarySearch(Keys, year);
        return i >= 0 ? Vals[i] : double.NaN;
    }
}

/// <summary>
/// Array.prototype.sort exactly as V8 does it (TimSort, from V8's third_party/v8/builtins/array-sort.tq),
/// so comparator calls happen in the same order. Some JS comparators draw random numbers, so this matters.
/// </summary>
public static class JsSort
{
    const int MinGallopWins = 7;

    public static List<T> Sort<T>(List<T> list, Func<T, T, double> cmp)
    {
        var a = list.ToArray();
        new State<T>(a, cmp).Run();
        for (int i = 0; i < a.Length; i++) list[i] = a[i];
        return list;
    }

    /// <summary>Default JS sort on strings (code-unit order).</summary>
    public static List<string> SortStrings(List<string> list) => Sort(list, (x, y) => string.CompareOrdinal(x, y));

    sealed class State<T>
    {
        readonly T[] arr;
        readonly Func<T, T, double> cmpFn;
        int minGallop = MinGallopWins;
        readonly List<int> runBase = new(), runLen = new();

        public State(T[] a, Func<T, T, double> c) { arr = a; cmpFn = c; }

        double Cmp(T x, T y) { double v = cmpFn(x, y); return double.IsNaN(v) ? 0 : v; }

        public void Run()
        {
            int length = arr.Length;
            if (length < 2) return;
            // current V8 (Node 26) sorts short arrays by plain binary insertion, without looking for runs first
            if (length <= 7) { BinaryInsertionSort(0, 0, length); return; }
            int remaining = length, low = 0;
            int minRun = ComputeMinRunLength(remaining);
            while (remaining != 0)
            {
                int cur = CountAndMakeRun(low, low + remaining);
                if (cur < minRun)
                {
                    int forced = Math.Min(minRun, remaining);
                    BinaryInsertionSort(low, low + cur, low + forced);
                    cur = forced;
                }
                runBase.Add(low); runLen.Add(cur);
                MergeCollapse();
                low += cur;
                remaining -= cur;
            }
            MergeForceCollapse();
        }

        static int ComputeMinRunLength(int n)
        {
            int r = 0;
            while (n >= 64) { r |= n & 1; n >>= 1; }
            return n + r;
        }

        void BinaryInsertionSort(int low, int startArg, int high)
        {
            int start = low == startArg ? startArg + 1 : startArg;
            for (; start < high; ++start)
            {
                int left = low, right = start;
                T pivot = arr[start];
                while (left < right)
                {
                    int mid = left + ((right - left) >> 1);
                    double order = Cmp(pivot, arr[mid]);
                    if (order < 0) right = mid; else left = mid + 1;
                }
                for (int p = start; p > left; --p) arr[p] = arr[p - 1];
                arr[left] = pivot;
            }
        }

        int CountAndMakeRun(int lowArg, int high)
        {
            int low = lowArg + 1;
            if (low == high) return 1;
            int runLength = 2;
            T elementLow = arr[low], elementLowPre = arr[low - 1];
            double order = Cmp(elementLow, elementLowPre);
            bool isDescending = order < 0;
            T previous = elementLow;
            for (int idx = low + 1; idx < high; ++idx)
            {
                T current = arr[idx];
                order = Cmp(current, previous);
                if (isDescending) { if (order >= 0) break; }
                else { if (order < 0) break; }
                previous = current;
                ++runLength;
            }
            if (isDescending) Array.Reverse(arr, lowArg, runLength);
            return runLength;
        }

        bool RunInvariantEstablished(int n)
        {
            if (n < 2) return true;
            return runLen[n - 2] > runLen[n - 1] + runLen[n];
        }

        void MergeCollapse()
        {
            while (runLen.Count > 1)
            {
                int n = runLen.Count - 2;
                if (!RunInvariantEstablished(n + 1) || !RunInvariantEstablished(n))
                {
                    if (runLen[n - 1] < runLen[n + 1]) --n;
                    MergeAt(n);
                }
                else if (runLen[n] <= runLen[n + 1]) MergeAt(n);
                else break;
            }
        }

        void MergeForceCollapse()
        {
            while (runLen.Count > 1)
            {
                int n = runLen.Count - 2;
                if (n > 0 && runLen[n - 1] < runLen[n + 1]) --n;
                MergeAt(n);
            }
        }

        void MergeAt(int i)
        {
            int baseA = runBase[i], lengthA = runLen[i], baseB = runBase[i + 1], lengthB = runLen[i + 1];
            runLen[i] = lengthA + lengthB;
            if (i == runLen.Count - 3) { runBase[i + 1] = runBase[i + 2]; runLen[i + 1] = runLen[i + 2]; }
            runBase.RemoveAt(runBase.Count - 1); runLen.RemoveAt(runLen.Count - 1);

            T keyRight = arr[baseB];
            int k = GallopRight(arr, keyRight, baseA, lengthA, 0);
            baseA += k; lengthA -= k;
            if (lengthA == 0) return;
            T keyLeft = arr[baseA + lengthA - 1];
            lengthB = GallopLeft(arr, keyLeft, baseB, lengthB, lengthB - 1);
            if (lengthB == 0) return;
            if (lengthA <= lengthB) MergeLow(baseA, lengthA, baseB, lengthB);
            else MergeHigh(baseA, lengthA, baseB, lengthB);
        }

        int GallopLeft(T[] array, T key, int bas, int length, int hint)
        {
            int lastOfs = 0, offset = 1;
            double order = Cmp(array[bas + hint], key);
            if (order < 0)
            {
                int maxOfs = length - hint;
                while (offset < maxOfs)
                {
                    order = Cmp(array[bas + hint + offset], key);
                    if (order >= 0) break;
                    lastOfs = offset;
                    offset = (offset << 1) + 1;
                    if (offset <= 0) offset = maxOfs;
                }
                if (offset > maxOfs) offset = maxOfs;
                lastOfs += hint; offset += hint;
            }
            else
            {
                int maxOfs = hint + 1;
                while (offset < maxOfs)
                {
                    order = Cmp(array[bas + hint - offset], key);
                    if (order < 0) break;
                    lastOfs = offset;
                    offset = (offset << 1) + 1;
                    if (offset <= 0) offset = maxOfs;
                }
                if (offset > maxOfs) offset = maxOfs;
                int tmp = lastOfs;
                lastOfs = hint - offset; offset = hint - tmp;
            }
            lastOfs++;
            while (lastOfs < offset)
            {
                int m = lastOfs + ((offset - lastOfs) >> 1);
                order = Cmp(array[bas + m], key);
                if (order < 0) lastOfs = m + 1; else offset = m;
            }
            return offset;
        }

        int GallopRight(T[] array, T key, int bas, int length, int hint)
        {
            int lastOfs = 0, offset = 1;
            double order = Cmp(key, array[bas + hint]);
            if (order < 0)
            {
                int maxOfs = hint + 1;
                while (offset < maxOfs)
                {
                    order = Cmp(key, array[bas + hint - offset]);
                    if (order >= 0) break;
                    lastOfs = offset;
                    offset = (offset << 1) + 1;
                    if (offset <= 0) offset = maxOfs;
                }
                if (offset > maxOfs) offset = maxOfs;
                int tmp = lastOfs;
                lastOfs = hint - offset; offset = hint - tmp;
            }
            else
            {
                int maxOfs = length - hint;
                while (offset < maxOfs)
                {
                    order = Cmp(key, array[bas + hint + offset]);
                    if (order < 0) break;
                    lastOfs = offset;
                    offset = (offset << 1) + 1;
                    if (offset <= 0) offset = maxOfs;
                }
                if (offset > maxOfs) offset = maxOfs;
                lastOfs += hint; offset += hint;
            }
            lastOfs++;
            while (lastOfs < offset)
            {
                int m = lastOfs + ((offset - lastOfs) >> 1);
                order = Cmp(key, array[bas + m]);
                if (order < 0) offset = m; else lastOfs = m + 1;
            }
            return offset;
        }

        void MergeLow(int baseA, int lengthA, int baseB, int lengthB)
        {
            T[] temp = new T[lengthA];
            Array.Copy(arr, baseA, temp, 0, lengthA);
            int dest = baseA, cursorTemp = 0, cursorB = baseB;
            arr[dest++] = arr[cursorB++];
            if (--lengthB == 0) goto Succeed;
            if (lengthA == 1) goto CopyB;
            int mg = minGallop;
            while (true)
            {
                int winsA = 0, winsB = 0;
                while (true)
                {
                    double order = Cmp(arr[cursorB], temp[cursorTemp]);
                    if (order < 0)
                    {
                        arr[dest++] = arr[cursorB++];
                        ++winsB; --lengthB; winsA = 0;
                        if (lengthB == 0) goto Succeed;
                        if (winsB >= mg) break;
                    }
                    else
                    {
                        arr[dest++] = temp[cursorTemp++];
                        ++winsA; --lengthA; winsB = 0;
                        if (lengthA == 1) goto CopyB;
                        if (winsA >= mg) break;
                    }
                }
                ++mg;
                bool first = true;
                while (winsA >= MinGallopWins || winsB >= MinGallopWins || first)
                {
                    first = false;
                    mg = Math.Max(1, mg - 1);
                    minGallop = mg;
                    winsA = GallopRight(temp, arr[cursorB], cursorTemp, lengthA, 0);
                    if (winsA > 0)
                    {
                        Array.Copy(temp, cursorTemp, arr, dest, winsA);
                        dest += winsA; cursorTemp += winsA; lengthA -= winsA;
                        if (lengthA == 1) goto CopyB;
                        if (lengthA == 0) goto Succeed;
                    }
                    arr[dest++] = arr[cursorB++];
                    if (--lengthB == 0) goto Succeed;
                    winsB = GallopLeft(arr, temp[cursorTemp], cursorB, lengthB, 0);
                    if (winsB > 0)
                    {
                        Array.Copy(arr, cursorB, arr, dest, winsB);
                        dest += winsB; cursorB += winsB; lengthB -= winsB;
                        if (lengthB == 0) goto Succeed;
                    }
                    arr[dest++] = temp[cursorTemp++];
                    if (--lengthA == 1) goto CopyB;
                }
                ++mg;
                minGallop = mg;
            }
        Succeed:
            if (lengthA > 0) Array.Copy(temp, cursorTemp, arr, dest, lengthA);
            return;
        CopyB:
            Array.Copy(arr, cursorB, arr, dest, lengthB);
            arr[dest + lengthB] = temp[cursorTemp];
        }

        void MergeHigh(int baseA, int lengthA, int baseB, int lengthB)
        {
            T[] temp = new T[lengthB];
            Array.Copy(arr, baseB, temp, 0, lengthB);
            int dest = baseB + lengthB - 1, cursorTemp = lengthB - 1, cursorA = baseA + lengthA - 1;
            arr[dest--] = arr[cursorA--];
            if (--lengthA == 0) goto Succeed;
            if (lengthB == 1) goto CopyA;
            int mg = minGallop;
            while (true)
            {
                int winsA = 0, winsB = 0;
                while (true)
                {
                    double order = Cmp(temp[cursorTemp], arr[cursorA]);
                    if (order < 0)
                    {
                        arr[dest--] = arr[cursorA--];
                        ++winsA; --lengthA; winsB = 0;
                        if (lengthA == 0) goto Succeed;
                        if (winsA >= mg) break;
                    }
                    else
                    {
                        arr[dest--] = temp[cursorTemp--];
                        ++winsB; --lengthB; winsA = 0;
                        if (lengthB == 1) goto CopyA;
                        if (winsB >= mg) break;
                    }
                }
                ++mg;
                bool first = true;
                while (winsA >= MinGallopWins || winsB >= MinGallopWins || first)
                {
                    first = false;
                    mg = Math.Max(1, mg - 1);
                    minGallop = mg;
                    int k = GallopRight(arr, temp[cursorTemp], baseA, lengthA, lengthA - 1);
                    winsA = lengthA - k;
                    if (winsA > 0)
                    {
                        dest -= winsA; cursorA -= winsA;
                        Array.Copy(arr, cursorA + 1, arr, dest + 1, winsA);
                        lengthA -= winsA;
                        if (lengthA == 0) goto Succeed;
                    }
                    arr[dest--] = temp[cursorTemp--];
                    if (--lengthB == 1) goto CopyA;
                    k = GallopLeft(temp, arr[cursorA], 0, lengthB, lengthB - 1);
                    winsB = lengthB - k;
                    if (winsB > 0)
                    {
                        dest -= winsB; cursorTemp -= winsB;
                        Array.Copy(temp, cursorTemp + 1, arr, dest + 1, winsB);
                        lengthB -= winsB;
                        if (lengthB == 1) goto CopyA;
                        if (lengthB == 0) goto Succeed;
                    }
                    arr[dest--] = arr[cursorA--];
                    if (--lengthA == 0) goto Succeed;
                }
                ++mg;
                minGallop = mg;
            }
        Succeed:
            if (lengthB > 0) Array.Copy(temp, 0, arr, dest - (lengthB - 1), lengthB);
            return;
        CopyA:
            dest -= lengthA; cursorA -= lengthA;
            Array.Copy(arr, cursorA + 1, arr, dest + 1, lengthA);
            arr[dest] = temp[cursorTemp];
        }
    }
}

/// <summary>JS-style date helpers on milliseconds since 1970 (UTC), so turn dates match Date.UTC exactly.</summary>
public static class JsDate
{
    public const double DAY = 86400000;

    static long DaysFromCivil(long y, long m, long d)
    {
        y -= m <= 2 ? 1 : 0;
        long era = (y >= 0 ? y : y - 399) / 400;
        long yoe = y - era * 400;
        long doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
        long doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }

    /// <summary>Date.UTC(y, month0, day) in ms. Months and days overflow like JS.</summary>
    public static double Utc(int y, int month0, double day = 1)
    {
        y += (int)Math.Floor(month0 / 12.0);
        month0 = ((month0 % 12) + 12) % 12;
        return (DaysFromCivil(y, month0 + 1, 1) + (day - 1)) * DAY;
    }

    public static (int y, int m0, int d, int wd) Parts(double ms)
    {
        long z = (long)Math.Floor(ms / DAY);
        int wd = (int)(((z % 7) + 11) % 7); // 1970-01-01 was a Thursday (4)
        z += 719468;
        long era = (z >= 0 ? z : z - 146096) / 146097;
        long doe = z - era * 146097;
        long yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
        long y = yoe + era * 400;
        long doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        long mp = (5 * doy + 2) / 153;
        long d = doy - (153 * mp + 2) / 5 + 1;
        long m = mp + (mp < 10 ? 3 : -9);
        if (m <= 2) y++;
        return ((int)y, (int)m - 1, (int)d, wd);
    }

    public static int Year(double ms) => Parts(ms).y;

    /// <summary>Date.parse of "YYYY-MM-DD" (UTC).</summary>
    public static double Parse(string s)
    {
        var p = s.Split('-');
        return Utc(int.Parse(p[0]), int.Parse(p[1]) - 1, int.Parse(p[2]));
    }

    public static string IsoDate(double ms) { var p = Parts(ms); return $"{p.y:D4}-{p.m0 + 1:D2}-{p.d:D2}"; }
}
