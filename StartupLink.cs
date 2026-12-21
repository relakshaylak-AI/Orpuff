using System;

namespace RadialWheel
{
    internal static class StartupLink
    {
        public const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string Name = "RadialWheel";

        public static bool IsOurs(object value, string exe)
        {
            string text = value as string;
            return text != null && (text.Equals(exe, StringComparison.OrdinalIgnoreCase) ||
                text.Equals(Command(exe), StringComparison.OrdinalIgnoreCase));
        }

        public static string Command(string exe) { return "\"" + exe + "\""; }
    }
}
