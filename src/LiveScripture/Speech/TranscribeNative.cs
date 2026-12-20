using System.IO;
using System.Runtime.InteropServices;

namespace LiveScripture.Speech;

/// <summary>
/// Calls into transcribe.cpp (MIT licence, github.com/handy-computer/transcribe.cpp).
/// </summary>
internal static class TranscribeNative
{
    const string Lib = "transcribe";

    public static string EngineDir => Path.Combine(AppContext.BaseDirectory, "engine");

    static bool _resolverSet;
    public static void EnsureLoaded()
    {
        if (_resolverSet) return;
        _resolverSet = true;
        SetDllDirectory(EngineDir);   // so transcribe.dll finds ggml*.dll beside it
        NativeLibrary.SetDllImportResolver(typeof(TranscribeNative).Assembly, (name, _, _) =>
            name == Lib ? NativeLibrary.Load(Path.Combine(EngineDir, "transcribe.dll")) : IntPtr.Zero);
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetDllDirectory(string path);

    public const int OK = 0, ERR_UNSUPPORTED_LANGUAGE = 10;
    public const int FEATURE_CONTEXT_PROMPT = 8, FEATURE_VOCABULARY = 7;
    public const int ABI_RUN_PARAMS = 2;

    [DllImport(Lib)] public static extern IntPtr transcribe_version();
    [DllImport(Lib)] public static extern IntPtr transcribe_status_string(int status);
    [DllImport(Lib, CharSet = CharSet.Ansi)] public static extern int transcribe_init_backends([MarshalAs(UnmanagedType.LPUTF8Str)] string dir);
    [DllImport(Lib)] public static extern int transcribe_open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, IntPtr loadParams, IntPtr sessionParams, out IntPtr session);
    [DllImport(Lib)] public static extern void transcribe_session_free(IntPtr session);
    [DllImport(Lib)] public static extern IntPtr transcribe_get_model(IntPtr session);
    [DllImport(Lib)] public static extern IntPtr transcribe_model_backend(IntPtr model);
    [DllImport(Lib)] public static extern IntPtr transcribe_model_arch_string(IntPtr model);
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool transcribe_model_supports(IntPtr model, int feature);
    [DllImport(Lib)] public static extern UIntPtr transcribe_abi_struct_size(int which);
    [DllImport(Lib)] public static extern void transcribe_run_params_init(ref RunParams p);
    [DllImport(Lib)] public static extern int transcribe_run(IntPtr session, float[] pcm, int nSamples, ref RunParams p);
    [DllImport(Lib, EntryPoint = "transcribe_run")] public static extern int transcribe_run_default(IntPtr session, float[] pcm, int nSamples, IntPtr p);
    [DllImport(Lib)] public static extern IntPtr transcribe_full_text(IntPtr session);

    /// <summary>Mirror of struct transcribe_run_params (v0.6.0). Its size is checked against the library before use.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RunParams
    {
        public ulong struct_size;
        public int task, timestamps, pnc, itn, diarize;
        public IntPtr language, target_language;
        public byte keep_special_tags;
        public IntPtr family;
        public int spec_k_drafts;
        public IntPtr vocabulary;
        public int n_vocabulary;
        public IntPtr prompt, prefix;
        public int transcript_style;
    }

    public static string Str(IntPtr p) => p == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(p) ?? "";
}
