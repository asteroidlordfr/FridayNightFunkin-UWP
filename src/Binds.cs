using System.Linq;

namespace FNF
{
    public static class Binds
    {
        public const int Actions = 10, Slots = 2;

        private static readonly string[] DefaultPad =
        {
            "DPadLeft", "X", "DPadDown", "A", "DPadUp", "Y", "DPadRight", "B",
            "DPadLeft", "", "DPadDown", "", "DPadUp", "", "DPadRight", "", "A", "", "B", ""
        };
        private static readonly string[] DefaultKeyboard =
        {
            "Left", "A", "Down", "S", "Up", "W", "Right", "D",
            "Left", "A", "Down", "S", "Up", "W", "Right", "D", "Space", "Z", "Back", "X"
        };

        public static string[] Pad = (string[])DefaultPad.Clone(), Keyboard = (string[])DefaultKeyboard.Clone();
        public static int Version;

        public static bool Listening { get; private set; }
        public static bool ForPad { get; private set; }
        private static string captured, held;
        private static bool armed;

        public static string[] Of(bool pad) { return pad ? Pad : Keyboard; }

        public static void Load(string[] saved, bool pad)
        {
            if (saved == null || saved.Length != Actions * Slots) return;
            saved = saved.Select(s => s ?? "").ToArray();
            if (pad) Pad = saved; else Keyboard = saved;
            Version++;
        }

        public static void Reset(bool pad)
        {
            if (pad) Pad = (string[])DefaultPad.Clone(); else Keyboard = (string[])DefaultKeyboard.Clone();
            Version++;
        }

        public static bool Set(bool pad, int at, string input)
        {
            var binds = Of(pad);
            int action = at / Slots * Slots;
            if (binds[action] == input || binds[action + 1] == input) return true;
            int from = at < 8 ? 0 : 8, to = at < 8 ? 8 : binds.Length;
            for (int i = from; i < to; i++)
            {
                if (binds[i] != input) continue;
                if (binds[at] == "" && binds[i ^ 1] == "") return false;
                binds[i] = binds[at];
            }
            binds[at] = input;
            Version++;
            return true;
        }

        public static void Listen(bool pad) { Listening = true; ForPad = pad; armed = false; captured = held = null; }

        public static void Heard(string input)
        {
            if (!armed) { armed = input == null; return; }
            if (input != null) { if (held == null) held = input; }
            else if (held != null) { captured = held; Listening = false; }
        }

        public static string Take() { var c = captured; captured = null; return c; }

        public static string Label(string input)
        {
            switch (input)
            {
                case "": return "---";
                case "LeftShoulder": return "LB";
                case "RightShoulder": return "RB";
                case "LeftTrigger": return "LT";
                case "RightTrigger": return "RT";
                case "LeftStick": return "L STICK";
                case "RightStick": return "R STICK";
                case "Back": return "BACKSPACE";
            }
            if (input.Length == 2 && input[0] == 'D' && char.IsDigit(input[1])) return input.Substring(1);
            string text = input.Replace("RightThumbstick", "RStick").Replace("DPad", "Dpad");
            return string.Concat(text.Select((c, i) => i > 1 && char.IsUpper(c) ? " " + c : c.ToString())).ToUpperInvariant();
        }
    }
}
