using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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
        private const int MaxDirectoryDepth = 50;

        public MainWindow()
        {
            InitializeComponent();
            DateField.Text = DateTime.Now.ToString("MM-dd-yyyy");
            foreach (var name in SkyCopyHelpers.LoadDiverPresetsFromFile(DiverPresetsPath))
                _diverPresets.Add(name);
            DiverField.ItemsSource = _diverPresets;
            Loaded += (_, _) => ScanForSdCards();
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            ScanForSdCards();
        }

        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(
                "✈ SkyCopy — How to Use\n" +
                "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n\n" +
                "1. Insert an SD card — SkyCopy will auto-detect it and show the files.\n" +
                "   Click ⟳ Refresh if you insert a card while the app is running.\n\n" +
                "2. Fill in the fields:\n" +
                "   • Date — Pre-filled with today's date (MM-dd-yyyy)\n" +
                "   • Jump Number — The jump number for the load\n" +
                "   • Diver — Type a name or pick from saved presets\n\n" +
                "3. Click a video file to select it. Videos show thumbnail previews\n" +
                "   and are sorted newest-first.\n\n" +
                "4. Click 📥 Download to copy the video to your Desktop:\n" +
                "   Desktop / <Date> / Jump<Number> / <Diver>.<ext>\n\n" +
                "Tips:\n" +
                "• Fields persist while the app runs — swap SD cards and just\n" +
                "  change the Diver name to quickly copy each person's video.\n" +
                "• Diver names are saved automatically and appear in the\n" +
                "  dropdown next time. Use ✕ to remove a name.\n" +
                "• Original files on the SD card are never modified or deleted.\n" +
                "• If a file already exists, you'll be asked before overwriting.",
                "SkyCopy Help",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void ScanForSdCards()
        {
            FileTree.Items.Clear();
            _selectedFilePath = null;
            SelectedFileText.Text = "(none)";
            DownloadButton.IsEnabled = false;
            StatusText.Text = "";
            CopyProgress.Visibility = Visibility.Collapsed;
            PreviewPanel.Visibility = Visibility.Collapsed;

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

                foreach (var file in dirInfo.GetFiles().OrderByDescending(f => f.CreationTime))
                {
                    if (file.Attributes.HasFlag(FileAttributes.Hidden) || file.Attributes.HasFlag(FileAttributes.System))
                        continue;

                    var ext = file.Extension.ToLowerInvariant();
                    var isVideo = SkyCopyHelpers.VideoExtensions.Contains(ext);

                    var node = new FileNode
                    {
                        Name = file.Name,
                        FullPath = file.FullName,
                        IsDirectory = false,
                        Icon = isVideo ? "🎬" : "📄",
                        SizeText = SkyCopyHelpers.FormatSize(file.Length),
                        CreatedTime = file.CreationTime.ToString("g"),
                        Thumbnail = isVideo ? ThumbnailExtractor.GetThumbnail(file.FullName, 48) : null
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

                // Show preview for files with thumbnails
                if (node.HasThumbnail)
                {
                    var largeThumbnail = ThumbnailExtractor.GetThumbnail(node.FullPath, 256);
                    PreviewImage.Source = largeThumbnail ?? node.Thumbnail;
                    PreviewFileName.Text = node.Name;
                    PreviewFileInfo.Text = $"{node.SizeText}  •  {node.CreatedTime}";
                    PreviewPanel.Visibility = Visibility.Visible;
                }
                else
                {
                    PreviewPanel.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                _selectedFilePath = null;
                SelectedFileText.Text = "(none)";
                DownloadButton.IsEnabled = false;
                PreviewPanel.Visibility = Visibility.Collapsed;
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
            if (!SkyCopyHelpers.IsValidDate(date))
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
            var safeDate = SkyCopyHelpers.SanitizePath(date);
            var safeJump = "Jump" + SkyCopyHelpers.SanitizePath(jumpNumber);
            var safeDiver = SkyCopyHelpers.SanitizePath(diver);

            if (!SkyCopyHelpers.ValidateSanitizedFields(date, jumpNumber, diver))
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
                                StatusText.Text = $"Copying... {SkyCopyHelpers.FormatSize(copied)} / {SkyCopyHelpers.FormatSize(total)}";
                            });
                        }
                    }
                });

                copySucceeded = true;
                StatusText.Text = $"✅ Copied to {destFile}";
                CopyProgress.Value = 100;
                SkyCopyHelpers.TryAddDiverPreset(_diverPresets, diver);
                SkyCopyHelpers.SaveDiverPresetsToFile(DiverPresetsPath, _diverPresets);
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
                SkyCopyHelpers.TryRemoveDiverPreset(_diverPresets, current);
                SkyCopyHelpers.SaveDiverPresetsToFile(DiverPresetsPath, _diverPresets);
                DiverField.Text = "";
            }
        }
    }

    public class FileNode
    {
        public string Name { get; set; } = "";
        public string FullPath { get; set; } = "";
        public bool IsDirectory { get; set; }
        public string Icon { get; set; } = "";
        public string SizeText { get; set; } = "";
        public string CreatedTime { get; set; } = "";
        public ImageSource? Thumbnail { get; set; }
        public bool HasThumbnail => Thumbnail != null;
        public ObservableCollection<FileNode> Children { get; set; } = new();
    }
}
