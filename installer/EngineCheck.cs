using System;
using System.IO;
using System.Security.Cryptography;
internal static class EngineCheck {
    private const string Expected = "0bbdce7e111bf3dcb637b6e9bc785c49f5d3fbe57757d59b5b59d0f7821fdd4e";
    private static int Main(string[] args) {
        if (args.Length != 1 || !File.Exists(args[0])) return 2;
        try {
            using (var stream = File.OpenRead(args[0]))
            using (var sha = SHA256.Create()) {
                var actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                return string.Equals(actual, Expected, StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            }
        } catch { return 3; }
    }
}
