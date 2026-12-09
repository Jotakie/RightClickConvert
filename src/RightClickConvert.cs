// RightClickConvert - converts files using only what ships with Windows:
//   images -> WIC (via WPF), image -> PDF -> "Microsoft Print to PDF",
//   audio/video -> Media Foundation (via WinRT MediaTranscoder).
// Usage: RightClickConvert.exe <format> <file> [file ...]
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    static void Msg(string text) { MessageBoxW(IntPtr.Zero, text, "RightClickConvert", 0x10); }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Msg("Usage: RightClickConvert.exe <format> <file> [file ...]\n\nFormats: png jpg bmp gif tiff ico pdf mp3 wav m4a wma flac mp4 wmv");
            return 1;
        }

        string fmt = args[0].ToLowerInvariant().TrimStart('.');
        if (fmt == "jpeg") fmt = "jpg";
        if (fmt == "tif") fmt = "tiff";

        var errors = new List<string>();
        for (int i = 1; i < args.Length; i++)
        {
            try { ConvertFile(args[i], fmt); }
            catch (Exception ex)
            {
                while (ex is AggregateException && ex.InnerException != null) ex = ex.InnerException;
                errors.Add(Path.GetFileName(args[i]) + ": " + ex.Message);
            }
        }

        if (errors.Count > 0)
        {
            Msg("Could not convert:\n\n" + string.Join("\n", errors.ToArray()));
            return 2;
        }
        return 0;
    }

    static readonly string[] MediaFormats = { "mp3", "wav", "m4a", "wma", "flac", "mp4", "wmv" };

    static void ConvertFile(string path, string fmt)
    {
        path = Path.GetFullPath(path);
        string outPath = UniquePath(Path.ChangeExtension(path, fmt));

        if (Array.IndexOf(MediaFormats, fmt) >= 0) { Transcode(path, outPath, fmt); return; }

        BitmapSource img = Load(path);
        if (fmt == "ico") { WriteIco(img, outPath); return; }
        if (fmt == "pdf") { WritePdf(img, outPath); return; }

        BitmapEncoder enc;
        switch (fmt)
        {
            case "png": enc = new PngBitmapEncoder(); break;
            case "jpg": enc = new JpegBitmapEncoder { QualityLevel = 92 }; img = FlattenOnWhite(img); break;
            case "bmp": enc = new BmpBitmapEncoder(); img = FlattenOnWhite(img); break;
            case "gif": enc = new GifBitmapEncoder(); break;
            case "tiff": enc = new TiffBitmapEncoder(); break;
            default: throw new ArgumentException("Unknown output format '" + fmt + "'");
        }
        enc.Frames.Add(BitmapFrame.Create(img));
        using (var fs = File.Create(outPath)) enc.Save(fs);
    }

    // Decode with WIC (supports PNG/JPG/BMP/GIF/TIFF/ICO, plus WebP/HEIC if their codecs are installed).
    // For multi-frame files (ICO, TIFF) the largest frame is used.
    static BitmapSource Load(string path)
    {
        using (var fs = File.OpenRead(path))
        {
            var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapFrame best = dec.Frames[0];
            foreach (var f in dec.Frames)
                if ((long)f.PixelWidth * f.PixelHeight > (long)best.PixelWidth * best.PixelHeight) best = f;

            var wb = new WriteableBitmap(new FormatConvertedBitmap(best, PixelFormats.Bgra32, null, 0));
            wb.Freeze();
            return wb;
        }
    }

    static byte[] Pixels(BitmapSource src)
    {
        var px = new byte[src.PixelWidth * src.PixelHeight * 4];
        src.CopyPixels(px, src.PixelWidth * 4, 0);
        return px;
    }

    // Formats without transparency would otherwise turn transparent areas black.
    static BitmapSource FlattenOnWhite(BitmapSource src)
    {
        int w = src.PixelWidth, h = src.PixelHeight;
        byte[] px = Pixels(src);
        for (int i = 0; i < px.Length; i += 4)
        {
            int a = px[i + 3];
            for (int c = 0; c < 3; c++) px[i + c] = (byte)((px[i + c] * a + 255 * (255 - a)) / 255);
            px[i + 3] = 255;
        }
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
    }

    // Center the image on a transparent square canvas so icons aren't stretched.
    static BitmapSource Square(BitmapSource src)
    {
        int w = src.PixelWidth, h = src.PixelHeight, n = Math.Max(w, h);
        if (w == h) return src;
        byte[] inPx = Pixels(src);
        var outPx = new byte[n * n * 4];
        int ox = (n - w) / 2, oy = (n - h) / 2;
        for (int y = 0; y < h; y++)
            Buffer.BlockCopy(inPx, y * w * 4, outPx, ((y + oy) * n + ox) * 4, w * 4);
        return BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, outPx, n * 4);
    }

    static BitmapSource Resize(BitmapSource src, int size)
    {
        if (src.PixelWidth == size) return src;
        double s = (double)size / src.PixelWidth;
        BitmapSource r = new TransformedBitmap(src, new ScaleTransform(s, s));
        if (r.PixelWidth != size) // guard against rounding
            r = new CroppedBitmap(r, new System.Windows.Int32Rect(0, 0, Math.Min(size, r.PixelWidth), Math.Min(size, r.PixelHeight)));
        return r;
    }

    // Multi-size ICO with PNG-compressed entries (supported since Windows Vista).
    static void WriteIco(BitmapSource img, string outPath)
    {
        BitmapSource sq = Square(img);
        int n = sq.PixelWidth;
        if (n > 256) { sq = Resize(sq, 256); n = 256; }

        var sizes = new List<int>();
        foreach (int s in new[] { 256, 128, 64, 48, 32, 24, 16 })
            if (s <= n || s == 16) sizes.Add(s);

        var pngs = new List<byte[]>();
        foreach (int s in sizes)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Resize(sq, s)));
            using (var ms = new MemoryStream()) { enc.Save(ms); pngs.Add(ms.ToArray()); }
        }

        using (var bw = new BinaryWriter(File.Create(outPath)))
        {
            bw.Write((short)0); bw.Write((short)1); bw.Write((short)sizes.Count);
            int offset = 6 + 16 * sizes.Count;
            for (int i = 0; i < sizes.Count; i++)
            {
                byte d = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                bw.Write(d); bw.Write(d); bw.Write((byte)0); bw.Write((byte)0);
                bw.Write((short)1); bw.Write((short)32);
                bw.Write(pngs[i].Length); bw.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (var p in pngs) bw.Write(p);
        }
    }

    // ---------- Image -> PDF (Microsoft Print to PDF, built into Windows 10/11) ----------
    static void WritePdf(BitmapSource img, string outPath)
    {
        const string printer = "Microsoft Print to PDF";
        bool found = false;
        foreach (string p in System.Drawing.Printing.PrinterSettings.InstalledPrinters) if (p == printer) found = true;
        if (!found) throw new Exception("'Microsoft Print to PDF' is not enabled in Windows Features.");

        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(img));
        using (var ms = new MemoryStream())
        {
            enc.Save(ms);
            ms.Position = 0;
            using (var bmp = System.Drawing.Image.FromStream(ms))
            using (var doc = new System.Drawing.Printing.PrintDocument())
            {
                doc.PrintController = new System.Drawing.Printing.StandardPrintController(); // no dialog
                doc.PrinterSettings.PrinterName = printer;
                doc.PrinterSettings.PrintToFile = true;
                doc.PrinterSettings.PrintFileName = outPath;
                doc.DocumentName = Path.GetFileNameWithoutExtension(outPath);
                doc.DefaultPageSettings.Landscape = bmp.Width > bmp.Height;
                doc.PrintPage += (s, e) =>
                {
                    var area = e.MarginBounds;
                    double scale = Math.Min((double)area.Width / bmp.Width, (double)area.Height / bmp.Height);
                    int w = (int)(bmp.Width * scale), h = (int)(bmp.Height * scale);
                    e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    e.Graphics.DrawImage(bmp, area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
                };
                doc.Print();
            }
        }
        for (int i = 0; i < 50 && !File.Exists(outPath); i++) Thread.Sleep(100); // spooler writes async
    }

    // ---------- Audio / video (Windows Media Foundation) ----------
    static MediaEncodingProfile Profile(string fmt)
    {
        switch (fmt)
        {
            case "mp3": return MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High);
            case "wav": return MediaEncodingProfile.CreateWav(AudioEncodingQuality.High);
            case "m4a": return MediaEncodingProfile.CreateM4a(AudioEncodingQuality.High);
            case "wma": return MediaEncodingProfile.CreateWma(AudioEncodingQuality.High);
            case "flac": return MediaEncodingProfile.CreateFlac(AudioEncodingQuality.High);
            case "mp4": return MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Auto);
            case "wmv": return MediaEncodingProfile.CreateWmv(VideoEncodingQuality.Auto);
        }
        throw new ArgumentException("Unknown output format '" + fmt + "'");
    }

    // Block until a WinRT async call finishes. (AsTask() would need the Windows SDK's Windows.winmd.)
    static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
    {
        using (var done = new ManualResetEvent(false))
        {
            op.Completed = (a, s) => done.Set();
            done.WaitOne();
            return op.GetResults(); // throws if the operation failed
        }
    }

    static void Wait(Windows.Foundation.IAsyncAction op)
    {
        using (var done = new ManualResetEvent(false))
        {
            op.Completed = (a, s) => done.Set();
            done.WaitOne();
            op.GetResults();
        }
    }

    static void Wait<TP>(Windows.Foundation.IAsyncActionWithProgress<TP> op)
    {
        using (var done = new ManualResetEvent(false))
        {
            op.Completed = (a, s) => done.Set();
            done.WaitOne();
            op.GetResults();
        }
    }

    // "Auto" video quality fails for some sources, so fall back to the source's own size/frame rate,
    // then to fixed HD presets.
    static IEnumerable<MediaEncodingProfile> Profiles(string fmt, StorageFile src)
    {
        yield return Profile(fmt);
        if (fmt != "mp4" && fmt != "wmv") yield break;

        MediaEncodingProfile fromSrc = null;
        try { fromSrc = Wait(MediaEncodingProfile.CreateFromFileAsync(src)); } catch { }
        if (fromSrc != null && fromSrc.Video != null && fromSrc.Video.Width > 0)
        {
            var p = Profile(fmt);
            p.Video.Width = fromSrc.Video.Width & ~1u;    // encoders want even sizes
            p.Video.Height = fromSrc.Video.Height & ~1u;
            if (fromSrc.Video.FrameRate.Numerator > 0)
            {
                p.Video.FrameRate.Numerator = fromSrc.Video.FrameRate.Numerator;
                p.Video.FrameRate.Denominator = fromSrc.Video.FrameRate.Denominator;
            }
            p.Video.Bitrate = (uint)Math.Max(2000000, Math.Min(20000000, (long)p.Video.Width * p.Video.Height * 8));
            yield return p;
        }
        foreach (var q in new[] { VideoEncodingQuality.HD1080p, VideoEncodingQuality.HD720p, VideoEncodingQuality.Vga })
            yield return fmt == "mp4" ? MediaEncodingProfile.CreateMp4(q) : MediaEncodingProfile.CreateWmv(q);
    }

    static void Transcode(string path, string outPath, string fmt)
    {
        RunWithProgress("Converting " + Path.GetFileName(path) + " to " + fmt.ToUpperInvariant(), report =>
        {
            var src = Wait(StorageFile.GetFileFromPathAsync(path));
            var folder = Wait(StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(outPath)));
            var dst = Wait(folder.CreateFileAsync(Path.GetFileName(outPath), CreationCollisionOption.GenerateUniqueName));
            try
            {
                PrepareTranscodeResult prep = null;
                foreach (var profile in Profiles(fmt, src))
                {
                    prep = Wait(new MediaTranscoder().PrepareFileTranscodeAsync(src, dst, profile));
                    if (prep.CanTranscode) break;
                }
                if (!prep.CanTranscode)
                    throw new Exception("Windows can't convert this file (" + prep.FailureReason + "). A codec may be missing.");
                var op = prep.TranscodeAsync();
                op.Progress = (a, pct) => report(pct);
                Wait(op);
            }
            catch
            {
                try { Wait(dst.DeleteAsync()); } catch { }
                throw;
            }
        });
    }

    // Small progress window; the work runs on a background thread.
    static void RunWithProgress(string title, Action<Action<double>> work)
    {
        var form = new Form
        {
            Text = title, Width = 440, Height = 90, ShowIcon = false, MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen
        };
        var bar = new ProgressBar { Left = 12, Top = 12, Width = 400, Height = 24, Maximum = 1000 };
        form.Controls.Add(bar);

        Exception error = null;
        bool done = false;
        form.Shown += (s, e) =>
        {
            var t = new Thread(() =>
            {
                try { work(pct => form.BeginInvoke((Action)(() => bar.Value = Math.Max(0, Math.Min(1000, (int)(pct * 10)))))); }
                catch (Exception ex) { error = ex; }
                done = true;
                form.BeginInvoke((Action)form.Close);
            });
            t.IsBackground = true;
            t.Start();
        };
        Application.Run(form);
        if (error != null) throw error;
        if (!done) throw new Exception("Cancelled.");
    }

    static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path), name = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
        for (int i = 1; ; i++)
        {
            string p = Path.Combine(dir, name + " (" + i + ")" + ext);
            if (!File.Exists(p)) return p;
        }
    }
}
