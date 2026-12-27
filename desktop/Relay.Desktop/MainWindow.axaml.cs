using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Relay.Desktop;

public partial class MainWindow : Window
{
    private readonly QueueStore store;
    private readonly ObservableCollection<DownloadRow> rows = [];
    private readonly DispatcherTimer timer;
    private CancellationTokenSource? active;
    private TransferMeter? meter;
    private Guid activeId;
    private DownloadStatus stopIntent;
    private bool quitting;
    private string folder;

    public MainWindow() : this(OpenStore(), null) { }

    private static QueueStore OpenStore()
    {
        var support = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Library", "Application Support");
        Directory.CreateDirectory(support);
        return new QueueStore(Relay.Core.MacStorage.PrivateDirectory(support, "Relay"));
    }

    internal MainWindow(QueueStore store, string? initialFolder)
    {
        this.store = store;
        folder = initialFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        InitializeComponent();
        QueueList.ItemsSource = rows;
        FolderName.Text = folder;
        ThemePicker.SelectedIndex = store.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        SetTheme(store.Theme);
        ThemePicker.SelectionChanged += (_, _) => Safely(() =>
        {
            string theme = ThemePicker.SelectedIndex switch { 1 => "Light", 2 => "Dark", _ => "System" };
            store.SetTheme(theme);
            SetTheme(theme);
        });
        PickFolder.Click += async (_, _) => await SelectFolderAsync();
        AddButton.Click += (_, _) => Safely(Add);
        Address.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter) { Safely(Add); e.Handled = true; }
        };
        QueueList.SelectionChanged += (_, _) => UpdateButtons();
        PauseButton.Click += (_, _) => Safely(() => Stop(DownloadStatus.Paused));
        CancelButton.Click += (_, _) => Safely(() => Stop(DownloadStatus.Canceled));
        ResumeButton.Click += (_, _) => Safely(QueueSelected);
        RetryButton.Click += (_, _) => Safely(QueueSelected);
        Closing += (_, e) =>
        {
            quitting = true;
            if (active == null) return;
            e.Cancel = true;
            if (stopIntent != DownloadStatus.Canceled) stopIntent = DownloadStatus.Paused;
            active.Cancel();
        };
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        timer.Tick += (_, _) =>
        {
            if (meter is { } current)
                rows.FirstOrDefault(x => x.Id == activeId)?.Progress(
                    Interlocked.Read(ref current.Received), Interlocked.Read(ref current.Total));
        };
        Closed += (_, _) => { timer.Stop(); store.Dispose(); };
        timer.Start();
        Refresh();
    }

    internal bool UISmokeReady => QueueList.Bounds.Width > 0 && Address.Bounds.Width > 0 && AddButton.IsEnabled;

    private static void SetTheme(string theme)
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = theme switch {
                "Light" => ThemeVariant.Light, "Dark" => ThemeVariant.Dark, _ => ThemeVariant.Default
            };
    }

    private void Safely(Action action)
    {
        try { action(); }
        catch (Exception error) { Message.Text = error.Message; }
    }

    private async Task SelectFolderAsync()
    {
        try
        {
            var choice = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
                Title = "Choose download folder", AllowMultiple = false,
                SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(folder)
            });
            if (choice.FirstOrDefault()?.TryGetLocalPath() is not string path) return;
            folder = Relay.Core.MacStorage.CanonicalDirectory(path);
            FolderName.Text = folder;
        }
        catch (Exception error) { Message.Text = error.Message; }
    }

    private void Add()
    {
        if (quitting) return;
        var item = Download.Create(Address.Text ?? "", folder, Filename.Text ?? "", Checksum.Text ?? "");
        store.Add(item);
        Address.Clear(); Filename.Clear(); Checksum.Clear();
        Refresh(item.Id);
        Message.Text = "Added to the queue.";
        StartNext();
    }

    private void Refresh(Guid? selection = null)
    {
        selection ??= (QueueList.SelectedItem as DownloadRow)?.Id;
        rows.Clear();
        foreach (var item in store.Snapshot().Reverse()) rows.Add(new DownloadRow(item));
        QueueList.SelectedItem = rows.FirstOrDefault(x => x.Id == selection) ?? rows.FirstOrDefault();
        Empty.IsVisible = rows.Count == 0;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var state = (QueueList.SelectedItem as DownloadRow)?.Item.Status;
        PauseButton.IsEnabled = state is DownloadStatus.Downloading or DownloadStatus.Queued;
        ResumeButton.IsEnabled = state == DownloadStatus.Paused;
        RetryButton.IsEnabled = state is DownloadStatus.Failed or DownloadStatus.Canceled;
        CancelButton.IsEnabled = state is DownloadStatus.Paused or DownloadStatus.Downloading
            or DownloadStatus.Queued or DownloadStatus.Failed;
    }

    private void QueueSelected()
    {
        if (quitting || QueueList.SelectedItem is not DownloadRow row) return;
        store.Update(row.Id, x => x with { Status = DownloadStatus.Queued, Detail = null });
        Refresh(row.Id);
        StartNext();
    }

    private void Stop(DownloadStatus intent)
    {
        if (QueueList.SelectedItem is not DownloadRow row) return;
        if (active is { } run && row.Id == activeId)
        {
            stopIntent = intent;
            run.Cancel();
            return;
        }
        if (intent == DownloadStatus.Canceled) DownloadTransfer.Discard(row.Item);
        store.Update(row.Id, x => x with {
            Status = intent, Detail = null,
            SavedBytes = intent == DownloadStatus.Canceled ? 0 : x.SavedBytes,
            VerifiedLength = intent == DownloadStatus.Canceled ? null : x.VerifiedLength,
            VerifiedHash = intent == DownloadStatus.Canceled ? null : x.VerifiedHash
        });
        Refresh(row.Id);
    }

    private async void StartNext()
    {
        if (active != null || quitting) return;
        var item = store.Snapshot().FirstOrDefault(x => x.Status == DownloadStatus.Queued);
        if (item == null) return;
        try { store.Update(item.Id, x => x with { Status = DownloadStatus.Downloading }); }
        catch (Exception error) { Message.Text = error.Message; return; }
        activeId = item.Id;
        stopIntent = DownloadStatus.Paused;
        using var run = new CancellationTokenSource();
        active = run;
        var current = new TransferMeter { Total = item.TotalBytes, Saved = item.SavedBytes };
        meter = current;
        Refresh();
        try
        {
            var result = await Task.Run(() => DownloadTransfer.RunAsync(item, current,
                (length, digest) => store.Update(item.Id, x => x with { VerifiedLength = length, VerifiedHash = digest }),
                run.Token));
            store.Update(item.Id, x => x with { Status = DownloadStatus.Completed,
                SavedBytes = result.Length, TotalBytes = result.Length, Detail = "SHA-256 " + result.Sha256 });
            Message.Text = "Saved " + item.Name;
        }
        catch (OperationCanceledException)
        {
            bool discard = stopIntent == DownloadStatus.Canceled;
            try
            {
                if (discard) await Task.Run(() => DownloadTransfer.Discard(item));
                store.Update(item.Id, x => x with { Status = stopIntent, Detail = null,
                    SavedBytes = discard ? 0 : Interlocked.Read(ref current.Saved),
                    TotalBytes = Interlocked.Read(ref current.Total),
                    VerifiedLength = discard ? null : x.VerifiedLength, VerifiedHash = discard ? null : x.VerifiedHash });
            }
            catch (Exception error) { RecordFailure(item, current, error); }
        }
        catch (Exception error) { RecordFailure(item, current, error); }
        finally
        {
            active = null; meter = null;
            Refresh();
            if (quitting) Close(); else Dispatcher.UIThread.Post(StartNext);
        }
    }

    private void RecordFailure(Download item, TransferMeter current, Exception error)
    {
        Message.Text = error.Message;
        try
        {
            store.Update(item.Id, x => x with { Status = DownloadStatus.Failed, Detail = error.Message,
                SavedBytes = Interlocked.Read(ref current.Saved), TotalBytes = Interlocked.Read(ref current.Total) });
        }
        catch (Exception saveError) { Message.Text = saveError.Message; }
    }

    private sealed class DownloadRow : INotifyPropertyChanged
    {
        public Download Item { get; }
        public Guid Id => Item.Id;
        public string Name => Item.Name;
        public string State => Item.Status.ToString();
        public string Detail { get; private set; } = "";
        public double Percent { get; private set; }
        public bool Indeterminate { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public DownloadRow(Download item)
        {
            Item = item;
            Progress(item.SavedBytes, item.TotalBytes);
        }

        public void Progress(long received, long total)
        {
            Percent = Item.Status == DownloadStatus.Completed ? 100 :
                total > 0 ? Math.Clamp(100.0 * received / total, 0, 100) : 0;
            Indeterminate = Item.Status == DownloadStatus.Downloading && total == 0;
            string host = new Uri(Item.Url).Host;
            string size = total > 0 ? $" · {received / 1048576.0:0.0} / {total / 1048576.0:0.0} MiB" : "";
            Detail = Item.Detail ?? host + size;
            PropertyChanged?.Invoke(this, new(nameof(Percent)));
            PropertyChanged?.Invoke(this, new(nameof(Indeterminate)));
            PropertyChanged?.Invoke(this, new(nameof(Detail)));
        }
    }
}
