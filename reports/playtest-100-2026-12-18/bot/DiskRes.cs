using System;
using System.IO;
using System.Linq;
public sealed class FakeText { public string text; public string name; }
public static class DiskRes
{
    static string Root => Environment.GetEnvironmentVariable("CC_RES_DIR");
    public static FakeText Load(string path)
    {
        foreach (var ext in new[] { ".txt", ".json", ".bytes" })
        {
            var f = Path.Combine(Root, path + ext);
            if (File.Exists(f)) return new FakeText { text = File.ReadAllText(f), name = Path.GetFileName(path) };
        }
        return null;
    }
    public static FakeText[] LoadAll(string dir)
    {
        var d = Path.Combine(Root, dir);
        if (!Directory.Exists(d)) return new FakeText[0];
        return Directory.GetFiles(d).Where(f => f.EndsWith(".json") || f.EndsWith(".txt"))
            .Select(f => new FakeText { text = File.ReadAllText(f), name = Path.GetFileNameWithoutExtension(f) }).ToArray();
    }
}
