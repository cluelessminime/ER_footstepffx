// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using SoulsFormats;

namespace StepEffects;
internal static class Program
{
    private static readonly string Root=AppContext.BaseDirectory;
    private static string? logPath;
    public static void Log(string message)
    {
        Console.WriteLine(message);
        if (logPath!=null) File.AppendAllText(logPath,$"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
    }
    public static int Main(string[] args)
    {
        Console.OutputEncoding=Encoding.UTF8;
        bool pause=args.Length==0 && !Console.IsInputRedirected;
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            if (args.SequenceEqual(new[]{"--self-test"})) { SelfTests.Run(); return 0; }
            if (args.SequenceEqual(new[]{"--help"})) { Console.WriteLine("ApplyEffects.exe [--list | --check | --restore | --self-test | --no-pause]"); return 0; }
            if (args.Length>1 || (args.Length==1 && !new[]{"--list","--check","--restore","--no-pause"}.Contains(args[0])))
                throw new ArgumentException("Unknown arguments. Use --help.");
            string mode=args.FirstOrDefault()??"--no-pause";
            // FileShare.None serializes invocations; the empty lock file can safely remain.
            using var guard=new FileStream(Path.Combine(Root,".stepeffects.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            logPath=Path.Combine(Root,"STEPEFFECTS.log");
            File.WriteAllText(logPath,"");
            Log("STEPEFFECTS | 0.2.2 validation build");
            Log("----------------------------------------");
            var config=Settings.Load(Path.Combine(Root,"STEPEFFECTS.ini"));
            string archive=config.ResolveArchive(Root);
            Log("Archive: "+archive);
            if (mode!="--list" && mode!="--check" && Process.GetProcessesByName("eldenring").Length!=0)
                throw new IOException("Close Elden Ring before changing mod files.");
            GameLocator.Setup(config.GameDirectory,archive);
            if (mode=="--restore") { Restore(archive); return 0; }
            RequireDcx(archive);
            string before=Hash(archive);
            Log("Reading archive...");
            BND4 binder=BND4.Read(archive);
            Log($"Loaded {binder.Files.Count:N0} members.");
            if (mode=="--list") { WriteList(binder); return 0; }
            int foot=config.ReadEffect("Footstep"), trail=config.ReadEffect("FootworkTrail");
            Log($"Footstep: {foot} -> {Effects.Footstep}");
            Log($"Footwork trail: {trail} -> {Effects.Trail}");
            var plan=Effects.Plan(binder,foot,trail);
            bool changed=Effects.Changed(binder,plan);
            if (!changed && mode!="--check") { Log("Already up to date. No files written."); return 0; }
            Effects.Apply(binder,plan);
            string temporary=Temporary(archive);
            try
            {
                Log("Writing staged archive in original compression format...");
                binder.Write(temporary);
                VerifyCompression(archive,temporary);
                Log("Verifying all member names, IDs, flags and bytes...");
                Effects.Verify(binder,BND4.Read(temporary));
                if (before!=Hash(archive)) throw new IOException("The original archive changed during processing. No update installed.");
                if (mode=="--check") { Log("PASS: round trip verified; mod archive was not changed."); return 0; }
                string backup=NewBackup(archive);
                File.Replace(temporary,archive,backup);
                Log("Backup: "+backup);
                Log("SUCCESS — Effects updated. Launch your existing ME3 profile.");
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            return 0;
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine("ERROR: "+ex.Message);
            if (logPath!=null) { try { File.AppendAllText(logPath,ex+Environment.NewLine); } catch { } }
            Console.Error.WriteLine("Check STEPEFFECTS.log. If Oodle is missing, set GameDirectory in the INI. If replacement failed, inspect the backups folder before retrying.");
            return 1;
        }
        finally { if (pause) { Console.WriteLine("Press Enter to close."); Console.ReadLine(); } }
    }
    internal static string Hash(string path) { using var f=File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(f)); }
    private static string Temporary(string archive) => Path.Combine(Path.GetDirectoryName(archive)!,".stepeffects-"+Guid.NewGuid().ToString("N")+".tmp");
    private static byte[] Header(string path)
    {
        using var f=File.OpenRead(path); var header=new byte[0x4C]; f.ReadExactly(header); return header;
    }
    private static void RequireDcx(string path)
    { if (!Header(path).AsSpan(0,4).SequenceEqual("DCX\0"u8)) throw new InvalidDataException("Expected a DCX-compressed BND4 archive."); }
    private static void VerifyCompression(string original,string candidate)
    {
        var a=Header(original); var b=Header(candidate);
        // Sizes (0x1C..0x23) necessarily change. Preserve the rest of the DCX wrapper header.
        if (!a.AsSpan(0,0x1C).SequenceEqual(b.AsSpan(0,0x1C)) || !a.AsSpan(0x24).SequenceEqual(b.AsSpan(0x24)))
            throw new InvalidDataException("DCX header/compression settings changed during repack. No update installed.");
    }
    private static string BackupFolder(string archive)
    {
        string name=Path.GetFileName(archive)+"-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetRelativePath(Path.Combine(Root,"mod"),archive).Replace('\\','/').ToLowerInvariant())))[..12];
        string dir=Path.Combine(Root,"backups",name);
        Directory.CreateDirectory(dir);
        return dir;
    }
    private static string NewBackup(string archive) => Path.Combine(BackupFolder(archive),DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+"-"+Guid.NewGuid().ToString("N")[..8]+".bak");
    private static void Restore(string archive)
    {
        string? backup=Directory.EnumerateFiles(BackupFolder(archive),"*.bak").OrderByDescending(Path.GetFileName,StringComparer.Ordinal).FirstOrDefault();
        if (backup==null) throw new IOException("There are no backups for this archive yet.");
        Log("Restoring: "+backup);
        RequireDcx(backup);
        var verified=BND4.Read(backup); var idx=new Effects.Index(verified);
        idx.Find(Effects.Footstep); idx.Find(Effects.Trail);
        string currentHash=Hash(archive), temporary=Temporary(archive);
        try
        {
            File.Copy(backup,temporary);
            if (Hash(temporary)!=Hash(backup) || currentHash!=Hash(archive)) throw new IOException("Archive or backup changed during restore.");
            string undo=NewBackup(archive);
            File.Replace(temporary,archive,undo);
            Log("SUCCESS — Previous effects restored. Replaced version backed up at "+undo);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    private static void WriteList(BND4 binder)
    {
        var index=new Effects.Index(binder); var foot=index.Find(Effects.Footstep); var trail=index.Find(Effects.Trail);
        var lines=new List<string>{"STEPEFFECTS — structurally supported source FXR IDs", "Only IDs in this binder with matching raw FXR and resource-list members.", "Visual behavior and in-game dependencies are not guaranteed.",""};
        int good=0; var rejected=new List<string>();
        foreach(int id in index.Ids.Where(id=>!Effects.Reserved(id)))
        {
            try { var s=index.Find(id); index.CheckLayout(s,foot); index.CheckLayout(s,trail); lines.Add(id.ToString()); good++; }
            catch(InvalidDataException ex) { rejected.Add($"{id}: {ex.Message}"); }
        }
        string listPath=Path.Combine(Root,"supported_effects.txt");
        File.WriteAllLines(listPath,lines); File.WriteAllLines(Path.Combine(Root,"unsupported_effects.txt"),rejected);
        Log($"{good:N0} supported source IDs; {rejected.Count:N0} excluded. See supported_effects.txt and unsupported_effects.txt.");
    }
}
