using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace Relay.Core;

// Offline adapter for closed, copied libraries. Never follow paths embedded in XML.
// No restarting or trusting partial bytes until transport identity is established.
public sealed record LegacyEntry(string Id, string Name, string Status, string Queue, long Length,
                                 int Parts, long ObservedBytes);
public sealed record LegacySnapshot(IReadOnlyList<LegacyEntry> Items, int Archived,
                                    IReadOnlyDictionary<string,string> Digests)
{
    private static string Digest(string file)
    {
        using var source = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(source));
    }

    static void CheckNode(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Linked storage requires manual review.");
    }

    // source is an isolated library copy with its piece directories placed beside
    // library.xml by the caller. Missing external destinations are never searched.
    public static LegacySnapshot Stage(string source, string newDirectory)
    {
        CheckNode(source);
        var xml = Path.Combine(source, "library.xml");
        CheckNode(xml);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null, MaxCharactersInDocument = 64 * 1024 * 1024 };
        using var input = File.OpenRead(xml);
        using var reader = XmlReader.Create(input, settings);
        var root = XDocument.Load(reader).Root;
        if (root?.Name != "Library" || root.Element("Items") is not XElement jobs)
            throw new InvalidDataException("Unrecognized library.");
        var ids = new HashSet<Guid>();
        var entries = new List<LegacyEntry>();
        var files = new List<string>{"library.xml"};
        foreach (var job in jobs.Elements())
        {
            string Get(string key) => job.Element(key)?.Value ?? throw new InvalidDataException("Incomplete job.");
            string id = Get("Id");
            if (job.Name != "Job" || !Guid.TryParseExact(id,"N",out var guid) || !ids.Add(guid) ||
                !int.TryParse(Get("Parts"), out int parts) || parts is < 0 or > 256 ||
                !long.TryParse(Get("Total"), out long length) || length < -1 ||
                !long.TryParse(Get("Done"), out long done) || done < 0)
                throw new InvalidDataException("Invalid job metadata.");
            long observed = 0;
            if (Get("State") != "Completed")
            {
                string sub = ".relay-" + id;
                string dir = Path.Combine(source,sub);
                if (Directory.Exists(dir))
                {
                    CheckNode(dir);
                    foreach (var item in Directory.EnumerateFileSystemEntries(dir))
                    {
                        CheckNode(item);
                        string name = Path.GetFileName(item);
                        if (!int.TryParse(Path.GetFileNameWithoutExtension(name), out int part) ||
                            part < 0 || part >= parts || name != part + ".part" || length < 0)
                            throw new InvalidDataException("Unrecognized partial data. Original retained.");
                        long extent = new FileInfo(item).Length;
                        long Boundary(int n) => length / parts * n + length % parts * n / parts;
                        if (extent > Boundary(part+1)-Boundary(part))
                            throw new InvalidDataException("Partial exceeds its range.");
                        observed = checked(observed + extent);
                        files.Add(Path.Combine(sub,name));
                    }
                }
                if (observed < done) throw new InvalidDataException("Partial data is missing.");
            }
            entries.Add(new(id,Get("Name"),Get("State"),Get("Group"),length,parts,observed));
        }
        var dest = Path.GetFullPath(newDirectory);
        if (Path.Exists(dest)) throw new IOException("A snapshot already exists.");
        string stage = dest + "." + Guid.NewGuid().ToString("N") + ".pending";
        Directory.CreateDirectory(stage);
        var hashes = new Dictionary<string,string>();
        // A failure leaves only an uncommitted staging directory. Never recursively
        // remove a caller's directory. The lab uses a disposable isolated root.
        foreach (var relative in files)
        {
            string original = Path.Combine(source,relative);
            string copy = Path.Combine(stage,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            string expected = Digest(original);
            File.Copy(original,copy,false);
            if (Digest(copy)!=expected || Digest(original)!=expected)
                throw new IOException("Input changed while staging.");
            hashes.Add(relative,expected);
        }
        var result = new LegacySnapshot(entries.AsReadOnly(),root.Element("History")?.Elements().Count()??0,hashes);
        // No source URLs or proxy data in the manifest. Original XML stays private.
        File.WriteAllText(Path.Combine(stage,"manifest.json"),JsonSerializer.Serialize(hashes));
        Directory.Move(stage,dest);
        return result;
    }
}
