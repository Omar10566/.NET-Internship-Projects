using System;
using System.Diagnostics;
using System.Threading.Tasks;
using PhoneProcessor.Processing;
using PhoneProcessor.FileHandling;

namespace PhoneProcessor
{
    /// <summary>
    /// Entry point for the Phone Number Processor application.
    ///
    /// Demonstrates:
    ///   • async/await for non-blocking I/O
    ///   • Task Parallel Library (TPL) via Parallel.ForEachAsync
    ///   • ThreadPool workers managed by TPL
    ///   • ConcurrentBag for lock-free result accumulation
    ///   • BackgroundWorker-style pattern via Task.Run
    ///   • Performance benchmarking (Stopwatch)
    ///   • Deadlock avoidance (no .Result / .Wait() anywhere)
    /// </summary>
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("╔══════════════════════════════════════════════════════╗");
            Console.WriteLine("║       Jordan Phone Number Processor - v1.0           ║");
            Console.WriteLine("║   Async | Parallel | ThreadPool | Thread-Safe        ║");
            Console.WriteLine("╚══════════════════════════════════════════════════════╝");
            Console.ResetColor();
            Console.WriteLine();

            // Generate sample input.txt if it does not already exist
            await FileManager.EnsureSampleInputFileAsync("input.txt");

            bool exit = false;
            while (!exit)
            {
                PrintMenu();
                string choice = Console.ReadLine()?.Trim() ?? "";

                switch (choice)
                {
                    case "1":
                        await RunWithMeasurement("Synchronous", () =>
                        {
                            var processor = new PhoneProcessorEngine();
                            processor.ProcessSync("input.txt", "output.txt", "errors.txt");
                            return Task.CompletedTask;
                        });
                        break;

                    case "2":
                        await RunWithMeasurement("Asynchronous (async/await)", async () =>
                        {
                            var processor = new PhoneProcessorEngine();
                            await processor.ProcessAsync("input.txt", "output.txt", "errors.txt");
                        });
                        break;

                    case "3":
                        await RunWithMeasurement("Parallel (TPL + ThreadPool)", async () =>
                        {
                            var processor = new PhoneProcessorEngine();
                            await processor.ProcessParallelAsync("input.txt", "output.txt", "errors.txt");
                        });
                        break;

                    case "4":
                        await RunAllAndCompare();
                        break;

                    case "5":
                        exit = true;
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("\nGoodbye!\n");
                        Console.ResetColor();
                        break;

                    default:
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("Invalid choice. Please enter 1-5.\n");
                        Console.ResetColor();
                        break;
                }
            }
        }

        // ── Menu ──────────────────────────────────────────────────────────────

        static void PrintMenu()
        {
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine("┌─────────────────────────────────────────┐");
            Console.WriteLine("│               MAIN MENU                  │");
            Console.WriteLine("├─────────────────────────────────────────┤");
            Console.WriteLine("│  1. Run Synchronously                    │");
            Console.WriteLine("│  2. Run Asynchronously (async/await)     │");
            Console.WriteLine("│  3. Run Parallel (TPL + ThreadPool)      │");
            Console.WriteLine("│  4. Compare All Methods (Benchmark)      │");
            Console.WriteLine("│  5. Exit                                 │");
            Console.WriteLine("└─────────────────────────────────────────┘");
            Console.ResetColor();
            Console.Write("Enter choice: ");
        }

        // ── Measurement wrapper ───────────────────────────────────────────────

        /// <summary>
        /// Runs <paramref name="action"/> and reports elapsed time.
        /// All exceptions are caught and reported gracefully.
        /// </summary>
        static async Task RunWithMeasurement(string label, Func<Task> action)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"▶  Starting [{label}]...");
            Console.ResetColor();

            var sw = Stopwatch.StartNew();
            try
            {
                await action();
                sw.Stop();

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"✔  [{label}] completed in {sw.ElapsedMilliseconds} ms.");
                Console.ResetColor();
                await PrintResultSummaryAsync();
            }
            catch (Exception ex)
            {
                sw.Stop();
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"✖  [{label}] failed after {sw.ElapsedMilliseconds} ms.");
                Console.WriteLine($"   Exception: {ex.GetType().Name} – {ex.Message}");
                Console.ResetColor();
            }

            Console.WriteLine();
        }

        // ── Benchmark ─────────────────────────────────────────────────────────

        /// <summary>
        /// Runs all three processing modes sequentially and prints a comparison table.
        ///
        /// Deadlock note: we never block with .Result or .Wait().  Each mode is
        /// awaited in turn, so the main thread is never stalled waiting for a task
        /// that is itself waiting for the main thread – the classic deadlock scenario.
        /// </summary>
        static async Task RunAllAndCompare()
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("══════════════  BENCHMARK COMPARISON  ══════════════");
            Console.ResetColor();

            var processor = new PhoneProcessorEngine();
            var results = new (string Label, long Ms)[3];

            Console.WriteLine();

            // 1 – Synchronous
            Console.WriteLine("  Running Synchronous...");
            var sw = Stopwatch.StartNew();
            processor.ProcessSync("input.txt", "output.txt", "errors.txt");
            sw.Stop();
            results[0] = ("Synchronous", sw.ElapsedMilliseconds);

            // 2 – Asynchronous
            Console.WriteLine("  Running Asynchronous...");
            sw.Restart();
            await processor.ProcessAsync("input.txt", "output.txt", "errors.txt");
            sw.Stop();
            results[1] = ("Asynchronous (async/await)", sw.ElapsedMilliseconds);

            // 3 – Parallel
            Console.WriteLine("  Running Parallel...");
            sw.Restart();
            await processor.ProcessParallelAsync("input.txt", "output.txt", "errors.txt");
            sw.Stop();
            results[2] = ("Parallel (TPL + ThreadPool)", sw.ElapsedMilliseconds);

            // ── Results table ─────────────────────────────────────────────────
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("┌────────────────────────────────────────────────┐");
            Console.WriteLine("│              PERFORMANCE RESULTS                │");
            Console.WriteLine("├────────────────────────────────────────────────┤");
            foreach (var (label, ms) in results)
                Console.WriteLine($"│  {label,-32} {ms,6} ms  │");
            Console.WriteLine("└────────────────────────────────────────────────┘");
            Console.ResetColor();

            long syncMs = results[0].Ms;
            long parallelMs = results[2].Ms;
            if (parallelMs > 0 && syncMs > 0)
            {
                double speedup = syncMs / (double)parallelMs;
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"\n  Parallel is ~{speedup:F1}x faster than Synchronous " +
                                  $"on {Environment.ProcessorCount} logical CPU(s).");
                Console.ResetColor();
            }

            await PrintResultSummaryAsync();
            Console.WriteLine();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        static async Task PrintResultSummaryAsync()
        {
            int valid = 0;
            int invalid = 0;
            try
            {
                if (System.IO.File.Exists("output.txt"))
                    valid = (await System.IO.File.ReadAllLinesAsync("output.txt")).Length;
                if (System.IO.File.Exists("errors.txt"))
                    invalid = (await System.IO.File.ReadAllLinesAsync("errors.txt")).Length;
            }
            catch { /* best-effort */ }

            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine($"  → Valid numbers   → output.txt  : {valid}");
            Console.WriteLine($"  → Invalid numbers → errors.txt  : {invalid}");
            Console.ResetColor();
        }
    }
}