using System.Runtime.InteropServices;
using System.Text;

namespace SilkboundLauncher.Core;

/// <summary>
/// Encrypts optional private-repo tokens per Windows user via DPAPI (<c>crypt32.dll</c>).
/// </summary>
internal static class DpapiSecretStore
{
    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);

    // ponytail: Linux has no DPAPI; the token is kept as is (base64) in launcher.json, which only the user can read
    // (LauncherStateStore); use the desktop's keyring (libsecret) if a token ever matters more than that
    public static string? Protect(string? plaintext)
    {
        if (string.IsNullOrWhiteSpace(plaintext)) return null;
        if (!OperatingSystem.IsWindows()) return Convert.ToBase64String(Encoding.UTF8.GetBytes(plaintext.Trim()));
        var bytes = Encoding.UTF8.GetBytes(plaintext.Trim());
        var inHandle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        var outBlob = default(DataBlob);
        try
        {
            var inBlob = new DataBlob { cbData = bytes.Length, pbData = inHandle.AddrOfPinnedObject() };
            if (!CryptProtectData(ref inBlob, "SilkboundGitHubToken", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out outBlob))
            {
                return null;
            }
            var output = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, output, 0, outBlob.cbData);
            return Convert.ToBase64String(output);
        }
        finally
        {
            inHandle.Free();
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }

    public static string? Unprotect(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return null;
        byte[] bytes;
        try { bytes = Convert.FromBase64String(base64); }
        catch { return null; }
        if (!OperatingSystem.IsWindows()) return Encoding.UTF8.GetString(bytes);

        var inHandle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        var outBlob = default(DataBlob);
        try
        {
            var inBlob = new DataBlob { cbData = bytes.Length, pbData = inHandle.AddrOfPinnedObject() };
            if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out outBlob))
            {
                return null;
            }
            var output = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, output, 0, outBlob.cbData);
            return Encoding.UTF8.GetString(output);
        }
        finally
        {
            inHandle.Free();
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }
}
