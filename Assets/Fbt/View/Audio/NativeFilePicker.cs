using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Fbt.View
{
    /// <summary>
    /// Windows native multi-file audio picker and folder launcher without editor-only dependencies.
    /// </summary>
    public static class NativeFilePicker
    {
        public static string[] PickAudioFiles(string title = "Добавить треки")
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return PickWindows(title);
#else
            return Array.Empty<string>();
#endif
        }

        public static void OpenFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                // Unity's persistentDataPath uses forward slashes on Windows, which explorer.exe rejects.
                string fullPath = Path.GetFullPath(path);
                Directory.CreateDirectory(fullPath);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                IntPtr res = ShellExecuteW(IntPtr.Zero, "open", fullPath, null, null, SwShowNormal);
                if (res.ToInt64() <= 32)
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{fullPath}\"") { UseShellExecute = false });
#else
                Process.Start(new ProcessStartInfo(fullPath) { UseShellExecute = true });
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"OpenFolder failed for '{path}': {ex.Message}");
            }
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        const int SwShowNormal = 1;
        const int MaxFileChars = 32768;
        const int OfnAllowMultiSelect = 0x00000200;
        const int OfnExplorer = 0x00080000;
        const int OfnFileMustExist = 0x00001000;
        const int OfnPathMustExist = 0x00000800;
        const int OfnNoChangeDir = 0x00000008;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OPENFILENAME
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool GetOpenFileNameW(ref OPENFILENAME ofn);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr ShellExecuteW(IntPtr hwnd, string lpOperation, string lpFile, string lpParameters, string lpDirectory, int nShowCmd);

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        static string[] PickWindows(string title)
        {
            IntPtr buffer = Marshal.AllocHGlobal(MaxFileChars * 2);
            try
            {
                Marshal.WriteInt16(buffer, 0);
                var ofn = new OPENFILENAME
                {
                    lStructSize = Marshal.SizeOf<OPENFILENAME>(),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = "Аудиофайлы (*.mp3;*.ogg;*.wav)\0*.mp3;*.ogg;*.wav\0Все файлы (*.*)\0*.*\0\0",
                    nFilterIndex = 1,
                    lpstrFile = buffer,
                    nMaxFile = MaxFileChars,
                    lpstrTitle = title,
                    Flags = OfnAllowMultiSelect | OfnExplorer | OfnFileMustExist | OfnPathMustExist | OfnNoChangeDir,
                };

                if (!GetOpenFileNameW(ref ofn)) return Array.Empty<string>();
                return ParseMultiSelectBuffer(buffer, MaxFileChars);
            }
            catch
            {
                return Array.Empty<string>();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        static string[] ParseMultiSelectBuffer(IntPtr buffer, int maxChars)
        {
            var tokens = new List<string>();
            int offset = 0;
            while (offset < maxChars)
            {
                string part = Marshal.PtrToStringUni(IntPtr.Add(buffer, offset * 2));
                if (string.IsNullOrEmpty(part)) break;
                tokens.Add(part);
                offset += part.Length + 1;
            }
            if (tokens.Count == 0) return Array.Empty<string>();
            if (tokens.Count == 1) return new[] { tokens[0] };

            string dir = tokens[0];
            var result = new string[tokens.Count - 1];
            for (int i = 1; i < tokens.Count; i++)
                result[i - 1] = Path.Combine(dir, tokens[i]);
            return result;
        }
#endif
    }
}
