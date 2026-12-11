// Builds the globe's elevation map from NOAA ETOPO1 (Ice surface, grid-registered GeoTIFF, public domain).
// Usage: dotnet run -c Release -- <ETOPO1_Ice_g_geotiff.tif> <out.bin> [width]
// Output: "ELV1", int32 width, int32 height, then width*height little-endian int16 metres, all zlib-compressed.
// Rows run north to south and columns west to east (equirectangular, pixel centres at half steps).
using System;
using System.IO;
using System.IO.Compression;

string src = args[0], dst = args[1];
int W = args.Length > 2 ? int.Parse(args[2]) : 8192, H = W / 2;

using var f = File.OpenRead(src);
var br = new BinaryReader(f);
if (br.ReadUInt16() != 0x4949 || br.ReadUInt16() != 42) throw new Exception("Not a little-endian TIFF");
f.Position = br.ReadUInt32();
int n = br.ReadUInt16();
int sw = 0, sh = 0, bits = 0, comp = 0, fmt = 1; uint stripOffsets = 0, nStrips = 0, rowsPerStrip = 0;
for (int i = 0; i < n; i++)
{
    ushort tag = br.ReadUInt16(), typ = br.ReadUInt16(); uint cnt = br.ReadUInt32(), val = br.ReadUInt32();
    if (typ == 3 && cnt == 1) val &= 0xffff;
    switch (tag)
    {
        case 256: sw = (int)val; break;
        case 257: sh = (int)val; break;
        case 258: bits = (int)val; break;
        case 259: comp = (int)val; break;
        case 273: stripOffsets = val; nStrips = cnt; break;
        case 278: rowsPerStrip = val; break;
        case 339: fmt = (int)val; break;
    }
}
if (bits != 16 || comp != 1 || fmt != 2 || rowsPerStrip != 1 || nStrips != sh) throw new Exception("Unexpected TIFF layout");
f.Position = stripOffsets;
var offs = new uint[sh]; for (int i = 0; i < sh; i++) offs[i] = br.ReadUInt32();
Console.WriteLine($"Source {sw} x {sh}; building {W} x {H}");

// Grid-registered: source column c is at lon -180 + c/60, row r at lat 90 - r/60.
// Each output pixel averages the source points that fall inside it (area-weighted box).
var sum = new double[W * H]; var cnt2 = new double[W * H];
var row = new byte[sw * 2];
double spx = (sw - 1) / (double)W, spy = (sh - 1) / (double)H; // source points per output pixel
for (int r = 0; r < sh; r++)
{
    f.Position = offs[r]; f.ReadExactly(row);
    int y = Math.Min(H - 1, (int)(r / spy));
    int ybase = y * W;
    for (int c = 0; c < sw - 1; c++) // the last column repeats the first (180 = -180)
    {
        short v = (short)(row[2 * c] | row[2 * c + 1] << 8);
        int x = Math.Min(W - 1, (int)(c / spx));
        sum[ybase + x] += v; cnt2[ybase + x] += 1;
    }
    if (r % 1000 == 0) Console.Write($"\r row {r} / {sh}");
}
Console.WriteLine();

var elev = new short[W * H];
for (int i = 0; i < W * H; i++) elev[i] = (short)Math.Round(cnt2[i] > 0 ? sum[i] / cnt2[i] : 0);

// Sea = below-sea-level pixels connected to these seeds. Inland basins below sea level (Qattara, Dead Sea,
// Turfan, Death Valley, Lake Eyre) become land at 1 m. Narrow straits can close at this resolution, so
// every sea that matters gets its own seed.
(double lat, double lon)[] seeds =
{
    (0, -150), (0, -30), (-20, 80), (85, 0), (-65, 0), (43.2, 34.0), (46.0, 36.6), (42.0, 50.5), (45.0, 51.0), (38.5, 51.5),
    (57.0, 19.0), (60.0, 21.0), (63.0, 20.0), (55.5, 11.0), (35.0, 18.0), (40.5, 25.0), (20.0, 38.0), (27.0, 51.0), (60.0, -85.0),
    (54.0, -2.0), (68.0, 39.0), (36.0, 127.0), (40.0, 121.0), (11.0, 105.5), (-6.0, 113.0), (60.0, 30.0),
};
var water = new bool[W * H]; var queue = new int[W * H]; int qh = 0, qt = 0;
foreach (var (lat, lon) in seeds)
{
    int x = Math.Clamp((int)((lon + 180) / 360 * W), 0, W - 1), y = Math.Clamp((int)((90 - lat) / 180 * H), 0, H - 1), i = y * W + x;
    if (elev[i] > 0) { Console.WriteLine($"  seed {lat},{lon} is on land ({elev[i]} m); skipped"); continue; }
    if (!water[i]) { water[i] = true; queue[qt++] = i; }
}
while (qh < qt)
{
    int i = queue[qh++], x = i % W, y = i / W;
    void Visit(int j) { if (!water[j] && elev[j] <= 0) { water[j] = true; queue[qt++] = j; } }
    Visit(y * W + (x + 1) % W); Visit(y * W + (x + W - 1) % W);
    if (y > 0) Visit(i - W); if (y < H - 1) Visit(i + W);
}
int raised = 0;
for (int i = 0; i < W * H; i++) if (elev[i] <= 0 && !water[i]) { elev[i] = 1; raised++; }
Console.WriteLine($"Raised {raised} inland below-sea-level pixels to 1 m");

short min = short.MaxValue, max = short.MinValue;
var outBytes = new byte[W * H * 2];
for (int i = 0; i < W * H; i++)
{
    short v = elev[i];
    if (v < min) min = v; if (v > max) max = v;
    outBytes[2 * i] = (byte)v; outBytes[2 * i + 1] = (byte)(v >> 8);
}
using (var o = File.Create(dst))
using (var z = new ZLibStream(o, CompressionLevel.SmallestSize))
{
    var bw = new BinaryWriter(z);
    bw.Write("ELV1"u8.ToArray()); bw.Write(W); bw.Write(H); bw.Write(outBytes);
}
Console.WriteLine($"Elevation {min} to {max} m; wrote {new FileInfo(dst).Length / 1e6:0.0} MB to {dst}");
