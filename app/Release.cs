using System.Reflection;
[assembly: AssemblyVersion(Release.Version+".0")]
[assembly: AssemblyInformationalVersion(Release.Label)]

internal static class Release {
#if ARM64_PREVIEW
    public const string Version="9.2.1";
    public const string Label=Version+"-arm64.1";
    public const string Profile="RelayHyperion92ArmPreview";
    public const string Product="Relay ARM64 Preview";
    public const string Host="com.relaydownloads.companion92arm";
    public const string MutexName=@"Local\Relay.Hyperion.92.ArmPreview";
    public static string Architecture { get {return "arm64";} }
#else
    public const string Version="9.2.0";
    public const string Label=Version;
    public const string Profile="RelayHyperion92";
    public const string Product="Relay 9.2";
    public const string Host="com.relaydownloads.companion92";
    public const string MutexName=@"Local\Relay.Hyperion.92";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
#endif
    public const string PreviewProfile="RelayHyperion91Dev";
    public const string PreviewMutex=@"Local\Relay.Hyperion.91.Dev";
    public const string Stable90Profile="RelayHyperionDev";
    public const string Stable90Mutex=@"Local\Relay.Hyperion.Dev1";
}
