using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Relay.Core;

// The Darwin implementation owns native handles and fails closed on other systems.
public static class MacStorage
{
    private const string LibSystem = "/usr/lib/libSystem.B.dylib";
    private const int NoFollow = 0x100,
        DirectoryOnly = 0x100000, CloseOnExec = 0x1000000, NonBlocking = 4;
    private const int TypeMask = 0xF000, RegularFile = 0x8000, DirectoryType = 0x4000;
    private const int SharedWrite = 0x12, Sticky = 0x200;

    // Darwin's 64-bit inode stat ABI is shared by arm64 and x86_64.
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct Metadata
    {
        [FieldOffset(4)] public ushort Mode;
        [FieldOffset(6)] public ushort Links;
        [FieldOffset(16)] public uint Owner;
    }

    [DllImport(LibSystem, SetLastError = true)]
    private static extern int open(string path, int flags);
    [DllImport(LibSystem, EntryPoint = "fstat", SetLastError = true)]
    private static extern int StatArm(SafeFileHandle fd, out Metadata info);
    [DllImport(LibSystem, EntryPoint = "fstat$INODE64", SetLastError = true)]
    private static extern int StatIntel(SafeFileHandle fd, out Metadata info);
    [DllImport(LibSystem)]
    private static extern uint geteuid();
    [DllImport(LibSystem, SetLastError = true)]
    private static extern int flock(SafeFileHandle fd, int operation);
    [DllImport(LibSystem, SetLastError = true)]
    private static extern nint realpath(string path, nint buffer);
    [DllImport(LibSystem)]
    private static extern void free(nint pointer);
    [DllImport(LibSystem, SetLastError = true)]
    private static extern int renamex_np(string source, string destination, uint flags);
    [DllImport(LibSystem, SetLastError = true)]
    private static extern int fsetxattr(SafeFileHandle fd, string name, byte[] data, nuint size, uint position, int options);

    private static IOException NativeError(string action) =>
        new(action, new Win32Exception(Marshal.GetLastPInvokeError()));

    private static SafeFileHandle OpenHandle(string path, int flags)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        int fd = open(path, flags | NoFollow | CloseOnExec | NonBlocking);
        if (fd < 0) throw NativeError("Could not open a safe local storage path.");
        return new SafeFileHandle((nint)fd, ownsHandle: true);
    }

    private static Metadata Inspect(SafeFileHandle handle)
    {
        int result = RuntimeInformation.ProcessArchitecture == Architecture.X64
            ? StatIntel(handle, out var info)
            : StatArm(handle, out info);
        if (result != 0) throw NativeError("Could not inspect a local storage handle.");
        return info;
    }

    internal static void CheckFile(SafeFileHandle handle)
    {
        var info = Inspect(handle);
        if ((info.Mode & TypeMask) != RegularFile || info.Links != 1 ||
            info.Owner != geteuid() || (info.Mode & SharedWrite) != 0)
            throw new InvalidDataException("Relay needs an owned regular file without additional links or shared write access.");
    }

    public static string CanonicalDirectory(string path)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        var ptr = realpath(Path.GetFullPath(path), 0);
        if (ptr == 0) throw NativeError("The destination folder is unavailable.");
        string canonical;
        try { canonical = Marshal.PtrToStringUTF8(ptr)!; }
        finally { free(ptr); }
        uint user = geteuid();
        for (var parent = new DirectoryInfo(canonical); parent != null; parent = parent.Parent)
        {
            using var handle = OpenHandle(parent.FullName, DirectoryOnly);
            var info = Inspect(handle);
            if ((info.Mode & TypeMask) != DirectoryType || (info.Owner != 0 && info.Owner != user) ||
                ((info.Mode & SharedWrite) != 0 && (info.Mode & Sticky) == 0))
                throw new InvalidDataException("Choose a local folder with trusted ownership and write permissions.");
        }
        return canonical;
    }

    public static string PrivateDirectory(string parent, string name)
    {
        parent = CanonicalDirectory(parent);
        if (name is "." or ".." || Path.GetFileName(name) != name || name.Length == 0)
            throw new ArgumentException("Expected a directory name.");
        var path = Path.Combine(parent, name);
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var handle = OpenHandle(path, DirectoryOnly);
        var info = Inspect(handle);
        if ((info.Mode & TypeMask) != DirectoryType || info.Owner != geteuid() || (info.Mode & 0x3F) != 0)
            throw new InvalidDataException("Existing Relay storage is not a private directory.");
        return path;
    }

    public static FileStream OpenFile(string path, FileMode mode, FileAccess access, int buffer = 4096)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        if (mode == FileMode.CreateNew)
        {
            // The runtime issues the variadic native open using the correct Darwin ABI.
            var created = new FileStream(path, new FileStreamOptions {
                Mode = FileMode.CreateNew, Access = access, Share = FileShare.None, BufferSize = buffer,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
            });
            try { CheckFile(created.SafeFileHandle); return created; }
            catch { created.Dispose(); throw; }
        }
        if (mode != FileMode.Open) throw new ArgumentOutOfRangeException(nameof(mode));
        var handle = OpenHandle(path, access == FileAccess.Read ? 0 : 2);
        try
        {
            CheckFile(handle);
            return new FileStream(handle, access, buffer, isAsync: false);
        }
        catch { handle.Dispose(); throw; }
    }

    public static IDisposable Lease(string path)
    {
        // Keep the lock inode in place. The kernel releases flock on close or process exit.
        if (!Path.Exists(path))
        {
            try { using var created = OpenFile(path, FileMode.CreateNew, FileAccess.ReadWrite); }
            catch (IOException) when (Path.Exists(path)) { }
        }
        var handle = OpenHandle(path, 2);
        try
        {
            CheckFile(handle);
            if (flock(handle, 2 | 4) != 0) throw NativeError("Relay storage is already in use.");
            return handle;
        }
        catch { handle.Dispose(); throw; }
    }

    public static void MoveNew(string source, string destination)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        if (renamex_np(source, destination, 4) != 0) // RENAME_EXCL
            throw NativeError("Could not publish without replacing an existing file.");
    }

    public static void Quarantine(string path)
    {
        using var file = OpenFile(path, FileMode.Open, FileAccess.ReadWrite);
        var data = Encoding.UTF8.GetBytes($"0081;{DateTimeOffset.UtcNow.ToUnixTimeSeconds():x};Relay;{Guid.NewGuid()}");
        if (fsetxattr(file.SafeFileHandle, "com.apple.quarantine", data, (nuint)data.Length, 0, 0) != 0)
            throw NativeError("Could not mark the download as received from the internet.");
        file.Flush(true);
    }
}
