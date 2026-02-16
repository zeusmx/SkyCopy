using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SkyCopy
{
    public static class SkyCopyHelpers
    {
        private static readonly string[] DateFormats =
            { "MM-dd-yyyy", "M-d-yyyy", "MM-d-yyyy", "M-dd-yyyy" };

        public static readonly string[] VideoExtensions =
            { ".mp4", ".mov", ".avi", ".mkv", ".wmv", ".flv", ".m4v", ".mpg", ".mpeg", ".mts", ".m2ts", ".3gp" };

        public static string SanitizePath(string input)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return new string(input.Where(c => !invalid.Contains(c)).ToArray());
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }

        public static bool IsValidDate(string date)
        {
            return DateTime.TryParseExact(date, DateFormats,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        }

        public static bool IsVideoFile(string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            return VideoExtensions.Contains(ext);
        }

        public static string BuildDestinationPath(string desktopPath, string date, string jumpNumber, string diver, string sourceExtension)
        {
            var safeDate = SanitizePath(date);
            var safeJump = "Jump" + SanitizePath(jumpNumber);
            var safeDiver = SanitizePath(diver);
            var destFolder = Path.Combine(desktopPath, safeDate, safeJump);
            return Path.Combine(destFolder, safeDiver + sourceExtension);
        }

        public static bool ValidateFieldsNotEmpty(string date, string jumpNumber, string diver, out string? errorField)
        {
            if (string.IsNullOrEmpty(date)) { errorField = "Date"; return false; }
            if (string.IsNullOrEmpty(jumpNumber)) { errorField = "Jump Number"; return false; }
            if (string.IsNullOrEmpty(diver)) { errorField = "Diver"; return false; }
            errorField = null;
            return true;
        }

        public static bool ValidateSanitizedFields(string date, string jumpNumber, string diver)
        {
            return !string.IsNullOrWhiteSpace(SanitizePath(date))
                && !string.IsNullOrWhiteSpace(SanitizePath(jumpNumber))
                && !string.IsNullOrWhiteSpace(SanitizePath(diver));
        }

        public static List<string> LoadDiverPresetsFromFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    var names = JsonSerializer.Deserialize<string[]>(json);
                    if (names != null)
                        return names.OrderBy(n => n).ToList();
                }
            }
            catch { }
            return new List<string>();
        }

        public static void SaveDiverPresetsToFile(string path, IEnumerable<string> presets)
        {
            try
            {
                var json = JsonSerializer.Serialize(presets.OrderBy(n => n).ToArray());
                File.WriteAllText(path, json);
            }
            catch { }
        }

        public static bool TryAddDiverPreset(ObservableCollection<string> presets, string name)
        {
            var trimmed = name.Trim();
            if (string.IsNullOrEmpty(trimmed)) return false;
            if (presets.Any(n => n.Equals(trimmed, StringComparison.OrdinalIgnoreCase))) return false;

            presets.Add(trimmed);

            // Sort in place
            var sorted = presets.OrderBy(n => n).ToList();
            presets.Clear();
            foreach (var n in sorted)
                presets.Add(n);

            return true;
        }

        public static bool TryRemoveDiverPreset(ObservableCollection<string> presets, string name)
        {
            var match = presets.FirstOrDefault(n => n.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match == null) return false;
            presets.Remove(match);
            return true;
        }
    }
}
