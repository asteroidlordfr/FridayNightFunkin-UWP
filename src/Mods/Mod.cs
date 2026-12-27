using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace FNF
{
    public abstract class Mod
    {
        private static List<Mod> all;
        public static List<Mod> All
        {
            get
            {
                return all ?? (all = typeof(Mod).GetTypeInfo().Assembly.DefinedTypes.Where(t => t.IsSubclassOf(typeof(Mod)))
                    .Select(t => (Mod)Activator.CreateInstance(t.AsType())).Where(m => m.Installed).OrderBy(m => m.Name).ToList());
            }
        }

        public int Selected;
        public abstract string Name { get; }
        public abstract string Icon { get; }
        public abstract string Folder { get; }
        public abstract uint Color { get; }
        public abstract string[] Songs { get; }
        public abstract string[] Opponents { get; }
        public abstract PlayState Play(Song song, bool skipIntro);

        private bool Installed
        {
            get
            {
                try { using (Platform.I.Open("assets/images/" + HealthIcon.Image(Icon) + ".png")) return true; }
                catch (Exception) { return false; }
            }
        }
    }
}
