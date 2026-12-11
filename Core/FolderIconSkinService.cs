using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace WinUI.Core;

/// <summary>
/// Generates tinted macOS/Glass-style Windows .ico folder icons and applies them
/// cleanly to real Windows folders via desktop.ini + SHChangeNotify.
/// </summary>
internal static class FolderIconSkinService
{
    private static readonly string IconsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Nasseq", "Icons");

    public static bool ApplyFolderSkin(string folderPath, string hexColor)
    {
        try
        {
            if (!Directory.Exists(folderPath))
                return false;

            Directory.CreateDirectory(IconsDir);
            string safeName = $"folder-{hexColor.TrimStart('#').ToLowerInvariant()}.ico";
            string icoPath = Path.Combine(IconsDir, safeName);
            GenerateTintedFolderIco(icoPath, ParseColor(hexColor));

            string iniPath = Path.Combine(folderPath, "desktop.ini");
            if (File.Exists(iniPath))
                File.SetAttributes(iniPath, FileAttributes.Normal);

            string iniContent = $"[.ShellClassInfo]\r\nIconResource={icoPath},0\r\nIconFile={icoPath}\r\nIconIndex=0\r\n";
            File.WriteAllText(iniPath, iniContent);
            File.SetAttributes(iniPath, FileAttributes.Hidden | FileAttributes.System);

            var attrs = File.GetAttributes(folderPath);
            File.SetAttributes(folderPath, attrs | FileAttributes.ReadOnly);

            NativeMethods.SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, 0, 0);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Color ParseColor(string hex)
    {
        try
        {
            string h = hex.Trim().TrimStart('#');
            if (h.Length == 6)
            {
                return Color.FromArgb(255,
                    Convert.ToByte(h[..2], 16),
                    Convert.ToByte(h[2..4], 16),
                    Convert.ToByte(h[4..6], 16));
            }
        }
        catch { }
        return Color.FromArgb(255, 56, 189, 248);
    }

    private static void GenerateTintedFolderIco(string outPath, Color tint)
    {
        const int sz = 128;
        using var bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            Color backColor = Color.FromArgb(255,
                Math.Max(0, (int)(tint.R * 0.72)),
                Math.Max(0, (int)(tint.G * 0.72)),
                Math.Max(0, (int)(tint.B * 0.72)));
            Color frontTop = Color.FromArgb(255,
                Math.Min(255, (int)(tint.R * 1.12)),
                Math.Min(255, (int)(tint.G * 1.12)),
                Math.Min(255, (int)(tint.B * 1.12)));

            using var backBrush = new SolidBrush(backColor);
            using var tabPath = RoundedRect(new RectangleF(10, 22, 48, 22), 8);
            g.FillPath(backBrush, tabPath);
            using var bodyBack = RoundedRect(new RectangleF(10, 30, 108, 76), 14);
            g.FillPath(backBrush, bodyBack);

            using var frontGrad = new LinearGradientBrush(new PointF(10, 40), new PointF(118, 106), frontTop, tint);
            using var frontBody = RoundedRect(new RectangleF(10, 40, 108, 66), 14);
            g.FillPath(frontGrad, frontBody);

            using var highlightPen = new Pen(Color.FromArgb(90, 255, 255, 255), 2f);
            g.DrawLine(highlightPen, 20, 42, 108, 42);
        }

        using var pngStream = new MemoryStream();
        bmp.Save(pngStream, ImageFormat.Png);
        byte[] png = pngStream.ToArray();

        using var fs = File.Create(outPath);
        using var bw = new BinaryWriter(fs);
        bw.Write((ushort)0); // reserved
        bw.Write((ushort)1); // ICO type
        bw.Write((ushort)1); // 1 image
        bw.Write((byte)sz);
        bw.Write((byte)sz);
        bw.Write((byte)0);
        bw.Write((byte)0);
        bw.Write((ushort)1);
        bw.Write((ushort)32);
        bw.Write(png.Length);
        bw.Write(22); // offset after 6 + 16 header
        bw.Write(png);
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
