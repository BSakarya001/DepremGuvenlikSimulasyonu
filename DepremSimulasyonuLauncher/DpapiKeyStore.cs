using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace DepremSimulasyonuLauncher;

/// <summary>
/// Gemini API anahtarını proje dışında (%LOCALAPPDATA%\DepremGuvenlikSimulasyonu\)
/// doğrudan Windows DPAPI (CurrentUser kapsamı, crypt32.dll) ile şifreli olarak saklar.
/// Harici NuGet paketi gerektirmez; anahtarı asla düz metin dosyasına veya loglara yazmaz.
/// </summary>
internal static class DpapiKeyStore
{
    private const int CryptProtectUiForbidden = 0x1;
    private static readonly byte[] AppEntropy = Encoding.UTF8.GetBytes("DepremGuvenlikSimulasyonu.DPAPI.v1");

    private static string GetStorageFilePath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(localAppData, "DepremGuvenlikSimulasyonu");
        return Path.Combine(dir, "gemini_api_key.dpapi");
    }

    public static bool HasSavedKey()
    {
        string path = GetStorageFilePath();
        return File.Exists(path) && new FileInfo(path).Length > 0;
    }

    public static void SaveKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("API anahtarı boş olamaz.");
        }

        string trimmed = apiKey.Trim();
        byte[] plainBytes = Encoding.UTF8.GetBytes(trimmed);
        try
        {
            byte[] protectedBytes = ProtectCurrentUser(plainBytes);
            string path = GetStorageFilePath();
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllBytes(path, protectedBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    public static bool TryLoadKey(out string apiKey)
    {
        apiKey = string.Empty;
        string path = GetStorageFilePath();
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            byte[] protectedBytes = File.ReadAllBytes(path);
            if (protectedBytes.Length == 0)
            {
                return false;
            }

            byte[] plainBytes = UnprotectCurrentUser(protectedBytes);
            try
            {
                string decoded = Encoding.UTF8.GetString(plainBytes).Trim();
                if (string.IsNullOrWhiteSpace(decoded))
                {
                    return false;
                }
                apiKey = decoded;
                return true;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plainBytes);
            }
        }
        catch
        {
            return false;
        }
    }

    public static void DeleteKey()
    {
        string path = GetStorageFilePath();
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static byte[] ProtectCurrentUser(byte[] data)
    {
        DATA_BLOB inBlob = CreateBlob(data);
        DATA_BLOB entropyBlob = CreateBlob(AppEntropy);
        DATA_BLOB outBlob = default;

        try
        {
            bool ok = CryptProtectData(
                ref inBlob,
                "DepremSimulasyonuGeminiKey",
                ref entropyBlob,
                IntPtr.Zero,
                IntPtr.Zero,
                CryptProtectUiForbidden,
                out outBlob);

            if (!ok)
            {
                throw new CryptographicException($"DPAPI şifreleme başarısız (kod: {Marshal.GetLastWin32Error()}).");
            }

            byte[] result = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            FreeBlob(ref inBlob);
            FreeBlob(ref entropyBlob);
            if (outBlob.pbData != IntPtr.Zero)
            {
                LocalFree(outBlob.pbData);
            }
        }
    }

    private static byte[] UnprotectCurrentUser(byte[] protectedData)
    {
        DATA_BLOB inBlob = CreateBlob(protectedData);
        DATA_BLOB entropyBlob = CreateBlob(AppEntropy);
        DATA_BLOB outBlob = default;

        try
        {
            bool ok = CryptUnprotectData(
                ref inBlob,
                IntPtr.Zero,
                ref entropyBlob,
                IntPtr.Zero,
                IntPtr.Zero,
                CryptProtectUiForbidden,
                out outBlob);

            if (!ok)
            {
                throw new CryptographicException($"DPAPI çözme başarısız (kod: {Marshal.GetLastWin32Error()}).");
            }

            byte[] result = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            FreeBlob(ref inBlob);
            FreeBlob(ref entropyBlob);
            if (outBlob.pbData != IntPtr.Zero)
            {
                LocalFree(outBlob.pbData);
            }
        }
    }

    private static DATA_BLOB CreateBlob(byte[] bytes)
    {
        IntPtr ptr = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        return new DATA_BLOB { cbData = bytes.Length, pbData = ptr };
    }

    private static void FreeBlob(ref DATA_BLOB blob)
    {
        if (blob.pbData != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(blob.pbData);
            blob.pbData = IntPtr.Zero;
            blob.cbData = 0;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DATA_BLOB pDataIn,
        string? szDataDescr,
        ref DATA_BLOB pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DATA_BLOB pDataIn,
        IntPtr ppszDataDescr,
        ref DATA_BLOB pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DATA_BLOB pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
