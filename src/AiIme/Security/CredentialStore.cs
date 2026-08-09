using System.Runtime.InteropServices;
using System.Text;
using AiIme.Ai;

namespace AiIme.Security;

/// <summary>
/// APIキーをプロバイダごとにWindows資格情報マネージャー(DPAPIバック)へ保存する。
/// 平文のsettings.jsonには一切書き出さない。
/// </summary>
public static class CredentialStore
{
    // Claudeは元々のキー名を維持し、スキャフォールド時に保存済みのキーを引き続き読めるようにする。
    private static string TargetNameFor(AiProvider provider) => provider switch
    {
        AiProvider.Claude => "AiIme:ClaudeApiKey",
        AiProvider.OpenAi => "AiIme:OpenAiApiKey",
        _ => throw new ArgumentOutOfRangeException(nameof(provider)),
    };

    public static void SaveApiKey(AiProvider provider, string apiKey)
    {
        var targetName = TargetNameFor(provider);
        var bytes = Encoding.Unicode.GetBytes(apiKey);
        var blob = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var credential = new Interop.CREDENTIAL
            {
                Type = Interop.CredTypeGeneric,
                TargetName = targetName,
                CredentialBlobSize = (uint)bytes.Length,
                CredentialBlob = blob,
                Persist = Interop.CredPersistLocalMachine,
                UserName = Environment.UserName,
            };

            if (!Interop.CredWrite(ref credential, 0))
            {
                throw new InvalidOperationException("APIキーの保存に失敗しました。");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(blob);
        }
    }

    public static string? LoadApiKey(AiProvider provider)
    {
        var targetName = TargetNameFor(provider);
        if (!Interop.CredRead(targetName, Interop.CredTypeGeneric, 0, out var credentialPtr))
        {
            return null;
        }

        try
        {
            var credential = Marshal.PtrToStructure<Interop.CREDENTIAL>(credentialPtr);
            if (credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0)
            {
                return null;
            }

            var bytes = new byte[credential.CredentialBlobSize];
            Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
            return Encoding.Unicode.GetString(bytes);
        }
        finally
        {
            Interop.CredFree(credentialPtr);
        }
    }

    public static void DeleteApiKey(AiProvider provider)
    {
        Interop.CredDelete(TargetNameFor(provider), Interop.CredTypeGeneric, 0);
    }

    private static class Interop
    {
        public const uint CredTypeGeneric = 1;
        public const uint CredPersistLocalMachine = 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct CREDENTIAL
        {
            public uint Flags;
            public uint Type;
            public string TargetName;
            public string? Comment;
            public FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public string? TargetAlias;
            public string? UserName;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct FILETIME
        {
            public uint DateTimeLow;
            public uint DateTimeHigh;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CredWrite(ref CREDENTIAL credential, uint flags);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CredRead(string target, uint type, uint reservedFlag, out IntPtr credentialPtr);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool CredFree(IntPtr credentialPtr);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CredDelete(string target, uint type, uint flags);
    }
}
