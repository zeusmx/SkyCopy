using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace SkyCopy
{
    public partial class MainWindow : Window
    {
        private string? _selectedFilePath;
        private static readonly string[] VideoExtensions =
            { ".mp4", ".mov", ".avi", ".mkv", ".wmv", ".flv", ".m4v", ".mpg", ".mpeg", ".mts", ".m2ts", ".3gp" };

        public MainWindow()
        {
            InitializeComponent();
            DateField.Text = DateTime.Now.ToString("MM-dd-yyyy");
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

                LoadChildren(root);
                FileTree.Items.Add(root);
            }
        }

        private void LoadChildren(FileNode parent)
        {
            if (!parent.IsDirectory) return;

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
                    LoadChildren(node);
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
                DownloadButton.IsEnabled = true;
            }
            else
            {
                _selectedFilePath = null;
                SelectedFileText.Text = "(none)";
                DownloadButton.IsEnabled = false;
            }
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            // Validate inputs
            var date = DateField.Text.Trim();
            var jumpNumber = JumpNumberField.Text.Trim();
            var diver = DiverField.Text.Trim();

            if (string.IsNullOrEmpty(date))
            {
                MessageBox.Show("Please enter a Date.", "Missing Field", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrEmpty(jumpNumber))
            {
                MessageBox.Show("Please enter a Jump Number.", "Missing Field", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrEmpty(diver))
            {
                MessageBox.Show("Please enter a Diver name.", "Missing Field", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrEmpty(_selectedFilePath) || !File.Exists(_selectedFilePath))
            {
                MessageBox.Show("Please select a valid file.", "No File Selected", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Sanitize folder/file names
            var safeDate = SanitizePath(date);
            var safeJump = "Jump" + SanitizePath(jumpNumber);
            var safeDiver = SanitizePath(diver);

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
                if (result != MessageBoxResult.Yes) return;
            }

            // Create directory structure
            Directory.CreateDirectory(destFolder);

            // Copy file with progress
            DownloadButton.IsEnabled = false;
            CopyProgress.Visibility = Visibility.Visible;
            CopyProgress.Value = 0;
            StatusText.Text = "Copying...";

            try
            {
                var sourceInfo = new FileInfo(_selectedFilePath);
                var totalBytes = sourceInfo.Length;

                await Task.Run(() =>
                {
                    using var sourceStream = new FileStream(_selectedFilePath, FileMode.Open, FileAccess.Read);
                    using var destStream = new FileStream(destFile, FileMode.Create, FileAccess.Write);

                    var buffer = new byte[1024 * 1024]; // 1 MB buffer
                    long copiedBytes = 0;
                    int bytesRead;

                    while ((bytesRead = sourceStream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        destStream.Write(buffer, 0, bytesRead);
                        copiedBytes += bytesRead;
                        var progress = totalBytes > 0 ? (double)copiedBytes / totalBytes * 100 : 100;

                        Dispatcher.Invoke(() =>
                        {
                            CopyProgress.Value = progress;
                            StatusText.Text = $"Copying... {FormatSize(copiedBytes)} / {FormatSize(totalBytes)}";
                        });
                    }
                });

                StatusText.Text = $"✅ Copied to {destFile}";
                CopyProgress.Value = 100;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error copying file:\n{ex.Message}", "Copy Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                StatusText.Text = "❌ Copy failed.";
            }
            finally
            {
                DownloadButton.IsEnabled = true;
                await Task.Delay(3000);
                CopyProgress.Visibility = Visibility.Collapsed;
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
