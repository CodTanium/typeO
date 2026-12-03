// typeO setup (2026-12-03, owner: "package the game and make a setup.exe so I can share the demo").
// setup.exe = this program + the zipped game appended + an 8-byte length + the marker "TYPEOPK1" (tools\make-setup.ps1).
// Install per user (no admin): %LOCALAPPDATA%\Programs\typeO, Desktop + Start-menu shortcut, an "Apps & features"
// entry, and uninstall.exe (a copy of the stub without the game). Run with --uninstall to remove it again.
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

static class Program
{
    const string Name = "typeO", Publisher = "CodTanium", Marker = "TYPEOPK1";
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name);
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\typeO";

    static int Main(string[] args)
    {
        Console.Title = "typeO setup";
        try
        {
            if (args.Contains("--uninstall")) return Uninstall(args.Contains("--quiet"));
            return Install(args.Contains("--quiet"));
        }
        catch (Exception e) { Console.WriteLine("\nSetup failed: " + e.Message); Pause(false); return 1; }
    }

    static int Install(bool quiet)
    {
        Console.WriteLine("typeO - dark isometric action RPG (demo)\n");
        string self = Environment.ProcessPath!;
        using var fs = File.OpenRead(self);
        // trailer: [zip][length:8][marker:8]
        fs.Seek(-16, SeekOrigin.End);
        var tail = new byte[16]; fs.ReadExactly(tail);
        if (Encoding.ASCII.GetString(tail, 8, 8) != Marker) { Console.WriteLine("This setup has no game inside (build it with tools\\make-setup.ps1)."); Pause(quiet); return 2; }
        long len = BitConverter.ToInt64(tail, 0), start = fs.Length - 16 - len;
        Console.WriteLine($"Installing to {Dir}");
        if (Directory.Exists(Dir)) Directory.Delete(Dir, true);   // our own folder from an earlier install: replace it
        Directory.CreateDirectory(Dir);
        using (var part = new SubStream(fs, start, len))
        using (var zip = new ZipArchive(part, ZipArchiveMode.Read))
        {
            int n = 0, total = zip.Entries.Count;
            foreach (var e in zip.Entries)
            {
                var to = Path.GetFullPath(Path.Combine(Dir, e.FullName));
                if (!to.StartsWith(Dir, StringComparison.OrdinalIgnoreCase)) continue;   // never write outside the folder
                if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(to); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                e.ExtractToFile(to, true);
                if (++n % 10 == 0 || n == total) Console.Write($"\r  {n}/{total} files");
            }
        }
        Console.WriteLine();
        // uninstaller = this stub without the game
        var un = Path.Combine(Dir, "uninstall.exe");
        using (var o = File.Create(un)) { fs.Seek(0, SeekOrigin.Begin); CopyN(fs, o, start); }
        string exe = Path.Combine(Dir, "typeO.exe");
        Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "typeO.lnk"), exe);
        var menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "typeO");
        Directory.CreateDirectory(menu);
        Shortcut(Path.Combine(menu, "typeO.lnk"), exe);
        Shortcut(Path.Combine(menu, "Uninstall typeO.lnk"), un, "--uninstall");
        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", "typeO (demo)"); k.SetValue("Publisher", Publisher); k.SetValue("DisplayIcon", exe);
            k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", $"\"{un}\" --uninstall"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
            k.SetValue("EstimatedSize", (int)(Directory.GetFiles(Dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1024));
        }
        Console.WriteLine("\nDone. Start typeO from the desktop shortcut.");
        if (!quiet)
        {
            Console.Write("Start now? [Y/n] ");
            var a = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(a) || a.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase)) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Dir });
        }
        return 0;
    }

    static int Uninstall(bool quiet)
    {
        if (!quiet) { Console.Write("Remove typeO and its shortcuts? [y/N] "); var a = Console.ReadLine(); if (a == null || !a.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase)) return 0; }
        foreach (var lnk in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "typeO.lnk") }) if (File.Exists(lnk)) File.Delete(lnk);
        var menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "typeO"); if (Directory.Exists(menu)) Directory.Delete(menu, true);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        // the running uninstall.exe sits inside the folder: let cmd remove the folder after we exit
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{Dir}\"") { CreateNoWindow = true, UseShellExecute = false });
        Console.WriteLine("typeO removed (save games in %LOCALAPPDATA%\\typeO are kept).");
        Pause(quiet); return 0;
    }

    static void CopyN(Stream s, Stream o, long n) { var buf = new byte[1 << 20]; while (n > 0) { int r = s.Read(buf, 0, (int)Math.Min(buf.Length, n)); if (r <= 0) break; o.Write(buf, 0, r); n -= r; } }
    static void Pause(bool quiet) { if (!quiet) { Console.Write("Press Enter to close."); Console.ReadLine(); } }

    /// <summary>.lnk via the Windows Script Host COM object (part of Windows).</summary>
    static void Shortcut(string lnk, string target, string args = "")
    {
        var t = Type.GetTypeFromProgID("WScript.Shell"); if (t == null) return;
        dynamic sh = Activator.CreateInstance(t)!;
        dynamic s = sh.CreateShortcut(lnk);
        s.TargetPath = target; s.Arguments = args; s.WorkingDirectory = Path.GetDirectoryName(target); s.IconLocation = target + ",0";
        s.Save();
        Marshal.FinalReleaseComObject(s); Marshal.FinalReleaseComObject(sh);
    }
}

/// <summary>Read-only window onto part of a stream (the zip inside setup.exe).</summary>
sealed class SubStream : Stream
{
    readonly Stream _s; readonly long _start, _len; long _pos;
    public SubStream(Stream s, long start, long len) { _s = s; _start = start; _len = len; }
    public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => false;
    public override long Length => _len;
    public override long Position { get => _pos; set => _pos = value; }
    public override int Read(byte[] b, int o, int c)
    {
        if (_pos >= _len) return 0;
        _s.Seek(_start + _pos, SeekOrigin.Begin);
        int r = _s.Read(b, o, (int)Math.Min(c, _len - _pos)); _pos += r; return r;
    }
    public override long Seek(long off, SeekOrigin or) => _pos = or switch { SeekOrigin.Begin => off, SeekOrigin.Current => _pos + off, _ => _len + off };
    public override void Flush() { }
    public override void SetLength(long v) => throw new NotSupportedException();
    public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
}
