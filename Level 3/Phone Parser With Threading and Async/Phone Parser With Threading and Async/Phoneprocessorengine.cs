using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PhoneProcessor.FileHandling;
using PhoneProcessor.Parsing;

namespace PhoneProcessor.Processing
{
    /// <summary>
    /// Core engine that orchestrates reading, parsing, and writing phone numbers.
    ///
    /// Three execution strategies are provided:
    ///   1. ProcessSync          – baseline sequential processing
    ///   2. ProcessAsync         – I/O-async with sequential CPU work
    ///   3. ProcessParallelAsync – async I/O + TPL Parallel + ThreadPool workers
    ///
    /// ── Thread-safety approach ─────────────────────────────────────────────
    ///   • Parsing is pure/stateless → no shared state → no locking needed.
    ///   • Result accumulation uses ConcurrentBag<T> (lock-free, thread-safe).
    ///   • File writing is performed AFTER all threads finish, on a single thread.
    ///     This eliminates the classic "concurrent write" race condition entirely.
    ///
    /// ── Deadlock avoidance ────────────────────────────────────────────────
    ///   • No code ever calls .Result or .Wait() on a Task; everything awaits.
    ///   • Parallel.ForEachAsync uses the current SynchronizationContext-free
    ///     pool threads, so there is no captured context that could deadlock.
    ///   • The background-worker pattern uses Task.Run (ThreadPool) and is
    ///     awaited – no blocking calls on the UI/main thread.
    /// </summary>
    public class PhoneProcessorEngine
    {
        // ─────────────────────────────────────────────────────────────────────
        // 1. Synchronous processing (baseline)
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Reads, parses, and writes entirely on the calling thread.
        /// Used as the performance baseline.
        /// </summary>
        public void ProcessSync(string inputPath, string outputPath, string errorPath)
        {
            Console.WriteLine("  [Sync] Reading file...");
            List<string> lines = FileManager.ReadLinesSync(inputPath);
            Console.WriteLine($"  [Sync] Parsing {lines.Count} numbers...");

            var valid = new List<string>();
            var invalid = new List<string>();

            foreach (var line in lines)
            {
                var result = PhoneParser.Parse(line);
                if (result.IsValid)
                    valid.Add(result.Normalized);
                else
                    invalid.Add($"{result.Original} | ERROR: {result.ErrorReason}");
            }

            Console.WriteLine("  [Sync] Writing results...");
            FileManager.WriteResultsSync(outputPath, valid);
            FileManager.WriteResultsSync(errorPath, invalid);
            Console.WriteLine($"  [Sync] Done. Valid={valid.Count}, Invalid={invalid.Count}");
        }

        // ─────────────────────────────────────────────────────────────────────
        // 2. Asynchronous processing (async/await)
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// File I/O is awaited asynchronously (non-blocking); CPU parsing runs
        /// sequentially on the continuation thread.
        ///
        /// Benefit over sync: the calling thread is freed during I/O waits, making
        /// this model ideal for server scenarios with many concurrent requests.
        /// </summary>
        public async Task ProcessAsync(string inputPath, string outputPath, string errorPath)
        {
            Console.WriteLine("  [Async] Reading file asynchronously...");
            List<string> lines = await FileManager.ReadLinesAsync(inputPath);
            Console.WriteLine($"  [Async] Parsing {lines.Count} numbers...");

            var valid = new List<string>();
            var invalid = new List<string>();

            foreach (var line in lines)
            {
                var result = PhoneParser.Parse(line);
                if (result.IsValid)
                    valid.Add(result.Normalized);
                else
                    invalid.Add($"{result.Original} | ERROR: {result.ErrorReason}");
            }

            // Simulate a background-worker side effect (e.g., audit logging)
            // using Task.Run so it doesn't block the main flow.
            var backgroundAuditTask = RunBackgroundAuditAsync(valid.Count, invalid.Count);

            Console.WriteLine("  [Async] Writing results asynchronously...");
            await Task.WhenAll(
                FileManager.WriteResultsAsync(outputPath, valid),
                FileManager.WriteResultsAsync(errorPath, invalid),
                backgroundAuditTask         // await all three concurrently
            );

            Console.WriteLine($"  [Async] Done. Valid={valid.Count}, Invalid={invalid.Count}");
        }

        // ─────────────────────────────────────────────────────────────────────
        // 3. Parallel processing (TPL + ThreadPool + ConcurrentBag)
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Reads asynchronously, then fans out parsing across all available CPU
        /// cores using Parallel.ForEachAsync (TPL) with ThreadPool workers.
        ///
        /// Results are collected in ConcurrentBag (lock-free) to prevent race
        /// conditions. Writing happens after all workers finish.
        ///
        /// Degree of parallelism is capped at Environment.ProcessorCount to avoid
        /// over-subscribing the thread pool and causing contention.
        /// </summary>
        public async Task ProcessParallelAsync(string inputPath, string outputPath, string errorPath)
        {
            Console.WriteLine("  [Parallel] Reading file asynchronously...");
            List<string> lines = await FileManager.ReadLinesAsync(inputPath);

            int workerCount = Math.Max(1, Environment.ProcessorCount);
            Console.WriteLine($"  [Parallel] Parsing {lines.Count} numbers on up to {workerCount} threads...");

            // ConcurrentBag is a lock-free, unordered thread-safe collection.
            // Multiple threads can Add() simultaneously without a lock.
            var validBag = new ConcurrentBag<string>();
            var invalidBag = new ConcurrentBag<string>();

            // Progress reporting via Interlocked (atomic, no lock needed)
            int processed = 0;

            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = workerCount
            };

            // Parallel.ForEachAsync schedules each iteration on a ThreadPool worker.
            // Each lambda is a ValueTask – if parsing is fast it completes synchronously
            // without even allocating a Task object.
            await Parallel.ForEachAsync(lines, options, (line, ct) =>
            {
                // PhoneParser.Parse is stateless/pure – no shared mutation → no lock needed
                var result = PhoneParser.Parse(line);

                if (result.IsValid)
                    validBag.Add(result.Normalized);
                else
                    invalidBag.Add($"{result.Original} | ERROR: {result.ErrorReason}");

                // Interlocked.Increment is an atomic CPU instruction – no lock needed
                int count = Interlocked.Increment(ref processed);
                if (count % 500 == 0)
                    ReportProgress(count, lines.Count);

                return ValueTask.CompletedTask;
            });

            Console.WriteLine($"  [Parallel] All workers finished. Writing results...");

            // Materialise bags to lists (ordering not guaranteed, but that's fine for our use case)
            var validList = validBag.ToList();
            var invalidList = invalidBag.ToList();

            // Write both files concurrently using Task.WhenAll
            await Task.WhenAll(
                FileManager.WriteResultsAsync(outputPath, validList),
                FileManager.WriteResultsAsync(errorPath, invalidList)
            );

            Console.WriteLine($"  [Parallel] Done. Valid={validList.Count}, Invalid={invalidList.Count}");
        }

        // ─────────────────────────────────────────────────────────────────────
        // Background worker equivalent
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Simulates a BackgroundWorker pattern using Task.Run on the ThreadPool.
        ///
        /// In production this might write to a remote audit service, send an email,
        /// update a database, etc.  Because it runs on the ThreadPool and is awaited
        /// (not fire-and-forget), the caller can be sure it completes before the
        /// application exits.
        ///
        /// Deadlock note: Task.Run uses a pool thread with no SynchronizationContext,
        /// so there is zero risk of a context deadlock here.
        /// </summary>
        private static Task RunBackgroundAuditAsync(int validCount, int invalidCount) =>
            Task.Run(() =>
            {
                // Simulate I/O latency (e.g. writing to a remote audit log)
                Thread.Sleep(5);

                string stamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss UTC");
                string logLine = $"[AUDIT {stamp}] Processed batch – valid={validCount}, invalid={invalidCount}";

                // Console.WriteLine is thread-safe on .NET 5+
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine($"  {logLine}");
                Console.ResetColor();
            });

        // ─────────────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────────────

        private static void ReportProgress(int done, int total)
        {
            double pct = done / (double)total * 100;
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"  [Parallel] Progress: {done}/{total} ({pct:F0}%)");
            Console.ResetColor();
        }
    }
}