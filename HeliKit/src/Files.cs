using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using BepInEx;

namespace HeliKit
{
    /// <summary>
    /// The mod's models, paint and sounds. They are attached to the end of its own DLL (HeliKit\tools\pack.py) and read from there one at a time, so that one file is the whole mod. They are
    /// not resources inside it: the loader keeps a DLL's contents in memory, once more for every hot reload. A DLL without them reads the folder BepInEx\config\(Heli.Folder) instead.
    /// End of the file: the list, then where it starts (8 bytes), how long it is (4) and the mark (8).
    /// </summary>
    internal static class Files
    {
        /// <summary>Exactly 8 ASCII characters, each mod its own: set beside Heli.Key, before anything is read. Another mod made with this kit may lie in the same folder.</summary>
        internal static string Mark;

        private struct Entry { internal long At; internal int Packed, Size; internal bool Deflated; }
        private sealed class Pack { internal string Path, Version, Mark; internal DateTime Written; internal long Length; internal Dictionary<string, Entry> List; }

        private static readonly object gate = new object();
        private static Pack pack; private static bool looked;

        internal static string Folder => Path.Combine(Paths.ConfigPath, string.IsNullOrEmpty(Heli.Folder) ? throw new InvalidOperationException("Heli.Key is not set") : Heli.Folder);

        /// <summary>Where the files come from, for the log.</summary>
        internal static string From { get { Pack p = Now(); return p != null ? Path.GetFileName(p.Path) : Folder; } }

        internal static bool Has(string name) { if (!Borrowed.Can(name) || name.EndsWith(".x40t", StringComparison.Ordinal) && Borrowed.Makes(name.Substring(0, name.Length - 5))) return Borrowed.Can(name); Pack p = Now(); return p != null ? p.List.ContainsKey(name) : File.Exists(Path.Combine(Folder, name)); }

        /// <summary>The names that start and end like this, in the same order from either place.</summary>
        internal static string[] Named(string start, string end)
        {
            Pack p = Now(); IEnumerable<string> all = p != null ? p.List.Keys : Directory.Exists(Folder) ? Directory.GetFiles(Folder).Select(Path.GetFileName) : Enumerable.Empty<string>();
            return all.Where(n => n.StartsWith(start, StringComparison.Ordinal) && n.EndsWith(end, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        internal static byte[] Read(string name)
        {
            using Stream s = Open(name, out int size); var b = new byte[size]; int at = 0;
            while (at < size) { int n = s.Read(b, at, size - at); if (n <= 0) throw new EndOfStreamException(name + " is cut short in " + From); at += n; }
            return Borrowed.Cook(b, name);
        }

        internal static string[] Lines(string name) => Encoding.UTF8.GetString(Read(name)).TrimStart('\uFEFF').Split('\n').Select(l => l.TrimEnd('\r')).ToArray();

        /// <summary>For reading once from front to back; the caller closes it.</summary>
        internal static Stream Open(string name, out int size)
        {
            Pack p = Now(); if (p == null) { FileStream f = File.OpenRead(Path.Combine(Folder, name)); size = (int)f.Length; return f; }
            if (!p.List.TryGetValue(name, out Entry e)) throw new FileNotFoundException(name + " is not in " + p.Path);
            FileStream d = Share(p.Path); size = e.Size; d.Position = e.At; return e.Deflated ? (Stream)new DeflateStream(d, CompressionMode.Decompress) : d;
        }

        // Others may replace or delete the DLL meanwhile: the next build is copied over it while the game runs.
        private static FileStream Share(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);

        private static Pack Now()
        {
            if (Mark == null || Mark.Length != 8 || Mark.Any(c => c < 32 || c > 126)) throw new InvalidOperationException("Files.Mark must be exactly 8 ASCII characters, as given to pack.py");
            lock (gate)
            {
                if (pack != null)
                {
                    var f = new FileInfo(pack.Path); if (pack.Mark == Mark && f.Exists && f.Length == pack.Length && f.LastWriteTimeUtc == pack.Written) return pack;
                    looked = false;
                }
                if (looked) return pack;
                pack = Find(); looked = true; return pack;
            }
        }

        private static Pack Find()
        {
            string mine = typeof(Files).Assembly.GetName().Version.ToString(3), here = null; try { here = typeof(Files).Assembly.Location; } catch (NotSupportedException) { }
            if (!string.IsNullOrEmpty(here) && Look(here) is Pack own) return own;
            // The hot loader hands over bytes, not a path: look for the file, under whatever name it has.
            var found = new List<Pack>();
            foreach (string folder in new[] { Path.Combine(Paths.BepInExRootPath, "scripts"), Paths.PluginPath })
                if (Directory.Exists(folder)) foreach (string dll in Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories)) if (Look(dll) is Pack p) found.Add(p);
            return found.OrderByDescending(p => p.Version == mine).ThenByDescending(p => p.Written).FirstOrDefault();
        }

        private static Pack Look(string dll)
        {
            try
            {
                var f = new FileInfo(dll); if (!f.Exists || f.Length < 1024) return null;
                using FileStream s = Share(dll); using var r = new BinaryReader(s, Encoding.UTF8); long length = s.Length;
                s.Position = length - 20; long at = r.ReadInt64(); int size = r.ReadInt32(); if (Encoding.ASCII.GetString(r.ReadBytes(8)) != Mark || at <= 0 || size < 0 || at + size + 20 != length) return null;
                s.Position = at; var p = new Pack { Path = dll, Mark = Mark, Length = length, Written = f.LastWriteTimeUtc, Version = r.ReadString(), List = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase) };
                for (int n = r.ReadInt32(); n > 0; n--) { string name = r.ReadString(); p.List[name] = new Entry { At = r.ReadInt64(), Packed = r.ReadInt32(), Size = r.ReadInt32(), Deflated = r.ReadBoolean() }; }
                return p;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
