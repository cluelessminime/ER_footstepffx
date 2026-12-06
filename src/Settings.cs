// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using SoulsFormats;

namespace StepEffects;
internal sealed class Settings
{
    private readonly Dictionary<string,string> values = new(StringComparer.OrdinalIgnoreCase);
    public const string DefaultArchive = "sfx/sfxbnd_commoneffects.ffxbnd.dcx";
    public string Archive => Get("Advanced.Archive",DefaultArchive);
    public string GameDirectory => Get("Advanced.GameDirectory","");
    private string Get(string key,string fallback) => values.TryGetValue(key,out var s) && s.Length>0 ? s : fallback;
    public int ReadEffect(string key)
    {
        var raw=Get("Effects."+key,"");
        if (!Regex.IsMatch(raw,@"^[0-9]{1,9}$") || !int.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out int id) || Effects.Reserved(id))
            throw new InvalidDataException($"[Effects] {key}: enter an original numeric FXR ID (1–9 digits; not 900000000 or 900000001).");
        return id;
    }
    public static Settings Load(string path) => Parse(File.ReadAllLines(path));
    internal static Settings Parse(IEnumerable<string> lines)
    {
        var result=new Settings(); string section=""; int n=0;
        foreach (var line in lines)
        {
            n++; string s=line.Trim();
            if (s.Length==0 || s.StartsWith(';') || s.StartsWith('#')) continue;
            if (s.StartsWith('[') && s.EndsWith(']')) { section=s[1..^1].Trim(); continue; }
            int eq=s.IndexOf('=');
            if (eq<1 || section.Length==0) throw new InvalidDataException($"Invalid INI syntax on line {n}.");
            string key=section+"."+s[..eq].Trim(); string value=s[(eq+1)..].Trim();
            if (!result.values.TryAdd(key,value)) throw new InvalidDataException($"Duplicate INI key: {key}.");
        }
        return result;
    }
    // Resolve only files inside the local mod/sfx directory; reject all links/junctions.
    public string ResolveArchive(string root)
    {
        string mod=Path.GetFullPath(Path.Combine(root,"mod"));
        string dir=Path.Combine(mod,"sfx");
        string input=Archive.Replace('\\',Path.DirectorySeparatorChar).Replace('/',Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(input)) throw new InvalidDataException("Archive must be relative to mod/.");
        string p=Path.GetFullPath(Path.Combine(mod,input));
        if (!p.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || !p.EndsWith(".ffxbnd.dcx",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Archive must point to a .ffxbnd.dcx inside mod/sfx/.");
        for (string? x=p; x!=null; x=Path.GetDirectoryName(x))
        {
            if ((File.Exists(x)||Directory.Exists(x)) && File.GetAttributes(x).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Symlink/junction paths are not supported: "+x);
        }
        if (!File.Exists(p)) throw new FileNotFoundException("Copy your prepared mod archive into mod/sfx/ before applying effects.",p);
        return p;
    }
}
internal static class GameLocator
{
    private static readonly string[] DllNames={"oo2core_9_win64.dll","oo2core_8_win64.dll","oo2core_6_win64.dll"};
    private static bool Valid(string dir) => File.Exists(Path.Combine(dir,"eldenring.exe")) && DllNames.Any(n=>File.Exists(Path.Combine(dir,n)));
    public static string? Locate(string configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            string p=Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured.Trim('"')));
            if (!Valid(p)) throw new DirectoryNotFoundException("GameDirectory must contain eldenring.exe and its Oodle DLL: "+p);
            return p;
        }
        if (!OperatingSystem.IsWindows()) return null;
        var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? p) { if (!string.IsNullOrWhiteSpace(p)) roots.Add(p); }
        Add(Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string);
        Add(Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam")?.GetValue("InstallPath") as string);
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach (string steam in roots.ToArray())
        {
            var vdf=Path.Combine(steam,"steamapps","libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            foreach (Match m in Regex.Matches(File.ReadAllText(vdf),"\"path\"\\s*\"([^\"]+)\"",RegexOptions.IgnoreCase))
                Add(m.Groups[1].Value.Replace(@"\\",@"\"));
        }
        return roots.Select(x=>Path.Combine(x,"steamapps","common","ELDEN RING","Game")).FirstOrDefault(Valid);
    }
    public static void Setup(string configured,string archive)
    {
        string? dir=Locate(configured);
        if (dir!=null) { Oodle.SearchPaths.Add(dir); Program.Log("Game compression library directory: "+dir); }
        else
        {
            using var f=File.OpenRead(archive); byte[] header=new byte[44]; int n=f.ReadAtLeast(header,44,false);
            if (n>=44 && header.AsSpan(0,4).SequenceEqual("DCX\0"u8) && header.AsSpan(40,4).SequenceEqual("KRAK"u8))
                throw new IOException("Elden Ring's Oodle DLL is required for this archive. Set [Advanced] GameDirectory in STEPEFFECTS.ini to your ELDEN RING\\Game directory.");
            Program.Log("Steam game directory not found; continuing without Oodle. Set GameDirectory if compression requires it.");
        }
    }
}
