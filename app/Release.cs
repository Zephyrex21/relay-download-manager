using System.Reflection;
[assembly: AssemblyVersion(Release.Version+".0")]
[assembly: AssemblyInformationalVersion(Release.Label)]

internal static class Release {
    public const string Version="8.1.0";
    public const string Label=Version+"-beta.1";
}
