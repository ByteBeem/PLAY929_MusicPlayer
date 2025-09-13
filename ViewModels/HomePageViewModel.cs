using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using PLAY929.Models;
using TagLib;
using LibVLCSharp.Shared;
using ReactiveUI;
using System.Reactive;
using System.Reactive.Linq;
using Avalonia.Threading;
using System.Diagnostics;

namespace PLAY929.ViewModels
{
    public class HomePageViewModel : INotifyPropertyChanged, IDisposable
    {
        private string _mainContentText = "Select Local or Online from the sidebar to view content.";
        private bool _isLoading;
        private string _searchText = string.Empty;
        private double _loadingProgress;
        private bool _disposed = false;

        private Media? _currentMedia;
        private LibVLC? _libVLC;
        private MediaPlayer? _mediaPlayer;
        
        // Thread synchronization
        private readonly SemaphoreSlim _loadingSemaphore = new SemaphoreSlim(1, 1);
        private CancellationTokenSource? _loadingCancellationTokenSource;
        
        // Player initialization synchronization
        private readonly object _playerLock = new object();
        private bool _playerInitialized = false;

        public string MainContentText
        {
            get => _mainContentText;
            set { _mainContentText = value; OnPropertyChanged(nameof(MainContentText)); }
        }

        public bool IsLoading
        {
            get => _isLoading;
            set { _isLoading = value; OnPropertyChanged(nameof(IsLoading)); }
        }

        public string SearchText
        {
            get => _searchText;
            set { _searchText = value; OnPropertyChanged(nameof(SearchText)); }
        }

        public double LoadingProgress
        {
            get => _loadingProgress;
            set { _loadingProgress = value; OnPropertyChanged(nameof(LoadingProgress)); }
        }

        public ObservableCollection<Track> LocalTracks { get; } = new ObservableCollection<Track>();

        // Commands
        public ICommand SelectLocalCommand { get; }
        public ICommand SelectOnlineCommand { get; }
        public ICommand NavigateHomeCommand { get; }
        public ICommand NavigateLibraryCommand { get; }
        public ICommand NavigateSettingsCommand { get; }
        public ReactiveCommand<Track, Unit> PlayTrackCommand { get; }

        public HomePageViewModel()
        {
            // Initialize commands
            PlayTrackCommand = ReactiveCommand.Create<Track>(PlayTrack);
            
            SelectLocalCommand = ReactiveCommand.CreateFromTask(OnSelectLocal, 
                this.WhenAnyValue(x => x.IsLoading).Select(isLoading => !isLoading));
                
            SelectOnlineCommand = ReactiveCommand.Create(OnSelectOnline);
            NavigateHomeCommand = ReactiveCommand.Create(OnNavigateHome);
            NavigateLibraryCommand = ReactiveCommand.Create(OnNavigateLibrary);
            NavigateSettingsCommand = ReactiveCommand.Create(OnNavigateSettings);

            // Initialize player on first use
            PlayTrackCommand.ThrownExceptions.Subscribe(ex => 
                Debug.WriteLine($"PlayTrack error: {ex.Message}"));
        }

        private void EnsurePlayerInitialized()
        {
            if (_playerInitialized) return;
            
            lock (_playerLock)
            {
                if (_playerInitialized) return;
                
                try
                {
                    _libVLC = new LibVLC("--no-xlib", "--avcodec-hw=none");
                    _mediaPlayer = new MediaPlayer(_libVLC);
                    _playerInitialized = true;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Failed to initialize media player: {ex.Message}");
                    MainContentText = "Media player initialization failed";
                    // Don't throw, just mark as failed
                    _playerInitialized = false;
                }
            }
        }

        private async Task OnSelectLocal()
        {
            // Prevent concurrent loading operations
            if (!await _loadingSemaphore.WaitAsync(0))
            {
                MainContentText = "Loading already in progress";
                return;
            }

            try
            {
                // Create cancellation token for this operation
                _loadingCancellationTokenSource = new CancellationTokenSource();
                var cancellationToken = _loadingCancellationTokenSource.Token;

                IsLoading = true;
                LoadingProgress = 0;
                MainContentText = "Loading local tracks...";

                string musicDirectory = @"C:\Users\Mxolisi\Music";

                // Check directory existence
                if (!Directory.Exists(musicDirectory))
                {
                    MainContentText = "Music folder not found!";
                    return;
                }

                // Get audio files with error handling
                string[] audioFiles;
                try
                {
                    audioFiles = Directory.GetFiles(musicDirectory, "*.mp3", SearchOption.TopDirectoryOnly);
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (Exception ex)
                {
                    MainContentText = $"Error accessing directory: {ex.Message}";
                    return;
                }

                int totalFiles = audioFiles.Length;
                int processed = 0;

                if (totalFiles == 0)
                {
                    MainContentText = "No MP3 files found in directory";
                    return;
                }

                // Clear tracks on UI thread
                await Dispatcher.UIThread.InvokeAsync(() => LocalTracks.Clear());

                MainContentText = $"Processing {totalFiles} files...";

                // Process files in parallel with limited concurrency
                var options = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Environment.ProcessorCount,
                    CancellationToken = cancellationToken
                };

                var processedTracks = new System.Collections.Concurrent.ConcurrentBag<Track>();
                var failedFiles = new System.Collections.Concurrent.ConcurrentBag<string>();

                try
                {
                    await Task.Run(() =>
                    {
                        Parallel.ForEach(audioFiles, options, (file, state) =>
                        {
                            if (cancellationToken.IsCancellationRequested)
                            {
                                state.Stop();
                                return;
                            }

                            try
                            {
                                // Basic file validation - use full namespace to avoid ambiguity
                                if (!System.IO.File.Exists(file))
                                {
                                    Debug.WriteLine($"File not found: {file}");
                                    failedFiles.Add(file);
                                    return;
                                }

                                var fileName = Path.GetFileNameWithoutExtension(file);

                                Track track;
                                try
                                {
                                    // Try to read metadata with TagLib - use full namespace to avoid ambiguity
                                    using var tagFile = TagLib.File.Create(file);

                                    var title = string.IsNullOrWhiteSpace(tagFile.Tag.Title) 
                                        ? fileName 
                                        : tagFile.Tag.Title;
                                    
                                    var artist = tagFile.Tag.Performers?.FirstOrDefault() ?? "Unknown Artist";
                                    var album = string.IsNullOrWhiteSpace(tagFile.Tag.Album) 
                                        ? "Unknown Album" 
                                        : tagFile.Tag.Album;
                                    var duration = tagFile.Properties?.Duration ?? TimeSpan.Zero;

                                    track = new Track(title, artist, album, file, duration);
                                }
                                catch (Exception tagEx)
                                {
                                    Debug.WriteLine($"TagLib error for '{file}': {tagEx.Message}");
                                    // Fallback: create track with basic info
                                    track = new Track(fileName, "Unknown Artist", "Unknown Album", file, TimeSpan.Zero);
                                }

                                track.PlayCommand = PlayTrackCommand;
                                processedTracks.Add(track);
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine($"Error processing file '{file}': {ex.Message}");
                                failedFiles.Add(file);
                            }
                            finally
                            {
                                // Update progress safely
                                var newProcessed = Interlocked.Increment(ref processed);
                                var progress = (double)newProcessed / totalFiles * 100;
                                
                                // Update UI periodically to avoid flooding
                                if (newProcessed % 10 == 0 || newProcessed == totalFiles)
                                {
                                    // Remove ConfigureAwait(false) as it's not needed for Dispatcher operations
                                    Dispatcher.UIThread.InvokeAsync(() =>
                                    {
                                        LoadingProgress = progress;
                                        MainContentText = $"Processed {newProcessed}/{totalFiles} files";
                                    });
                                }
                            }
                        });
                    }, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    MainContentText = "Loading cancelled";
                    return;
                }

                // Add all processed tracks to the collection on UI thread
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    foreach (var track in processedTracks)
                    {
                        LocalTracks.Add(track);
                    }
                });

                // Final status update
                MainContentText = $"Successfully loaded {processedTracks.Count} out of {totalFiles} tracks. " +
                                 $"{failedFiles.Count} files failed to process.";
                
                if (failedFiles.Count > 0)
                {
                    Debug.WriteLine($"Failed files: {string.Join(", ", failedFiles)}");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Critical error in OnSelectLocal: {ex}");
                MainContentText = $"Error: {ex.GetType().Name} - Check directory permissions";
            }
            finally
            {
                IsLoading = false;
                _loadingSemaphore.Release();
            }
        }

        public void CancelLoading()
        {
            _loadingCancellationTokenSource?.Cancel();
        }

        private void OnSelectOnline() => MainContentText = "You clicked ONLINE! Displaying online content here...";
        private void OnNavigateHome() => MainContentText = "Home Page";
        private void OnNavigateLibrary() => MainContentText = "Library Page";
        private void OnNavigateSettings() => MainContentText = "Settings Page";

        private void PlayTrack(Track track)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
            
            try
            {
                EnsurePlayerInitialized();
                
                if (_mediaPlayer == null || _libVLC == null)
                {
                    MainContentText = "Media player not available";
                    return;
                }

                // Stop current playback
                if (_mediaPlayer.IsPlaying)
                    _mediaPlayer.Stop();
                
                _currentMedia?.Dispose();
                
                // Use full namespace to avoid ambiguity with TagLib.File
                if (System.IO.File.Exists(track.FilePath))
                {
                    _currentMedia = new Media(_libVLC, track.FilePath, FromType.FromPath);
                    _mediaPlayer.Play(_currentMedia);
                    MainContentText = $"Playing: {track.Title} by {track.Artist}";
                }
                else
                {
                    Debug.WriteLine($"File not found: {track.FilePath}");
                    MainContentText = "File not found";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error playing track: {ex.Message}");
                MainContentText = "Playback error";
            }
        }

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        #endregion

        #region IDisposable
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    // Cancel any ongoing loading
                    CancelLoading();
                    
                    // Wait for any ongoing operation to complete
                    _loadingSemaphore.Wait();
                    try
                    {
                        _currentMedia?.Dispose();
                        _mediaPlayer?.Stop();
                        _mediaPlayer?.Dispose();
                        _libVLC?.Dispose();
                        _loadingCancellationTokenSource?.Dispose();
                        _loadingSemaphore.Dispose();
                    }
                    finally
                    {
                        _loadingSemaphore.Release();
                    }
                }

                _disposed = true;
            }
        }

        ~HomePageViewModel()
        {
            Dispose(false);
        }
        #endregion
    }
}