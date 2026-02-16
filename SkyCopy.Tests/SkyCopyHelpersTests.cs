using System.Collections.ObjectModel;
using SkyCopy;

namespace SkyCopy.Tests;

public class SanitizePathTests
{
    [Theory]
    [InlineData("Alice", "Alice")]
    [InlineData("Bob Smith", "Bob Smith")]
    [InlineData("02-16-2026", "02-16-2026")]
    [InlineData("jump_1", "jump_1")]
    public void SanitizePath_ValidInput_ReturnsUnchanged(string input, string expected)
    {
        Assert.Equal(expected, SkyCopyHelpers.SanitizePath(input));
    }

    [Fact]
    public void SanitizePath_RemovesInvalidChars()
    {
        var result = SkyCopyHelpers.SanitizePath("file<>name");
        Assert.DoesNotContain("<", result);
        Assert.DoesNotContain(">", result);
        Assert.Equal("filename", result);
    }

    [Fact]
    public void SanitizePath_SlashesRemoved()
    {
        Assert.Equal("", SkyCopyHelpers.SanitizePath("///"));
        Assert.Equal("", SkyCopyHelpers.SanitizePath("\\\\"));
    }

    [Fact]
    public void SanitizePath_EmptyInput_ReturnsEmpty()
    {
        Assert.Equal("", SkyCopyHelpers.SanitizePath(""));
    }

    [Fact]
    public void SanitizePath_OnlyInvalidChars_ReturnsEmpty()
    {
        Assert.Equal("", SkyCopyHelpers.SanitizePath("<>:\"/\\|?*"));
    }

    [Fact]
    public void SanitizePath_MixedValidAndInvalid_KeepsValid()
    {
        Assert.Equal("hello world", SkyCopyHelpers.SanitizePath("he<ll>o w|or?ld"));
    }
}

public class FormatSizeTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(500, "500 B")]
    [InlineData(1023, "1023 B")]
    public void FormatSize_Bytes(long bytes, string expected)
    {
        Assert.Equal(expected, SkyCopyHelpers.FormatSize(bytes));
    }

    [Theory]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048575, "1024.0 KB")]
    public void FormatSize_Kilobytes(long bytes, string expected)
    {
        Assert.Equal(expected, SkyCopyHelpers.FormatSize(bytes));
    }

    [Theory]
    [InlineData(1048576, "1.0 MB")]
    [InlineData(1572864, "1.5 MB")]
    [InlineData(104857600, "100.0 MB")]
    public void FormatSize_Megabytes(long bytes, string expected)
    {
        Assert.Equal(expected, SkyCopyHelpers.FormatSize(bytes));
    }

    [Theory]
    [InlineData(1073741824, "1.00 GB")]
    [InlineData(1610612736, "1.50 GB")]
    [InlineData(10737418240, "10.00 GB")]
    public void FormatSize_Gigabytes(long bytes, string expected)
    {
        Assert.Equal(expected, SkyCopyHelpers.FormatSize(bytes));
    }
}

public class IsValidDateTests
{
    [Theory]
    [InlineData("02-16-2026")]
    [InlineData("12-31-2025")]
    [InlineData("1-1-2026")]
    [InlineData("01-1-2026")]
    [InlineData("1-01-2026")]
    public void IsValidDate_ValidDates_ReturnsTrue(string date)
    {
        Assert.True(SkyCopyHelpers.IsValidDate(date));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("2026-02-16")]
    [InlineData("16-02-2026")]
    [InlineData("13-01-2026")]
    [InlineData("02-32-2026")]
    [InlineData("00-15-2026")]
    public void IsValidDate_InvalidDates_ReturnsFalse(string date)
    {
        Assert.False(SkyCopyHelpers.IsValidDate(date));
    }
}

public class IsVideoFileTests
{
    [Theory]
    [InlineData("video.mp4")]
    [InlineData("clip.MOV")]
    [InlineData("recording.avi")]
    [InlineData("file.MKV")]
    [InlineData("gopro.m4v")]
    [InlineData("footage.mts")]
    [InlineData("scene.m2ts")]
    public void IsVideoFile_VideoExtensions_ReturnsTrue(string fileName)
    {
        Assert.True(SkyCopyHelpers.IsVideoFile(fileName));
    }

    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("document.pdf")]
    [InlineData("readme.txt")]
    [InlineData("image.png")]
    [InlineData("noextension")]
    public void IsVideoFile_NonVideoExtensions_ReturnsFalse(string fileName)
    {
        Assert.False(SkyCopyHelpers.IsVideoFile(fileName));
    }
}

public class ValidateFieldsTests
{
    [Fact]
    public void ValidateFieldsNotEmpty_AllFilled_ReturnsTrue()
    {
        Assert.True(SkyCopyHelpers.ValidateFieldsNotEmpty("02-16-2026", "1", "Alice", out var error));
        Assert.Null(error);
    }

    [Fact]
    public void ValidateFieldsNotEmpty_EmptyDate_ReturnsFalse()
    {
        Assert.False(SkyCopyHelpers.ValidateFieldsNotEmpty("", "1", "Alice", out var error));
        Assert.Equal("Date", error);
    }

    [Fact]
    public void ValidateFieldsNotEmpty_EmptyJump_ReturnsFalse()
    {
        Assert.False(SkyCopyHelpers.ValidateFieldsNotEmpty("02-16-2026", "", "Alice", out var error));
        Assert.Equal("Jump Number", error);
    }

    [Fact]
    public void ValidateFieldsNotEmpty_EmptyDiver_ReturnsFalse()
    {
        Assert.False(SkyCopyHelpers.ValidateFieldsNotEmpty("02-16-2026", "1", "", out var error));
        Assert.Equal("Diver", error);
    }

    [Fact]
    public void ValidateSanitizedFields_ValidInput_ReturnsTrue()
    {
        Assert.True(SkyCopyHelpers.ValidateSanitizedFields("02-16-2026", "1", "Alice"));
    }

    [Fact]
    public void ValidateSanitizedFields_InvalidCharsOnly_ReturnsFalse()
    {
        Assert.False(SkyCopyHelpers.ValidateSanitizedFields("///", "1", "Alice"));
        Assert.False(SkyCopyHelpers.ValidateSanitizedFields("02-16-2026", "///", "Alice"));
        Assert.False(SkyCopyHelpers.ValidateSanitizedFields("02-16-2026", "1", "///"));
    }
}

public class BuildDestinationPathTests
{
    [Fact]
    public void BuildDestinationPath_StandardInput_CorrectStructure()
    {
        var result = SkyCopyHelpers.BuildDestinationPath(
            @"C:\Users\Test\Desktop", "02-16-2026", "1", "Alice", ".mp4");

        Assert.Equal(@"C:\Users\Test\Desktop\02-16-2026\Jump1\Alice.mp4", result);
    }

    [Fact]
    public void BuildDestinationPath_MultiDigitJump_CorrectPrefix()
    {
        var result = SkyCopyHelpers.BuildDestinationPath(
            @"C:\Desktop", "02-16-2026", "12", "Bob", ".mov");

        Assert.Equal(@"C:\Desktop\02-16-2026\Jump12\Bob.mov", result);
    }

    [Fact]
    public void BuildDestinationPath_SanitizesInputs()
    {
        var result = SkyCopyHelpers.BuildDestinationPath(
            @"C:\Desktop", "02<>16", "1?", "Al|ice", ".mp4");

        Assert.Equal(@"C:\Desktop\0216\Jump1\Alice.mp4", result);
    }
}

public class DiverPresetTests
{
    [Fact]
    public void TryAddDiverPreset_NewName_AddsAndReturnsTrue()
    {
        var presets = new ObservableCollection<string>();
        Assert.True(SkyCopyHelpers.TryAddDiverPreset(presets, "Alice"));
        Assert.Contains("Alice", presets);
    }

    [Fact]
    public void TryAddDiverPreset_DuplicateName_ReturnsFalse()
    {
        var presets = new ObservableCollection<string> { "Alice" };
        Assert.False(SkyCopyHelpers.TryAddDiverPreset(presets, "Alice"));
        Assert.Single(presets);
    }

    [Fact]
    public void TryAddDiverPreset_CaseInsensitiveDuplicate_ReturnsFalse()
    {
        var presets = new ObservableCollection<string> { "Alice" };
        Assert.False(SkyCopyHelpers.TryAddDiverPreset(presets, "alice"));
        Assert.False(SkyCopyHelpers.TryAddDiverPreset(presets, "ALICE"));
        Assert.Single(presets);
    }

    [Fact]
    public void TryAddDiverPreset_EmptyName_ReturnsFalse()
    {
        var presets = new ObservableCollection<string>();
        Assert.False(SkyCopyHelpers.TryAddDiverPreset(presets, ""));
        Assert.False(SkyCopyHelpers.TryAddDiverPreset(presets, "   "));
        Assert.Empty(presets);
    }

    [Fact]
    public void TryAddDiverPreset_TrimsWhitespace()
    {
        var presets = new ObservableCollection<string>();
        SkyCopyHelpers.TryAddDiverPreset(presets, "  Alice  ");
        Assert.Contains("Alice", presets);
    }

    [Fact]
    public void TryAddDiverPreset_SortsAlphabetically()
    {
        var presets = new ObservableCollection<string>();
        SkyCopyHelpers.TryAddDiverPreset(presets, "Charlie");
        SkyCopyHelpers.TryAddDiverPreset(presets, "Alice");
        SkyCopyHelpers.TryAddDiverPreset(presets, "Bob");

        Assert.Equal(new[] { "Alice", "Bob", "Charlie" }, presets);
    }

    [Fact]
    public void TryRemoveDiverPreset_ExistingName_RemovesAndReturnsTrue()
    {
        var presets = new ObservableCollection<string> { "Alice", "Bob" };
        Assert.True(SkyCopyHelpers.TryRemoveDiverPreset(presets, "Alice"));
        Assert.DoesNotContain("Alice", presets);
        Assert.Single(presets);
    }

    [Fact]
    public void TryRemoveDiverPreset_CaseInsensitive_Removes()
    {
        var presets = new ObservableCollection<string> { "Alice" };
        Assert.True(SkyCopyHelpers.TryRemoveDiverPreset(presets, "alice"));
        Assert.Empty(presets);
    }

    [Fact]
    public void TryRemoveDiverPreset_NonExistent_ReturnsFalse()
    {
        var presets = new ObservableCollection<string> { "Alice" };
        Assert.False(SkyCopyHelpers.TryRemoveDiverPreset(presets, "Bob"));
        Assert.Single(presets);
    }
}

public class DiverPresetPersistenceTests : IDisposable
{
    private readonly string _tempFile;

    public DiverPresetPersistenceTests()
    {
        _tempFile = Path.GetTempFileName();
    }

    public void Dispose()
    {
        if (File.Exists(_tempFile)) File.Delete(_tempFile);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var names = new[] { "Charlie", "Alice", "Bob" };
        SkyCopyHelpers.SaveDiverPresetsToFile(_tempFile, names);

        var loaded = SkyCopyHelpers.LoadDiverPresetsFromFile(_tempFile);
        Assert.Equal(new[] { "Alice", "Bob", "Charlie" }, loaded);
    }

    [Fact]
    public void LoadFromNonExistentFile_ReturnsEmpty()
    {
        var loaded = SkyCopyHelpers.LoadDiverPresetsFromFile(@"C:\nonexistent\file.json");
        Assert.Empty(loaded);
    }

    [Fact]
    public void LoadFromInvalidJson_ReturnsEmpty()
    {
        File.WriteAllText(_tempFile, "not valid json!!!");
        var loaded = SkyCopyHelpers.LoadDiverPresetsFromFile(_tempFile);
        Assert.Empty(loaded);
    }

    [Fact]
    public void LoadFromEmptyArray_ReturnsEmpty()
    {
        File.WriteAllText(_tempFile, "[]");
        var loaded = SkyCopyHelpers.LoadDiverPresetsFromFile(_tempFile);
        Assert.Empty(loaded);
    }
}

public class FileNodeTests
{
    [Fact]
    public void FileNode_DefaultValues()
    {
        var node = new FileNode();
        Assert.Equal("", node.Name);
        Assert.Equal("", node.FullPath);
        Assert.False(node.IsDirectory);
        Assert.Equal("", node.Icon);
        Assert.Equal("", node.SizeText);
        Assert.NotNull(node.Children);
        Assert.Empty(node.Children);
    }

    [Fact]
    public void FileNode_CanAddChildren()
    {
        var parent = new FileNode { Name = "root", IsDirectory = true };
        var child = new FileNode { Name = "file.mp4", IsDirectory = false };
        parent.Children.Add(child);

        Assert.Single(parent.Children);
        Assert.Equal("file.mp4", parent.Children[0].Name);
    }

    [Fact]
    public void FileNode_NestedChildren()
    {
        var root = new FileNode { Name = "root", IsDirectory = true };
        var dir = new FileNode { Name = "DCIM", IsDirectory = true };
        var file = new FileNode { Name = "video.mp4", IsDirectory = false };

        dir.Children.Add(file);
        root.Children.Add(dir);

        Assert.Single(root.Children);
        Assert.Single(root.Children[0].Children);
        Assert.Equal("video.mp4", root.Children[0].Children[0].Name);
    }
}
