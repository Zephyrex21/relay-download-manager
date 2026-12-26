using System.Reflection;
[assembly: AssemblyVersion(Release.Version+".0")]
[assembly: AssemblyInformationalVersion(Release.Label)]

internal static class Release {
    public const string Version="9.1.0";
    public const string Label=Version+"-dev.1";
    public const string Profile="RelayHyperion91Dev";
    public const string Product="Relay 9.1 Dev";
    public const string Host="com.relaydownloads.companion";
    public const string MutexName=@"Local\Relay.Hyperion.91.Dev";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
}
