using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace PhoneProcessor.FileHandling
{
    /// <summary>
    /// Responsible for all file I/O operations.
    ///
    /// Thread-safety note:
    ///   ReadLinesAsync / ReadLinesSync are read-only and therefore inherently safe.
    ///   WriteResultsAsync uses StreamWriter which is NOT thread-safe on its own;
    ///   callers must either pass a pre-collected list (safe) or hold a lock while
    ///   calling – see PhoneProcessorEngine for how this is handled.
    /// </summary>
    public static class FileManager
    {
        // ── Reading ───────────────────────────────────────────────────────────

        /// <summary>
        /// Reads all non-empty lines from <paramref name="path"/> asynchronously.
        /// Uses a buffer size suitable for large files and avoids loading the entire
        /// file into memory at once via ReadToEndAsync on a buffered stream.
        /// </summary>
        public static async Task<List<string>> ReadLinesAsync(string path)
        {
            var lines = new List<string>();

            // FileStream with async flag enables true async I/O on Windows and Linux.
            await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                                    FileShare.Read, bufferSize: 65536,
                                                    useAsync: true);
            using var reader = new StreamReader(fs, Encoding.UTF8);

            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (!string.IsNullOrWhiteSpace(line))
                    lines.Add(line.Trim());
            }

            return lines;
        }

        /// <summary>
        /// Synchronous version – used for the baseline performance comparison.
        /// </summary>
        public static List<string> ReadLinesSync(string path)
        {
            var lines = new List<string>();
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
                if (!string.IsNullOrWhiteSpace(line))
                    lines.Add(line.Trim());
            return lines;
        }

        // ── Writing ───────────────────────────────────────────────────────────

        /// <summary>
        /// Writes <paramref name="lines"/> to <paramref name="path"/> asynchronously,
        /// overwriting any existing content.
        /// </summary>
        public static async Task WriteResultsAsync(string path, IEnumerable<string> lines)
        {
            await using var fs = new FileStream(path, FileMode.Create, FileAccess.Write,
                                                    FileShare.None, bufferSize: 65536,
                                                    useAsync: true);
            await using var writer = new StreamWriter(fs, Encoding.UTF8);

            foreach (var line in lines)
                await writer.WriteLineAsync(line);
        }

        /// <summary>
        /// Synchronous write – used by the synchronous processing path.
        /// </summary>
        public static void WriteResultsSync(string path, IEnumerable<string> lines)
        {
            using var writer = new StreamWriter(path, append: false, Encoding.UTF8);
            foreach (var line in lines)
                writer.WriteLine(line);
        }

        // ── Sample data ───────────────────────────────────────────────────────

        /// <summary>
        /// Creates <paramref name="path"/> with a rich set of sample phone numbers
        /// if the file does not already exist.
        /// The sample includes valid numbers in multiple formats and intentionally
        /// invalid entries so that the output files are interesting.
        /// </summary>
        public static async Task EnsureSampleInputFileAsync(string path)
        {
            if (File.Exists(path))
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine($"  [FileManager] Using existing '{path}'.");
                Console.ResetColor();
                return;
            }

            var rng = new Random(42);
            var sb = new StringBuilder();
            var prefixes = new[] { "77", "78", "79" };

            // ── 1 000 valid mobile numbers in various formats ─────────────────
            for (int i = 0; i < 1000; i++)
            {
                string prefix = prefixes[rng.Next(prefixes.Length)];
                string suffix = rng.Next(1_000_000, 9_999_999).ToString();
                string local = $"{prefix}{suffix}"; // 9 digits

                int fmt = i % 6;
                sb.AppendLine(fmt switch
                {
                    0 => $"0{local}",               // 07XXXXXXXX
                    1 => local,                      // 7XXXXXXXX
                    2 => $"962{local}",              // 962XXXXXXXXX
                    3 => $"00962{local}",            // 00962XXXXXXXXX
                    4 => $"+962{local}",             // +962XXXXXXXXX
                    _ => $"+962 {local[..2]}-{local[2..5]}-{local[5..]}" // formatted
                });
            }

            // ── 200 valid landline numbers ────────────────────────────────────
            var areaDigits = new[] { '2', '3', '4', '5', '6', '8', '9' };
            for (int i = 0; i < 200; i++)
            {
                char area = areaDigits[rng.Next(areaDigits.Length)];
                string rest = rng.Next(100_000, 999_999).ToString();
                sb.AppendLine($"00962{area}{rest}");
            }

            // ── 150 intentionally invalid numbers ─────────────────────────────
            var invalids = new[]
            {
                "0000000000",   // all zeros
                "123",          // too short
                "00201012345678", // Egypt (+20)
                "00971501234567", // UAE (+971)
                "abc-def-ghij", // no digits
                "+962 70 123 4567", // wrong prefix 70
                "00962801234",  // landline too short
                "",             // empty line (filtered at read stage)
                "   ",          // whitespace
                "00962001234567", // prefix 00 after country code
                "+1 800 555 0199", // US toll-free
                "0799",         // incomplete
            };
            // Repeat and shuffle to get 150 entries
            for (int i = 0; i < 150; i++)
                sb.AppendLine(invalids[i % invalids.Length]);

            await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8);

            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"  [FileManager] Generated sample '{path}' with ~1350 entries.");
            Console.ResetColor();
        }
    }
}