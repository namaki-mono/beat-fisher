using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Xunit;

namespace BeatFisher.Tests
{
    /// <summary>
    /// Compares output against a saved baseline in Golden/. To accept a deliberate change, run the tests with
    /// UPDATE_GOLDEN=1 and review the diff before committing: any unexplained line is a silent balance change.
    /// </summary>
    internal static class Golden
    {
        public static void Check(string name, string actual, [CallerFilePath] string caller = "")
        {
            string path = Path.Combine(Path.GetDirectoryName(caller), "Golden", name + ".txt");
            actual = actual.Replace("\r\n", "\n");
            if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, actual, new UTF8Encoding(false));
                return;
            }
            Assert.True(File.Exists(path), $"No baseline at {path}. Run with UPDATE_GOLDEN=1 to create it.");
            string expected = File.ReadAllText(path).Replace("\r\n", "\n");
            if (expected == actual) return;

            var expectedLines = expected.Split('\n');
            var actualLines = actual.Split('\n');
            for (int i = 0; i < Math.Max(expectedLines.Length, actualLines.Length); i++)
            {
                string e = i < expectedLines.Length ? expectedLines[i] : "(end of file)";
                string a = i < actualLines.Length ? actualLines[i] : "(end of file)";
                if (e != a) Assert.Fail($"{name}.txt differs at line {i + 1}\n  expected: {e}\n  actual:   {a}");
            }
        }

        /// <summary>The exact value: two floats print the same only if they are the same.</summary>
        public static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);
    }
}
