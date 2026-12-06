// SPDX-License-Identifier: GPL-3.0-only
using System.Buffers.Binary;
using System.Globalization;
using System.Text.RegularExpressions;
using SoulsFormats;

namespace StepEffects;

internal static class Effects
{
    public const int Footstep = 900000000, Trail = 900000001;
    private static readonly Regex NamePattern = new(@"^f?(\d{1,9})\.(fxr|ffxlist|ffxreslist)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static bool Reserved(int id) => id is Footstep or Trail;
    public static int ReadId(byte[] data)
    {
        if (data.Length < 112 || !data.AsSpan(0,4).SequenceEqual("FXR\0"u8))
            throw new InvalidDataException("Not a supported raw FXR3 member.");
        var version = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6));
        int id = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(12));
        if (BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4)) != 0 || version is not (4 or 5) ||
            BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8)) != 1 || id < 0 || (version == 5 && data.Length < 144))
            throw new InvalidDataException("Unsupported or truncated FXR3 header.");
        return id;
    }
    public static byte[] Clone(byte[] source, int sourceId, int targetId)
    {
        if (Reserved(sourceId) || !Reserved(targetId) || ReadId(source) != sourceId)
            throw new InvalidDataException($"Invalid clone {sourceId} -> {targetId} (check internal FXR ID).");
        var result = (byte[])source.Clone();
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(12), targetId);
        return result;
    }
    public static string Leaf(string name) => name.Replace('\\','/').Split('/')[^1];
    private static string Parent(string name) { var n = name.Replace('\\','/'); return n[..(n.LastIndexOf('/') + 1)]; }
    public sealed record Pair(int Fx, int Resource);
    public sealed class Index
    {
        private readonly BND4 bnd;
        private readonly Dictionary<(int,string), List<int>> entries = new();
        public Index(BND4 binder)
        {
            bnd = binder;
            for (int i=0;i<bnd.Files.Count;i++)
            {
                var m = NamePattern.Match(Leaf(bnd.Files[i].Name ?? ""));
                if (!m.Success) continue;
                var key = (int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture), m.Groups[2].Value.ToLowerInvariant());
                if (!entries.TryGetValue(key,out var list)) entries[key] = list = new();
                list.Add(i);
            }
        }
        private List<int> Get(int id,string ext) => entries.TryGetValue((id,ext),out var list) ? list : new();
        public IEnumerable<int> Ids => entries.Keys.Where(k=>k.Item2=="fxr").Select(k=>k.Item1).Distinct().OrderBy(x=>x);
        public Pair Find(int id)
        {
            var fx = Get(id,"fxr"); var rs = Get(id,"ffxlist").Concat(Get(id,"ffxreslist")).ToList();
            if (fx.Count!=1 || rs.Count!=1) throw new InvalidDataException($"FXR {id}: expected one FXR and one resource list; found {fx.Count} and {rs.Count}.");
            if (ReadId(bnd.Files[fx[0]].Bytes)!=id) throw new InvalidDataException($"FXR {id}: internal ID does not match member name.");
            return new Pair(fx[0],rs[0]);
        }
        public void CheckLayout(Pair source, Pair target)
        {
            string sf=bnd.Files[source.Fx].Name, tf=bnd.Files[target.Fx].Name;
            string sr=bnd.Files[source.Resource].Name, tr=bnd.Files[target.Resource].Name;
            if (!Parent(sf).Equals(Parent(tf),StringComparison.OrdinalIgnoreCase) ||
                !Parent(sr).Equals(Parent(tr),StringComparison.OrdinalIgnoreCase) ||
                !Path.GetExtension(sr).Equals(Path.GetExtension(tr),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Source and target member directories or resource-list formats differ.");
        }
    }
    public static Dictionary<int,byte[]> Plan(BND4 bnd, int foot, int trail)
    {
        var index = new Index(bnd);
        var changes = new Dictionary<int,byte[]>();
        foreach (var (sourceId,targetId) in new[]{(foot,Footstep),(trail,Trail)})
        {
            if (Reserved(sourceId)) throw new InvalidDataException("Choose an original effect, not a reserved clone.");
            var source=index.Find(sourceId); var target=index.Find(targetId);
            index.CheckLayout(source,target);
            changes.Add(target.Fx,Clone(bnd.Files[source.Fx].Bytes,sourceId,targetId));
            changes.Add(target.Resource,(byte[])bnd.Files[source.Resource].Bytes.Clone());
        }
        return changes;
    }
    public static bool Changed(BND4 bnd, Dictionary<int,byte[]> plan) => plan.Any(p=>!bnd.Files[p.Key].Bytes.AsSpan().SequenceEqual(p.Value));
    public static void Apply(BND4 bnd, Dictionary<int,byte[]> plan)
    { foreach (var p in plan) bnd.Files[p.Key].Bytes=p.Value; }
    public static void Verify(BND4 expected, BND4 actual)
    {
        // A newly constructed BND4 can have a NUL-padded timestamp; ReadFixStr
        // returns the logical string. Ignore only trailing NUL padding.
        static string Display(object? value) => (value?.ToString() ?? "<null>").Replace("\0", "\\0");
        static void Check(string field, object? a, object? b)
        {
            if (!Equals(a, b))
                throw new InvalidDataException($"Repacked binder {field} changed: expected '{Display(a)}', got '{Display(b)}'.");
        }
        Check("member count", expected.Files.Count, actual.Files.Count);
        Check("Version", expected.Version?.TrimEnd('\0'), actual.Version?.TrimEnd('\0'));
        Check("Format", expected.Format, actual.Format);
        Check("Unk04", expected.Unk04, actual.Unk04);
        Check("Unk05", expected.Unk05, actual.Unk05);
        Check("BigEndian", expected.BigEndian, actual.BigEndian);
        Check("BitBigEndian", expected.BitBigEndian, actual.BitBigEndian);
        Check("Unicode", expected.Unicode, actual.Unicode);
        Check("Extended", expected.Extended, actual.Extended);
        for (int i=0;i<expected.Files.Count;i++)
        {
            var a=expected.Files[i]; var b=actual.Files[i];
            if (a.ID!=b.ID || a.Flags!=b.Flags || a.Name!=b.Name || !a.Bytes.AsSpan().SequenceEqual(b.Bytes))
                throw new InvalidDataException($"Repacked binder differs at member {i}: {a.Name}");
        }
    }
}
