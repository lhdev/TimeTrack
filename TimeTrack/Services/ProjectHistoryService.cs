using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TimeTrack.Services
{
    internal static class ProjectHistoryService
    {
        private const string HistoryFileName = "recent_projects.txt";
        private const int MaxProjects = 3;

        public static IEnumerable<string> LoadRecentProjects()
        {
            string path = GetHistoryFilePath();
            if (!File.Exists(path))
                return Enumerable.Empty<string>();

            return File.ReadAllLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxProjects);
        }

        public static void SaveRecentProjects(IEnumerable<string> recentProjects)
        {
            string path = GetHistoryFilePath();
            string directory = Path.GetDirectoryName(path);
            if (!Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllLines(path, recentProjects.Take(MaxProjects));
        }

        private static string GetHistoryFilePath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appFolder = Path.Combine(appData, "TimeTrack");
            return Path.Combine(appFolder, HistoryFileName);
        }
    }
}
