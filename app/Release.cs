using System.Reflection;
[assembly: AssemblyVersion(Release.Version+".0")]
[assembly: AssemblyInformationalVersion(Release.Label)]

internal static class Release {
    public const string Version="9.2.0";
    public const string Label=Version+"-rc.1";
    public const string Profile="RelayCompanion92RC";
    public const string Product="Relay 9.2 Release Candidate";
    public const string Host="com.relaydownloads.companionrc";
    public const string MutexName=@"Local\Relay.Companion92.RC";
    public const string PreviewProfile="RelayHyperion91Dev";
    public const string PreviewMutex=@"Local\Relay.Hyperion.91.Dev";
    public const string Stable90Profile="RelayHyperionDev";
    public const string Stable90Mutex=@"Local\Relay.Hyperion.Dev1";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
}
