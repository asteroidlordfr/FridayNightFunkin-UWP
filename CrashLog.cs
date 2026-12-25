using System;
using System.IO;
using Windows.Storage;

namespace FNF
{
    public static class CrashLog
    {
        private static string FilePath { get { return Path.Combine(ApplicationData.Current.LocalFolder.Path, "crash.txt"); } }

        public static void Reset() { Try(() => File.WriteAllText(FilePath, "")); }

        public static void Write(string text) { Try(() => File.AppendAllText(FilePath, text + Environment.NewLine)); }

        public static void Error(string where, Exception e)
        {
            Write("ERROR in " + where + " (0x" + e.HResult.ToString("X8") + "): " + e);
        }

        private static void Try(Action action)
        {
            try { action(); } catch {  }
        }
    }
}
