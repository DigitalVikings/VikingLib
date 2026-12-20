using System;
using System.Collections.Generic;
using System.IO;

namespace TooltipPreviewer
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var projectDir = ResolveProjectDirectory();
            var yamlPath = Path.Combine(projectDir, "test-items.yaml");
            var outputPath = Path.Combine(projectDir, "preview.html");

            var items = TestItemYamlParser.ParseFile(yamlPath);
            var contributors = new List<INamedPreviewContributor>
            {
                new VikingWeaponsContributor(),
                new VikingNutritionContributor(),
                new VikingClimateContributor(),
                new VikingSkillsContributor()
            };

            var html = HtmlPreviewGenerator.GenerateHtml(items, contributors);
            File.WriteAllText(outputPath, html);

            Console.WriteLine($"Generated {outputPath} ({items.Count} items, {contributors.Count} contributors).");
            return 0;
        }

        private static string ResolveProjectDirectory()
        {
            // When run via `dotnet run --project VikingLib/tools/TooltipPreviewer`,
            // AppContext.BaseDirectory is .../bin/Debug/net8.0/
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "TooltipPreviewer.csproj")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            return Directory.GetCurrentDirectory();
        }
    }
}
