using System.Reflection;
[assembly: AssemblyVersion(Release.Version+".0")]
[assembly: AssemblyInformationalVersion(Release.Label)]

internal static class Release {
    public const string Version="9.1.0";
    public const string Label=Version;
    public const string Profile="RelayHyperion91";
    public const string Product="Relay 9.1";
    public const string Host="com.relaydownloads.companion";
    public const string MutexName=@"Local\Relay.Hyperion.91";
    public const string PreviewProfile="RelayHyperion91Dev";
    public const string PreviewMutex=@"Local\Relay.Hyperion.91.Dev";
    public const string Stable90Profile="RelayHyperionDev";
    public const string Stable90Mutex=@"Local\Relay.Hyperion.Dev1";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
}
