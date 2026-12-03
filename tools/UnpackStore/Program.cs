// UnpackStore - unpack Unity Asset Store packages (.unitypackage = tar.gz of <guid>/{asset,asset.meta,pathname}) into
// %LOCALAPPDATA%\game3d\asset-cache\store\<package>\<original path>, keeping each .meta so prefab -> material -> texture
// links (GUIDs) survive. Code, scenes and shaders are skipped: typeO only wants art (models, textures, materials,
// prefabs, animations, sounds). Date: 2026-12-03 Â· used by tools\import-store.ps1.
//   dotnet run --project tools\UnpackStore -- <package.unitypackage> [<more>...]     -> unpack
//   dotnet run --project tools\UnpackStore -- --list <package.unitypackage>           -> list art paths only
using System.Formats.Tar;
using System.IO.Compression;

static class Program
{
    static readonly HashSet<string> Keep = new(StringComparer.OrdinalIgnoreCase)
    { ".fbx", ".obj", ".mtl", ".blend1", ".png", ".jpg", ".jpeg", ".tga", ".psd", ".tif", ".tiff", ".exr", ".mat", ".prefab", ".anim",
      ".controller", ".overridecontroller", ".mask", ".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac", ".txt", ".pdf", ".md" };

    static int Main(string[] args)
    {
        bool list = args.Contains("--list");
        int pv = Array.IndexOf(args, "--previews");   // --previews <dir>: save each prefab/model's preview.png as <dir>\<package>__<name>.png
        string? previewDir = pv >= 0 && pv + 1 < args.Length ? args[pv + 1] : null;
        var pkgs = args.Where((a, i) => !a.StartsWith("--") && !(pv >= 0 && i == pv + 1)).ToList();
        if (previewDir != null) { Directory.CreateDirectory(previewDir); foreach (var p in pkgs) Previews(p, previewDir); return 0; }
        if (pkgs.Count == 0) { Console.WriteLine("usage: UnpackStore [--list] <package.unitypackage>..."); return 2; }
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "game3d", "asset-cache", "store");
        int fail = 0;
        foreach (var pkg in pkgs)
        {
            try { Unpack(pkg, Path.Combine(root, Slug(Path.GetFileNameWithoutExtension(pkg))), list); }
            catch (Exception e) { Console.WriteLine($"FAIL {Path.GetFileName(pkg)}: {e.Message}"); fail++; }
        }
        return fail == 0 ? 0 : 1;
    }

    static string Slug(string s) => System.Text.RegularExpressions.Regex.Replace(new string(s.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray()), "-+", "-").Trim('-');

    static void Previews(string pkg, string dir)
    {
        var path = new Dictionary<string, string>(); var png = new Dictionary<string, byte[]>();
        using (var gz = new GZipStream(File.OpenRead(pkg), CompressionMode.Decompress))
        using (var tar = new TarReader(gz))
        {
            TarEntry? e;
            while ((e = tar.GetNextEntry()) != null)
            {
                if (e.DataStream == null) continue;
                var parts = e.Name.Replace('\\', '/').TrimStart('.', '/').Split('/');
                if (parts.Length != 2) continue;
                if (parts[1] == "pathname") { using var r = new StreamReader(e.DataStream); path[parts[0]] = r.ReadLine()?.Trim() ?? ""; }
                else if (parts[1] == "preview.png") { using var ms = new MemoryStream(); e.DataStream.CopyTo(ms); png[parts[0]] = ms.ToArray(); }
            }
        }
        int n = 0; var slug = Slug(Path.GetFileNameWithoutExtension(pkg));
        foreach (var (guid, data) in png)
        {
            if (!path.TryGetValue(guid, out var p)) continue;
            var ext = Path.GetExtension(p).ToLowerInvariant();
            if (ext != ".prefab" && ext != ".fbx") continue;
            File.WriteAllBytes(Path.Combine(dir, $"{slug}__{Path.GetFileNameWithoutExtension(p)}.png"), data); n++;
        }
        Console.WriteLine($"PREVIEWS {Path.GetFileName(pkg)}: {n}");
    }

    static void Unpack(string pkg, string dst, bool list)
    {
        // pass 1: collect per guid what the package holds (entries come in any order)
        var path = new Dictionary<string, string>(); var asset = new Dictionary<string, byte[]>(); var meta = new Dictionary<string, byte[]>();
        using (var gz = new GZipStream(File.OpenRead(pkg), CompressionMode.Decompress))
        using (var tar = new TarReader(gz))
        {
            TarEntry? e;
            while ((e = tar.GetNextEntry()) != null)
            {
                if (e.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) || e.DataStream == null) continue;
                var parts = e.Name.Replace('\\', '/').TrimStart('.', '/').Split('/');
                if (parts.Length != 2) continue;
                string guid = parts[0], kind = parts[1];
                if (kind == "pathname") { using var r = new StreamReader(e.DataStream); path[guid] = r.ReadLine()?.Trim() ?? ""; continue; }
                if (kind != "asset" && kind != "asset.meta") continue;
                using var ms = new MemoryStream(); e.DataStream.CopyTo(ms);
                (kind == "asset" ? asset : meta)[guid] = ms.ToArray();
            }
        }
        int n = 0; long bytes = 0; int skipped = 0;
        foreach (var (guid, p) in path)
        {
            if (!asset.TryGetValue(guid, out var data)) continue;   // a folder
            var ext = Path.GetExtension(p);
            if (!Keep.Contains(ext)) { skipped++; continue; }
            var rel = p.StartsWith("Assets/") ? p.Substring(7) : p;
            if (list) { Console.WriteLine($"  {data.Length / 1024,8} KB  {rel}"); n++; bytes += data.Length; continue; }
            var file = Path.Combine(dst, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, data);
            if (meta.TryGetValue(guid, out var m)) File.WriteAllBytes(file + ".meta", m);
            n++; bytes += data.Length;
        }
        Console.WriteLine($"{(list ? "LIST" : "OK  ")} {Path.GetFileName(pkg)} -> {(list ? "" : dst)}  {n} art files, {bytes / 1048576.0:N1} MB (skipped {skipped} code/scene/shader files)");
    }
}


