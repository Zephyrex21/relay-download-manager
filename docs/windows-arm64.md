# Relay for Windows ARM64

The ARM64 preview requires Windows 11 on ARM64 and .NET Framework 4.8.1. The installer and WPF desktop target ARM64. The bundled Hyperion worker is self-contained for `win-arm64`. The preview uses its own installer location, desktop profile and native messaging host. Relay 9.2.0 x64 and x86 remain the stable downloads.

## Build and validation

Run `./build-hyperion.ps1 -Arm64` with a .NET 10 SDK. The desktop build uses the SDK's ARM64-capable Roslyn compiler and Microsoft's pinned .NET Framework 4.8.1 reference assemblies. The `windows-11-arm` workflow checks PE machine types, installation and uninstall, integrity and interruption recovery, copying and rolling back a published 9.2 x64 profile, and native Edge handoff. It stages the setup, matching Companion ZIP and SHA-256 manifest only after the checks pass.

## Install and pair

Use the preview installer and extension from the same verified build. The installer is unsigned. Verify SHA-256 and follow your Windows security policy. Before first launch, quit the earlier Relay version from its tray icon if you plan to copy its library. The preview leaves the source profile available for rollback.

In the preview desktop, open **Browser integration → Enable & open folder**. In Chrome, Edge or Brave, open the browser's extensions page, enable **Developer mode**, select **Load unpacked**, and choose the folder containing `manifest.json`. Select **Check connection** in Companion. The preview retains the same extension ID, so use a separate browser profile alongside Stable Companion. Finish or hand back paused browser copies before switching builds.

The validation workflow targets native Edge. The optional x64 FFmpeg verifier is unavailable in the ARM64 preview. HLS, DASH and protected streams remain unsupported.
