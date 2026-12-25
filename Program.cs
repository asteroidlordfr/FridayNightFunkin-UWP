using System;
using Windows.ApplicationModel.Core;

namespace FNF
{
    public static class Program
    {
        public static void Main()
        {
            CrashLog.Reset();
            CrashLog.Write("Main started");
            CoreApplication.UnhandledErrorDetected += (sender, args) =>
            {
                try { args.UnhandledError.Propagate(); }
                catch (Exception e) { CrashLog.Error("unhandled", e); throw; }
            };
            try
            {
                CoreApplication.Run(new MonoGame.Framework.GameFrameworkViewSource<Game1>());
            }
            catch (Exception e) { CrashLog.Error("Run", e); throw; }
        }
    }
}
