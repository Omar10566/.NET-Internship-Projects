using System;
using System.IO;
using System.Collections.Generic;

namespace PhoneParser
{
    class Program
    {
        static void Main(string[] args)
        {
            string inputPath = "input.txt";
            string outputPath = "output.txt";

            if (!File.Exists(inputPath))
            {
                Console.WriteLine("input.txt not found!");
                return;
            }

            List<string> numbers = PhoneParser.ParseFile(inputPath);

            File.WriteAllLines(outputPath, numbers);

            Console.WriteLine("✅ Parsing complete!");
            Console.WriteLine($"✔ {numbers.Count} unique numbers saved to output.txt");
        }
    }
}