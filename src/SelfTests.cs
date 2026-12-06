// SPDX-License-Identifier: GPL-3.0-only
using System.Buffers.Binary;
using SoulsFormats;
namespace StepEffects;
internal static class SelfTests
{
    static void Assert(bool condition,string message) { if (!condition) throw new Exception(message); }
    static void Reject(System.Action test) { try { test(); } catch(InvalidDataException) { return; } throw new Exception("Expected rejection."); }
    static byte[] Fxr(int id)
    {
        byte[] b=new byte[160]; "FXR\0"u8.CopyTo(b); BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(6),5);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8),1); BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(12),id); b[159]=73; return b;
    }
    static BND4 Fixture()
    {
        var b=new BND4 { Version = "26M6P14\0" }; int i=0;
        foreach(int id in new[]{4012,4871,Effects.Footstep,Effects.Trail})
        {
            b.Files.Add(new BinderFile(Binder.FileFlags.Flag1,i++,$@"N:\test\effect\f{id:D9}.fxr",Fxr(id)));
            b.Files.Add(new BinderFile(Binder.FileFlags.Flag1,i++,$@"N:\test\resource\f{id:D9}.ffxreslist",BitConverter.GetBytes(id+100)));
        }
        b.Files.Add(new BinderFile(Binder.FileFlags.Flag1,i,@"N:\test\tex\example.tpf",new byte[]{1,2,3}));
        return b;
    }
    public static void Run()
    {
        int n=0;
        void Test(string name,System.Action fn) { fn(); Console.WriteLine("PASS: "+name); n++; }
        Test("Clone changes ID only",()=>{var original=Fxr(4012);var cloned=Effects.Clone(original,4012,Effects.Footstep);Assert(Effects.ReadId(cloned)==Effects.Footstep && Effects.ReadId(original)==4012,"ID mismatch");Assert(original.AsSpan(0,12).SequenceEqual(cloned.AsSpan(0,12)) && original.AsSpan(16).SequenceEqual(cloned.AsSpan(16)),"Unexpected bytes changed");});
        Test("Plan clones both effects and resource lists, source and unrelated bytes preserved",()=>{var b=Fixture();var before=b.Files.Select(f=>(byte[])f.Bytes.Clone()).ToArray();var p=Effects.Plan(b,4012,4871);Assert(p.Count==4,"Wrong plan size");Effects.Apply(b,p);for(int i=0;i<b.Files.Count;i++)if(!p.ContainsKey(i))Assert(b.Files[i].Bytes.SequenceEqual(before[i]),"Original modified");Assert(b.Files[5].Bytes.SequenceEqual(before[1])&&b.Files[7].Bytes.SequenceEqual(before[3]),"Wrong resource lists");});
        Test("Same original can feed both reserved IDs",()=>{var b=Fixture();Effects.Apply(b,Effects.Plan(b,4012,4012));Assert(Effects.ReadId(b.Files[4].Bytes)==Effects.Footstep && Effects.ReadId(b.Files[6].Bytes)==Effects.Trail,"Invalid IDs");});
        Test("Repeated application is a no-op",()=>{var b=Fixture();Effects.Apply(b,Effects.Plan(b,4012,4871));Assert(!Effects.Changed(b,Effects.Plan(b,4012,4871)),"Not idempotent");});
        Test("Missing original refused",()=>Reject(()=>Effects.Plan(Fixture(),777,4871)));
        Test("Reserved original refused",()=>Reject(()=>Effects.Plan(Fixture(),Effects.Footstep,4871)));
        Test("Invalid header refused",()=>Reject(()=>Effects.Clone(new byte[160],4012,Effects.Footstep)));
        Test("Missing resource list refused",()=>{var b=Fixture();b.Files.RemoveAt(1);Reject(()=>Effects.Plan(b,4012,4871));});
        Test("Duplicate source refused",()=>{var b=Fixture();b.Files.Add(b.Files[0]);Reject(()=>Effects.Plan(b,4012,4871));});
        Test("INI validates values and duplicate keys",()=>{var s=Settings.Parse(new[]{"[Effects]","Footstep = 4012","FootworkTrail = 4871"});Assert(s.ReadEffect("Footstep")==4012,"Wrong value");Reject(()=>Settings.Parse(new[]{"[Effects]","Footstep=1","Footstep=2"}));Reject(()=>Settings.Parse(new[]{"[Effects]","Footstep=900000000"}).ReadEffect("Footstep"));});
        Test("Uncompressed BND4 write/read round trip",()=>{var b=Fixture();Effects.Apply(b,Effects.Plan(b,4012,4871));Effects.Verify(b,BND4.Read(b.Write()));});
        Test("Verification rejects changed unrelated member",()=>{var b=Fixture();var c=Fixture();c.Files[^1].Bytes[0]=99;Reject(()=>Effects.Verify(b,c));});
        Test("Timestamp padding is harmless",()=>{var b=Fixture();var c=Fixture();c.Version=b.Version.TrimEnd('\0');Effects.Verify(b,c);});
        Test("Verification rejects changed timestamp",()=>{var b=Fixture();var c=Fixture();c.Version="26M6P15";Reject(()=>Effects.Verify(b,c));});
        Test("Verification rejects changed binder header",()=>{var b=Fixture();var c=Fixture();c.Unk04=!b.Unk04;Reject(()=>Effects.Verify(b,c));});
        Console.WriteLine($"{n} tests passed. Real DCX/Oodle and game validation still required.");
    }
}
