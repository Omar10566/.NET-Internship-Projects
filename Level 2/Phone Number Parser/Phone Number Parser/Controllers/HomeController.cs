using Microsoft.AspNetCore.Mvc;
using PhoneParserWeb.Models;
using System.Text;

namespace PhoneParserWeb.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Upload(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return View("Index");

            var numbers = new HashSet<string>();

            using (var reader = new StreamReader(file.OpenReadStream()))
            {
                while (!reader.EndOfStream)
                {
                    var line = await reader.ReadLineAsync();
                    var normalized = PhoneParser.Normalize(line);

                    if (!string.IsNullOrEmpty(normalized))
                        numbers.Add(normalized);
                }
            }

            return View("Result", numbers.ToList());
        }

        [HttpPost]
        public IActionResult Download(List<string> numbers)
        {
            if (numbers == null || numbers.Count == 0)
                return RedirectToAction("Index");

            var content = string.Join("\n", numbers);
            var bytes = Encoding.UTF8.GetBytes(content);

            return File(bytes, "text/plain", "parsed_numbers.txt");
        }
    }
}