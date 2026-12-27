using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace Relay.Core;

internal static class StorageGuard
{
    // BY_HANDLE_FILE_INFORMATION uses 32-bit fields, including the two halves of FILETIME.
    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public uint Attributes, CreationLow, CreationHigh, AccessLow, AccessHigh;
        public uint WriteLow, WriteHigh, Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }

    [DllImport("kernel32.dll", SetLastError=true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileInformation info);

    internal static FileStream Open(string path, FileMode mode, FileAccess access,
        FileShare share, int buffer = 4096, FileOptions options = FileOptions.None) =>
        OperatingSystem.IsMacOS() ? MacStorage.OpenFile(path, mode, access, buffer)
            : new FileStream(path, mode, access, share, buffer, options);

    internal static IDisposable Lease(string path) =>
        OperatingSystem.IsMacOS() ? MacStorage.Lease(path)
            : new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

    internal static void MoveNew(string source, string destination)
    {
        if (OperatingSystem.IsMacOS()) MacStorage.MoveNew(source,destination);
        else File.Move(source, destination, false);
    }

    internal static void CheckExclusive(SafeFileHandle handle)
    {
        if (OperatingSystem.IsMacOS()) { MacStorage.CheckFile(handle); return; }
        if (!OperatingSystem.IsWindows() || !GetFileInformationByHandle(handle,out var info) ||
            info.Links!=1 || (info.Attributes & (uint)FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Recovery requires an unlinked Windows file.");
    }
}
