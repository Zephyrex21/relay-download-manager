using System.Reflection;
[assembly: AssemblyVersion(Release.Version+".0")]
[assembly: AssemblyInformationalVersion(Release.Label)]

internal static class Release {
    public const string Version="9.0.0";
    public const string Label=Version+"-dev.10";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
}
