using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaSorter.Models;
using MediaSorter.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using LibVLCSharp.Shared;

namespace MediaSorter.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private LibVLC? _libVLC;
    
    public MediaPlayer? MediaPlayer { get; }

    public MainWindowViewModel()
    {
        try
        {
            _libVLC = new LibVLC();
            MediaPlayer = new MediaPlayer(_libVLC);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to instantiate LibVLC: {ex}");
        }
    }

    [ObservableProperty]
    private string _currentDirectory = string.Empty;

    [ObservableProperty]
    private ObservableCollection<CategorySortConfig> _quickSortConfigs = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMedia))]
    [NotifyPropertyChangedFor(nameof(ShowNoMediaWatermark))]
    [NotifyPropertyChangedFor(nameof(MediaCountText))]
    private ObservableCollection<MediaItem> _mediaItems = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMedia))]
    [NotifyPropertyChangedFor(nameof(ShowNoMediaWatermark))]
    [NotifyPropertyChangedFor(nameof(MediaCountText))]
    private int _currentMediaIndex = -1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImage))]
    [NotifyPropertyChangedFor(nameof(IsVideo))]
    [NotifyPropertyChangedFor(nameof(IsText))]
    [NotifyPropertyChangedFor(nameof(HasMedia))]
    [NotifyPropertyChangedFor(nameof(ShowNoMediaWatermark))]
    private MediaItem? _currentMedia;

    [ObservableProperty]
    private string _currentTextContent = string.Empty;

    private readonly Stack<MoveRecord> _undoStack = new();
    public bool CanUndo => _undoStack.Count > 0;

    [ObservableProperty]
    private bool _showConflictDialog;

    [ObservableProperty]
    private string _conflictMessage = string.Empty;

    private TaskCompletionSource<ConflictResolution>? _conflictTcs;

    [RelayCommand]
    private void ResolveConflict(string resolutionStr)
    {
        if (Enum.TryParse<ConflictResolution>(resolutionStr, out var resolution))
        {
            ShowConflictDialog = false;
            _conflictTcs?.TrySetResult(resolution);
        }
    }

    [RelayCommand]
    private async Task UndoAsync()
    {
        if (_undoStack.Count == 0) return;
        var record = _undoStack.Pop();

        try
        {
            if (File.Exists(record.DestinationPath))
            {
                File.Move(record.DestinationPath, record.OriginalPath, overwrite: true);

                int insertPos = Math.Min(record.OriginalIndex, MediaItems.Count);
                if (insertPos < 0) insertPos = 0;
                
                MediaItems.Insert(insertPos, record.Item);

                CurrentMediaIndex = insertPos;
                CurrentMedia = MediaItems[CurrentMediaIndex];

                OnPropertyChanged(nameof(MediaCountText));
                OnPropertyChanged(nameof(HasMedia));
                OnPropertyChanged(nameof(ShowNoMediaWatermark));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error undoing move: {ex.Message}");
        }
        finally
        {
            OnPropertyChanged(nameof(CanUndo));
        }
    }

    [ObservableProperty]
    private bool _showConfigWarning;

    [RelayCommand]
    private void DismissConfigWarning()
    {
        ShowConfigWarning = false;
    }

    [RelayCommand]
    private async Task CreateSampleConfigAsync()
    {
        if (string.IsNullOrEmpty(CurrentDirectory) || !Directory.Exists(CurrentDirectory)) return;

        var sampleJson = @"[
  {
    ""name"": ""Keep"",
    ""targetFolder"": ""Keep""
  },
  {
    ""name"": ""Review"",
    ""targetFolder"": ""Review""
  }
]";
        var configPath = Path.Combine(CurrentDirectory, "settings.json");
        try
        {
            await File.WriteAllTextAsync(configPath, sampleJson);
            
            // Reload configs to immediately show the buttons
            var configResult = await ConfigService.LoadConfigAsync(CurrentDirectory);
            QuickSortConfigs.Clear();
            foreach (var c in configResult.Configs) QuickSortConfigs.Add(c);
            
            ShowConfigWarning = false;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error creating sample config: {ex.Message}");
        }
    }

    public bool HasMedia => MediaItems.Count > 0 && CurrentMedia != null;
    public bool ShowNoMediaWatermark => !HasMedia;
    public bool IsImage => CurrentMedia?.Type == MediaSorter.Models.MediaType.Image;
    public bool IsVideo => CurrentMedia?.Type == MediaSorter.Models.MediaType.Video;
    public bool IsText => CurrentMedia?.Type == MediaSorter.Models.MediaType.Text;
    public string MediaCountText => MediaItems.Count == 0 ? "No media found" : $"{CurrentMediaIndex + 1} of {MediaItems.Count}";

    partial void OnCurrentMediaChanged(MediaItem? value)
    {
        if (_libVLC == null || MediaPlayer == null) return;
        
        MediaPlayer.Stop();
        CurrentTextContent = string.Empty;

        if (value?.Type == MediaSorter.Models.MediaType.Video)
        {
            var media = new Media(_libVLC, new Uri(value.FilePath));
            MediaPlayer.Play(media);
        }
        else if (value?.Type == MediaSorter.Models.MediaType.Text)
        {
            try
            {
                var lines = File.ReadLines(value.FilePath).Take(150);
                CurrentTextContent = string.Join(Environment.NewLine, lines);
            }
            catch (Exception ex)
            {
                CurrentTextContent = $"Error reading text file: {ex.Message}";
            }
        }
    }

    public async Task LoadDirectoryAsync(string directoryPath)
    {
        CurrentDirectory = directoryPath;
        _undoStack.Clear();
        OnPropertyChanged(nameof(CanUndo));

        // Load configs
        var configResult = await ConfigService.LoadConfigAsync(directoryPath);
        QuickSortConfigs.Clear();
        foreach (var c in configResult.Configs) QuickSortConfigs.Add(c);

        ShowConfigWarning = configResult.MissingConfig;

        LoadMediaItems();
    }

    private void LoadMediaItems()
    {
        MediaItems.Clear();
        if (string.IsNullOrEmpty(CurrentDirectory) || !Directory.Exists(CurrentDirectory)) return;

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".mp4", ".mkv", ".avi", ".webm", ".mov", ".txt" };
        var imageExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp" };
        var txtExtensions = new[] { ".txt" };
        
        var files = Directory.GetFiles(CurrentDirectory)
            .Where(f => allowedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => f)
            .ToList();

        foreach (var file in files)
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            var type = txtExtensions.Contains(ext) ? MediaSorter.Models.MediaType.Text : 
                       (imageExtensions.Contains(ext) ? MediaSorter.Models.MediaType.Image : MediaSorter.Models.MediaType.Video);
            MediaItems.Add(new MediaItem { FilePath = file, Type = type });
        }

        if (MediaItems.Count > 0)
        {
            CurrentMediaIndex = 0;
            CurrentMedia = MediaItems[CurrentMediaIndex];
        }
        else
        {
            CurrentMediaIndex = -1;
            CurrentMedia = null;
        }

        OnPropertyChanged(nameof(HasMedia));
        OnPropertyChanged(nameof(ShowNoMediaWatermark));
    }

    [RelayCommand]
    private void Next()
    {
        if (MediaItems.Count == 0) return;
        if (CurrentMediaIndex < MediaItems.Count - 1)
        {
            CurrentMediaIndex++;
            CurrentMedia = MediaItems[CurrentMediaIndex];
        }
    }

    [RelayCommand]
    private void Previous()
    {
        if (MediaItems.Count == 0) return;
        if (CurrentMediaIndex > 0)
        {
            CurrentMediaIndex--;
            CurrentMedia = MediaItems[CurrentMediaIndex];
        }
    }

    [RelayCommand]
    private async Task MoveMedia(CategorySortConfig config)
    {
        if (CurrentMedia == null) return;
        var currentItem = CurrentMedia;
        var currentIndex = CurrentMediaIndex;

        try
        {
            var sourcePath = CurrentMedia.FilePath;
            // TargetFolder can be an absolute path or relative to CurrentDirectory
            var targetDir = Path.IsPathRooted(config.TargetFolder) 
                ? config.TargetFolder 
                : Path.Combine(CurrentDirectory, config.TargetFolder);

            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            var fileName = Path.GetFileName(sourcePath);
            var destPath = Path.Combine(targetDir, fileName);

            // Conflict check
            if (File.Exists(destPath))
            {
                var sourceInfo = new FileInfo(sourcePath);
                var destInfo = new FileInfo(destPath);
                
                ConflictMessage = $"Destination already has a file named '{fileName}'.\n\n" +
                                  $"Source: {sourceInfo.Length/1024} KB, Modified: {sourceInfo.LastWriteTime}\n" +
                                  $"Destination: {destInfo.Length/1024} KB, Modified: {destInfo.LastWriteTime}";

                _conflictTcs = new TaskCompletionSource<ConflictResolution>();
                ShowConflictDialog = true;
                
                var resolution = await _conflictTcs.Task;
                if (resolution == ConflictResolution.Cancel)
                {
                    return; // abort move
                }
                else if (resolution == ConflictResolution.KeepBoth)
                {
                    string nameOnly = Path.GetFileNameWithoutExtension(fileName);
                    string ext = Path.GetExtension(fileName);
                    int counter = 1;
                    do
                    {
                        destPath = Path.Combine(targetDir, $"{nameOnly} - Copy ({counter}){ext}");
                        counter++;
                    } while (File.Exists(destPath));
                }
                else if (resolution == ConflictResolution.Overwrite)
                {
                    File.Delete(destPath);
                }
            }

            // Release file locks if a video is playing
            if (CurrentMedia.Type == MediaSorter.Models.MediaType.Video)
            {
                MediaPlayer?.Stop();
                await Task.Delay(150); // Small margin to allow the native library to release the file handle
            }

            // Move the file
            File.Move(sourcePath, destPath, overwrite: false);

            // Record undo
            _undoStack.Push(new MoveRecord 
            {
                OriginalPath = sourcePath,
                DestinationPath = destPath,
                OriginalIndex = currentIndex,
                Item = currentItem
            });
            OnPropertyChanged(nameof(CanUndo));

            // Remove from list and select next
            var indexToRemove = CurrentMediaIndex;
            
            // Advance to next before removing, to keep continuous view
            if (MediaItems.Count > 1)
            {
                if (CurrentMediaIndex == MediaItems.Count - 1)
                {
                    CurrentMediaIndex--;
                }
            }

            MediaItems.RemoveAt(indexToRemove);

            if (MediaItems.Count > 0)
            {
                // Ensure index is valid
                if (CurrentMediaIndex >= MediaItems.Count)
                    CurrentMediaIndex = MediaItems.Count - 1;

                CurrentMedia = MediaItems[CurrentMediaIndex];
            }
            else
            {
                CurrentMedia = null;
                CurrentMediaIndex = -1;
            }
            
            // Trigger UI update
            OnPropertyChanged(nameof(MediaCountText));
            OnPropertyChanged(nameof(HasMedia));
            OnPropertyChanged(nameof(ShowNoMediaWatermark));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error moving file: {ex.Message}");
        }
    }
}
