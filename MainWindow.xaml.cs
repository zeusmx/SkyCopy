using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace SkyCopy
{
    public partial class MainWindow : Window
    {
        private string? _selectedFilePath;
        private bool _isCopying;
        private CancellationTokenSource? _hideProgressCts;
        private readonly ObservableCollection<string> _diverPresets = new();
        private static readonly string DiverPresetsPath = Path.Combine(
            AppContext.BaseDirectory, "divers.json");
        private static readonly string[] VideoExtensions =
            { ".mp4", ".mov", ".avi", ".mkv", ".wmv", ".flv", ".m4v", ".mpg", ".mpeg", ".mts", ".m2ts", ".3gp" };
        private const int MaxDirectoryDepth = 50;

        public MainWindow()
        {
            InitializeComponent();
            DateField.Text = DateTime.Now.ToString("MM-dd-yyyy");
            LoadDiverPresets();
            DiverField.ItemsSource = _diverPresets;
            Loaded += (_, _) => ScanForSdCards();
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            ScanForSdCards();
        }

        private void ScanForSdCards()
        {
            FileTree.Items.Clear();
            _selectedFilePath = null;
            SelectedFileText.Text = "(none)";
            DownloadButton.IsEnabled = false;
            StatusText.Text = "";
            CopyProgress.Visibility = Visibility.Collapsed;

            var removableDrives = DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType == DriveType.Removable)
                .ToList();

            if (removableDrives.Count == 0)
            {
                NoSdCardMessage.Visibility = Visibility.Visible;
                return;
            }

            NoSdCardMessage.Visibility = Visibility.Collapsed;

            foreach (var drive in removableDrives)
            {
                var label = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                    ? drive.Name
                    : $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})";

                var root = new FileNode
                {
                    Name = label,
                    FullPath = drive.RootDirectory.FullName,
                    IsDirectory = true,
                    Icon = "💾"
                };

                LoadChildren(root, 0);
                FileTree.Items.Add(root);
            }
        }

        private void LoadChildren(FileNode parent, int depth)
        {
            if (!parent.IsDirectory || depth > MaxDirectoryDepth) return;

            try
            {
                var dirInfo = new DirectoryInfo(parent.FullPath);

                foreach (var dir in dirInfo.GetDirectories().OrderBy(d => d.Name))
                {
                    if (dir.Attributes.HasFlag(FileAttributes.Hidden) || dir.Attributes.HasFlag(FileAttributes.System))
                        continue;

                    var node = new FileNode
                    {
                        Name = dir.Name,
                        FullPath = dir.FullName,
                        IsDirectory = true,
                        Icon = "📁"
                    };
                    LoadChildren(node, depth + 1);
                    parent.Children.Add(node);
                }

                foreach (var file in dirInfo.GetFiles().OrderBy(f => f.Name))
                {
                    if (file.Attributes.HasFlag(FileAttributes.Hidden) || file.Attributes.HasFlag(FileAttributes.System))
                        continue;

                    var ext = file.Extension.ToLowerInvariant();
                    var isVideo = VideoExtensions.Contains(ext);

                    var node = new FileNode
                    {
                        Name = file.Name,
                        FullPath = file.FullName,
                        IsDirectory = false,
                        Icon = isVideo ? "🎬" : "📄",
                        SizeText = FormatSize(file.Length)
                    };
                    parent.Children.Add(node);
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        private void FileTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is FileNode node && !node.IsDirectory)
            {
                _selectedFilePath = node.FullPath;
                SelectedFileText.Text = node.FullPath;
                DownloadButton.IsEnabled = !_isCopying;
            }
            else
            {
                _selectedFilePath = null;
                SelectedFileText.Text = "(none)";
                DownloadButton.IsEnabled = false;
            }
            StatusText.Text = "";
            CopyProgress.Visibility = Visibility.Collapsed;
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isCopying) return;

            // Disable immediately to prevent double-click
            DownloadButton.IsEnabled = false;

            // Validate inputs
            var date = DateField.Text.Trim();
            var jumpNumber = JumpNumberField.Text.Trim();
            var diver = DiverField.Text.Trim();

            if (string.IsNullOrEmpty(date))
            {
                MessageBox.Show("Please enter a Date.", "Missing Field", MessageBoxButton.OK, MessageBoxImage.Warning);
                DownloadButton.IsEnabled = true;
                return;
            }
            if (!DateTime.TryParseExact(date, new[] { "MM-dd-yyyy", "M-d-yyyy", "MM-d-yyyy", "M-dd-yyyy" },
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                MessageBox.Show("Please enter a valid date in MM-dd-yyyy format.", "Invalid Date",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                DownloadButton.IsEnabled = true;
                return;
            }
            if (string.IsNullOrEmpty(jumpNumber))
            {
                MessageBox.Show("Please enter a Jump Number.", "Missing Field", MessageBoxButton.OK, MessageBoxImage.Warning);
                DownloadButton.IsEnabled = true;
                return;
            }
            if (string.IsNullOrEmpty(diver))
            {
                MessageBox.Show("Please enter a Diver name.", "Missing Field", MessageBoxButton.OK, MessageBoxImage.Warning);
                DownloadButton.IsEnabled = true;
                return;
            }
            if (string.IsNullOrEmpty(_selectedFilePath) || !File.Exists(_selectedFilePath))
            {
                MessageBox.Show("Please select a valid file.", "No File Selected", MessageBoxButton.OK, MessageBoxImage.Warning);
                DownloadButton.IsEnabled = true;
                return;
            }

            // Sanitize folder/file names
            var safeDate = SanitizePath(date);
            var safeJump = "Jump" + SanitizePath(jumpNumber);
            var safeDiver = SanitizePath(diver);

            if (string.IsNullOrWhiteSpace(safeDate) || string.IsNullOrWhiteSpace(SanitizePath(jumpNumber)) || string.IsNullOrWhiteSpace(safeDiver))
            {
                MessageBox.Show("One or more fields contain only invalid characters.\nPlease use letters, numbers, or common symbols.",
                    "Invalid Input", MessageBoxButton.OK, MessageBoxImage.Warning);
                DownloadButton.IsEnabled = true;
                return;
            }

            var ext = Path.GetExtension(_selectedFilePath);
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var destFolder = Path.Combine(desktopPath, safeDate, safeJump);
            var destFile = Path.Combine(destFolder, safeDiver + ext);

            // Check if file already exists
            if (File.Exists(destFile))
            {
                var result = MessageBox.Show(
                    $"File already exists:\n{destFile}\n\nOverwrite?",
                    "File Exists", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                {
                    DownloadButton.IsEnabled = true;
                    return;
                }
            }

            // Create directory structure
            Directory.CreateDirectory(destFolder);

            // Cancel any pending progress bar hide
            _hideProgressCts?.Cancel();
            _hideProgressCts = new CancellationTokenSource();
            var hideCts = _hideProgressCts;

            // Copy file with progress
            _isCopying = true;
            CopyProgress.Visibility = Visibility.Visible;
            CopyProgress.Value = 0;
            StatusText.Text = "Copying...";

            var sourcePath = _selectedFilePath;
            var copySucceeded = false;

            try
            {
                var sourceInfo = new FileInfo(sourcePath);
                var totalBytes = sourceInfo.Length;
                long lastUpdateBytes = 0;

                await Task.Run(() =>
                {
                    using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read);
                    using var destStream = new FileStream(destFile, FileMode.Create, FileAccess.Write);

                    var buffer = new byte[1024 * 1024]; // 1 MB buffer
                    long copiedBytes = 0;
                    int bytesRead;

                    while ((bytesRead = sourceStream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        destStream.Write(buffer, 0, bytesRead);
                        copiedBytes += bytesRead;

                        // Throttle UI updates to every 4 MB
                        if (copiedBytes - lastUpdateBytes >= 4 * 1024 * 1024 || copiedBytes == totalBytes)
                        {
                            lastUpdateBytes = copiedBytes;
                            var progress = totalBytes > 0 ? (double)copiedBytes / totalBytes * 100 : 100;
                            var copied = copiedBytes;
                            var total = totalBytes;

                            Dispatcher.InvokeAsync(() =>
                            {
                                CopyProgress.Value = progress;
                                StatusText.Text = $"Copying... {FormatSize(copied)} / {FormatSize(total)}";
                            });
                        }
                    }
                });

                copySucceeded = true;
                StatusText.Text = $"✅ Copied to {destFile}";
                CopyProgress.Value = 100;
                AddDiverPreset(diver);
            }
            catch (FileNotFoundException)
            {
                MessageBox.Show("Source file not found. The SD card may have been removed.",
                    "Copy Error", MessageBoxButton.OK, MessageBoxImage.Error);
                StatusText.Text = "❌ Copy failed — source file not found.";
            }
            catch (IOException ex)
            {
                MessageBox.Show($"I/O error during copy:\n{ex.Message}", "Copy Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                StatusText.Text = "❌ Copy failed — I/O error.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error copying file:\n{ex.Message}", "Copy Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                StatusText.Text = "❌ Copy failed.";
            }
            finally
            {
                // Delete incomplete file on failure
                if (!copySucceeded && File.Exists(destFile))
                {
                    try { File.Delete(destFile); } catch { }
                }

                _isCopying = false;
                DownloadButton.IsEnabled = _selectedFilePath != null;

                // Hide progress bar after delay, cancellable if a new copy starts
                try
                {
                    await Task.Delay(3000, hideCts.Token);
                    CopyProgress.Visibility = Visibility.Collapsed;
                }
                catch (TaskCanceledException) { }
            }
        }

        private void LoadDiverPresets()
        {
            try
            {
                if (File.Exists(DiverPresetsPath))
                {
                    var json = File.ReadAllText(DiverPresetsPath);
                    var names = JsonSerializer.Deserialize<string[]>(json);
                    if (names != null)
                    {
                        foreach (var name in names.OrderBy(n => n))
                            _diverPresets.Add(name);
                    }
                }
            }
            catch { }
        }

        private void SaveDiverPresets()
        {
            try
            {
                var json = JsonSerializer.Serialize(_diverPresets.OrderBy(n => n).ToArray());
                File.WriteAllText(DiverPresetsPath, json);
            }
            catch { }
        }

        private void AddDiverPreset(string name)
        {
            var trimmed = name.Trim();
            if (string.IsNullOrEmpty(trimmed)) return;
            if (_diverPresets.Any(n => n.Equals(trimmed, StringComparison.OrdinalIgnoreCase))) return;

            _diverPresets.Add(trimmed);
            SortDiverPresets();
            SaveDiverPresets();
        }

        private void SortDiverPresets()
        {
            var sorted = _diverPresets.OrderBy(n => n).ToList();
            _diverPresets.Clear();
            foreach (var name in sorted)
                _diverPresets.Add(name);
        }

        private void RemoveDiverButton_Click(object sender, RoutedEventArgs e)
        {
            var current = DiverField.Text?.Trim();
            if (string.IsNullOrEmpty(current)) return;

            var match = _diverPresets.FirstOrDefault(n => n.Equals(current, StringComparison.OrdinalIgnoreCase));
            if (match == null)
            {
                MessageBox.Show($"\"{current}\" is not in the presets list.", "Not Found",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show($"Remove \"{match}\" from diver presets?",
                "Remove Diver", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                _diverPresets.Remove(match);
                SaveDiverPresets();
                DiverField.Text = "";
            }
        }

        private static string SanitizePath(string input)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return new string(input.Where(c => !invalid.Contains(c)).ToArray());
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }

    public class FileNode
    {
        public string Name { get; set; } = "";
        public string FullPath { get; set; } = "";
        public bool IsDirectory { get; set; }
        public string Icon { get; set; } = "";
        public string SizeText { get; set; } = "";
        public ObservableCollection<FileNode> Children { get; set; } = new();
    }
}
