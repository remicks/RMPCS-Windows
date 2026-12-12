using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace RMPCS.Bootstrap
{
    public static class BootstrapPolicy
    {
        // RMPCS ships its own .NET runtime (self-contained), so setup installs no Microsoft runtime prerequisite.
        // Offline packages carry only the optional sensor components.
        public static readonly string[] RedistNames = { "PawnIO_setup.exe", "LibreHardwareMonitor.NET.10.zip" };
        public static Dictionary<string, string> ParseManifest(string text)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = line.Trim().Split('|');
                if (pair.Length != 2 || pair[0].Length == 0 || pair[0] == "." || pair[0] == ".." || Path.GetFileName(pair[0]) != pair[0] || pair[0].IndexOfAny(new[] {'/', '\\', ':'}) >= 0 || pair[1].Length != 64 || !IsHex(pair[1])) throw new InvalidDataException("Invalid payload manifest.");
                result.Add(pair[0], pair[1].ToLowerInvariant());
            }
            if (result.Count == 0) throw new InvalidDataException("Empty payload manifest.");
            return result;
        }
        public static bool IsHex(string text)
        { foreach (char c in text) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false; return true; }
        public static string Hash(Stream stream, bool sha512)
        { using (HashAlgorithm hash = sha512 ? (HashAlgorithm)SHA512.Create() : SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
        public static bool AcceptedExit(int exit) { return exit == 0 || exit == 3010; }
        public static bool RequiresRepair(int state) { return state == 5; } // INSTALLSTATE_DEFAULT for this exact ProductCode.
    }
}
