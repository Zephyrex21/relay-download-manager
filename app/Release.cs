using System.Reflection;
[assembly: AssemblyVersion(Release.Version+".0")]
[assembly: AssemblyInformationalVersion(Release.Label)]

internal static class Release {
#if RELAY_STABLE94
    public const string Version="9.4.1";
    public const string Label=Version;
#if ARM64_PREVIEW
    public const string Profile="RelayHyperion94Arm64";
    public const string Product="Relay 9.4 · ARM64";
    public const string Host="com.relaydownloads.companion94arm";
    public const string MutexName=@"Local\Relay.Hyperion.94.Arm64";
    public static string Architecture { get {return "arm64";} }
#else
    public const string Profile="RelayHyperion94";
    public const string Product="Relay 9.4";
    public const string Host="com.relaydownloads.companion94";
    public const string MutexName=@"Local\Relay.Hyperion.94";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
#endif
#elif RELAY_RC94
    public const string Version="9.4.0";
    public const string Label=Version+"-rc.1";
#if ARM64_PREVIEW
    public const string Profile="RelayHyperion94RCArm64";
    public const string Product="Relay 9.4 RC1 · ARM64";
    public const string Host="com.relaydownloads.companion94rcarm";
    public const string MutexName=@"Local\Relay.Hyperion.94.RC.Arm64";
    public static string Architecture { get {return "arm64";} }
#else
    public const string Profile="RelayHyperion94RC";
    public const string Product="Relay 9.4 RC1";
    public const string Host="com.relaydownloads.companion94rc";
    public const string MutexName=@"Local\Relay.Hyperion.94.RC";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
#endif
#elif RELAY_STABLE93
    public const string Version="9.3.0";
    public const string Label=Version;
#if ARM64_PREVIEW
    public const string Profile="RelayHyperion93Arm64";
    public const string Product="Relay 9.3 · ARM64";
    public const string Host="com.relaydownloads.companion93arm";
    public const string MutexName=@"Local\Relay.Hyperion.93.Arm64";
    public static string Architecture { get {return "arm64";} }
#else
    public const string Profile="RelayHyperion93";
    public const string Product="Relay 9.3";
    public const string Host="com.relaydownloads.companion93";
    public const string MutexName=@"Local\Relay.Hyperion.93";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
#endif
#elif RELAY_RC
    public const string Version="9.3.0";
    public const string Label=Version+"-rc.1";
#if ARM64_PREVIEW
    public const string Profile="RelayHyperion93RCArm64";
    public const string Product="Relay 9.3 RC1 · ARM64";
    public const string Host="com.relaydownloads.companion93rcarm";
    public const string MutexName=@"Local\Relay.Hyperion.93.RC.Arm64";
    public static string Architecture { get {return "arm64";} }
#else
    public const string Profile="RelayHyperion93RC";
    public const string Product="Relay 9.3 RC1";
    public const string Host="com.relaydownloads.companion93rc";
    public const string MutexName=@"Local\Relay.Hyperion.93.RC";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
#endif
#elif RELAY_DEV
    public const string Version="9.4.0";
#if ARM64_PREVIEW
    public const string Label=Version+"-dev.6-arm64";
    public const string Profile="RelayHyperion94Dev6Arm64";
    public const string Product="Relay 9.4 Dev · ARM64";
    public const string Host="com.relaydownloads.companion94dev6arm";
    public const string MutexName=@"Local\Relay.Hyperion.94.Dev6.Arm64";
    public static string Architecture { get {return "arm64";} }
#else
    public const string Label=Version+"-dev.6";
    public const string Profile="RelayHyperion94Dev6";
    public const string Product="Relay 9.4 Dev";
    public const string Host="com.relaydownloads.companion94dev6";
    public const string MutexName=@"Local\Relay.Hyperion.94.Dev6";
    public static string Architecture { get {return System.Environment.Is64BitProcess?"x64":"x86";} }
#endif
#elif ARM64_PREVIEW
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
