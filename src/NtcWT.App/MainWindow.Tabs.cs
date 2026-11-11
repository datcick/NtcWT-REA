using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NtcWT.Core;

namespace NtcWT.App;

/// <summary>
/// Document tabs and the session kept on disk: several patterns open at once, each with its own undo and view, and
/// every open tab — unsaved work included — written to %LOCALAPPDATA%\NtcWT\sessions every few seconds, so closing
/// the program, a crash or a power cut never loses work and the next start opens what was open.
/// </summary>
public partial class MainWindow
{
    sealed class DocTab
    {
        public string Id = Guid.NewGuid().ToString("N");
        /// <summary>The document while the tab is in the background; null for the tab on the board (it lives in the editor).</summary>
        public Editor.DocumentState? Stored;
        public int CamX, CamY;
        public double Zoom;
        /// <summary>Bumped on every change, compared with <see cref="SavedVersion"/> to know what the session must rewrite.</summary>
        public long Version, SavedVersion = -1;
        /// <summary>The start-up sample nobody has touched: the next open/new pattern takes its place instead of a new tab.</summary>
        public bool Pristine;
    }

    const int SessionSeconds = 10;

    readonly List<DocTab> tabs = [new DocTab()];
    int activeTab;
    bool switchingTab, sessionStructureChanged = true;
    DispatcherTimer? sessionTimer;
    Task<bool>? sessionSaveTask;

    DocTab ActiveDoc => tabs[activeTab];

    void InitTabs()
    {
        editor.Changed += () =>
        {
            if (switchingTab) return;
            ActiveDoc.Version++;
            if (editor.Dirty) ActiveDoc.Pristine = false;
        };
        TabScroll.PreviewMouseWheel += (_, e) =>
        {
            TabScroll.ScrollToHorizontalOffset(TabScroll.HorizontalOffset - e.Delta / 3.0);
            e.Handled = true;
        };
        if (ScreenshotPath != null) return; // a screenshot run neither reads nor writes the session
        sessionTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(SessionSeconds) };
        sessionTimer.Tick += (_, _) =>
        {
            if (sessionSaveTask is { IsCompleted: false }) return;
            if (sessionStructureChanged || tabs.Any(t => t.Version != t.SavedVersion)) StartSessionSave();
        };
        sessionTimer.Start();
    }

    // ---- what a tab shows ----------------------------------------------------------------

    (PatternDocument Doc, string? Path, bool Dirty, bool NameExplicit) TabInfo(DocTab t) =>
        t.Stored is { } s ? (s.Document, s.Path, s.IsDirty, s.NameExplicit) : (editor.Doc, editor.FilePath, editor.Dirty, editor.HeaderNameExplicit);

    string TabTitle(DocTab t)
    {
        var (doc, path, _, _) = TabInfo(t);
        return path != null ? Path.GetFileName(path) : string.IsNullOrWhiteSpace(doc.Settings.PatternName) ? "ลายใหม่" : doc.Settings.PatternName;
    }

    readonly List<(Border Tab, TextBlock Dot)> tabViews = [];

    /// <summary>Rebuilds the tab bar (after opening, closing or switching).</summary>
    void BuildTabStrip()
    {
        TabStrip.Children.Clear();
        tabViews.Clear();
        for (int i = 0; i < tabs.Count; i++)
        {
            int index = i;
            var t = tabs[i];
            bool active = i == activeTab;
            var (_, path, dirty, _) = TabInfo(t);
            var dot = new TextBlock
            {
                Text = "●", FontSize = 10, Foreground = Theme.Warning, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                Visibility = dirty ? Visibility.Visible : Visibility.Collapsed, ToolTip = "ยังไม่บันทึก",
            };
            var close = new Button
            {
                Style = (Style)FindResource("IconButton"), Content = "✕", FontSize = 10, MinWidth = 20, MinHeight = 20, Width = 20, Height = 20,
                Padding = new Thickness(0), Margin = new Thickness(8, 0, 0, 0), ToolTip = "ปิดแท็บ (Ctrl+W)",
            };
            close.Click += (_, _) => CloseTab(index);
            var label = new TextBlock
            {
                Text = TabTitle(t), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 200, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = active ? Theme.Text : Theme.TextSecondary, FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
            };
            var row = new DockPanel { Children = { dot } };
            DockPanel.SetDock(dot, Dock.Left);
            DockPanel.SetDock(close, Dock.Right);
            row.Children.Add(close);
            row.Children.Add(label);
            var tab = new Border
            {
                Child = row, Padding = new Thickness(12, 0, 6, 0), Margin = new Thickness(0, 0, 2, 0), MinWidth = 110,
                CornerRadius = new CornerRadius(6, 6, 0, 0), Cursor = Cursors.Hand,
                Background = active ? Theme.Back : Brushes.Transparent,
                BorderBrush = active ? Theme.Accent : Brushes.Transparent, BorderThickness = new Thickness(0, 2, 0, 0),
                ToolTip = (path ?? "ยังไม่ได้บันทึกเป็นไฟล์") + "\nคลิกกลาง (ล้อเมาส์) = ปิด • Ctrl+Tab = แท็บถัดไป",
            };
            tab.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is not Button) SwitchToTab(index); };
            tab.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) { CloseTab(index); e.Handled = true; } };
            if (!active)
            {
                tab.MouseEnter += (_, _) => tab.Background = Theme.Hover;
                tab.MouseLeave += (_, _) => tab.Background = Brushes.Transparent;
            }
            TabStrip.Children.Add(tab);
            tabViews.Add((tab, dot));
        }
        // Keep the tab being worked on in view
        if (activeTab < TabStrip.Children.Count && TabStrip.Children[activeTab] is FrameworkElement on)
            Dispatcher.BeginInvoke(() => on.BringIntoView(), DispatcherPriority.Loaded);
    }

    /// <summary>Unsaved dots and names, after edits and saves (cheaper than rebuilding the bar).</summary>
    void UpdateTabLabels()
    {
        if (tabViews.Count != tabs.Count) { BuildTabStrip(); return; }
        for (int i = 0; i < tabs.Count; i++)
        {
            var (_, path, dirty, _) = TabInfo(tabs[i]);
            tabViews[i].Dot.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
            if (tabViews[i].Tab.Child is DockPanel { Children.Count: 3 } row && row.Children[2] is TextBlock label) label.Text = TabTitle(tabs[i]);
            tabViews[i].Tab.ToolTip = (path ?? "ยังไม่ได้บันทึกเป็นไฟล์") + "\nคลิกกลาง (ล้อเมาส์) = ปิด • Ctrl+Tab = แท็บถัดไป";
        }
    }

    // ---- opening, switching, closing --------------------------------------------------------

    /// <summary>
    /// Makes room for a document about to be put on the board (open, new, sample, import): a new tab after the
    /// current one — or the current tab itself when it is the untouched start-up sample.
    /// </summary>
    void PrepareNewTab()
    {
        if (ActiveDoc.Pristine && !editor.Dirty && editor.FilePath == null)
        {
            ActiveDoc.Pristine = false;
            return;
        }
        RememberView(ActiveDoc);
        var placeholder = Editor.NewDocument(new PatternDocument { Design = Design.Blank(1, 1), Settings = editor.Doc.Settings.CloneForNewDesign() }, null);
        switchingTab = true;
        var previous = editor.SwitchTo(placeholder);
        switchingTab = false;
        ActiveDoc.Stored = previous;
        tabs.Insert(activeTab + 1, new DocTab());
        activeTab++;
        sessionStructureChanged = true;
        BuildTabStrip();
    }

    /// <summary>If the file is already open in a tab, shows that tab instead of opening it twice.</summary>
    bool ActivateTabFor(string path)
    {
        string full = Path.GetFullPath(path);
        for (int i = 0; i < tabs.Count; i++)
        {
            if (TabInfo(tabs[i]).Path is { } p && PathComparer.Equals(Path.GetFullPath(p), full))
            {
                SwitchToTab(i);
                return true;
            }
        }
        return false;
    }

    void SwitchToTab(int index)
    {
        if (index == activeTab || index < 0 || index >= tabs.Count) return;
        canvas.CancelPlacement();
        RememberView(ActiveDoc);
        switchingTab = true;
        var previous = editor.SwitchTo(tabs[index].Stored!);
        switchingTab = false;
        ActiveDoc.Stored = previous;
        tabs[index].Stored = null;
        activeTab = index;
        compiled = null;
        ApplyView(ActiveDoc);
        Refresh();
        BuildTabStrip();
        sessionStructureChanged = true;
        Say($"แท็บ: {TabTitle(ActiveDoc)}");
    }

    void RememberView(DocTab t)
    {
        t.CamX = canvas.CamX;
        t.CamY = canvas.CamY;
        t.Zoom = canvas.Zoom;
    }

    void ApplyView(DocTab t)
    {
        if (t.Zoom <= 0) { canvas.FitView(); return; }
        canvas.SetZoom(t.Zoom);
        canvas.CamX = t.CamX;
        canvas.CamY = t.CamY;
        canvas.Render();
    }

    void CloseTab(int index)
    {
        if (index < 0 || index >= tabs.Count) return;
        // Unsaved work: show it and ask (save / don't save / cancel) before it goes.
        if (TabInfo(tabs[index]).Dirty)
        {
            SwitchToTab(index);
            if (!ConfirmDiscard()) return;
            index = activeTab;
        }
        string name = TabTitle(tabs[index]);
        if (tabs.Count == 1)
        {
            // Never zero tabs: the board gets a fresh start-up sample and the start page.
            LoadInitialSample();
            ActiveDoc.Version++;
            canvas.FitView();
            Refresh();
            BuildTabStrip();
            sessionStructureChanged = true;
            ShowHome();
            return;
        }
        if (index == activeTab) SwitchToTab(index < tabs.Count - 1 ? index + 1 : index - 1);
        tabs.RemoveAt(index);
        if (index < activeTab) activeTab--;
        BuildTabStrip();
        sessionStructureChanged = true;
        SaveSession();
        Say($"ปิดแท็บ {name} แล้ว");
    }

    void OnCloseTab(object sender, RoutedEventArgs e) => CloseTab(activeTab);

    void OnNewTab(object sender, RoutedEventArgs e) => OnNew(null, null);

    // ---- session on disk ----------------------------------------------------------------------

    (List<SessionTab> Tabs, int Active, List<(DocTab Tab, long Version)> Versions) CaptureSessionSnapshot()
    {
        RememberView(ActiveDoc);
        var list = new List<SessionTab>();
        var versions = new List<(DocTab Tab, long Version)>();
        foreach (var t in tabs)
        {
            var (doc, path, dirty, named) = TabInfo(t);
            // The untouched start-up sample isn't work: not kept (the next start shows the start page instead).
            if (t.Pristine && !dirty && path == null) continue;
            bool keepContent = dirty || path == null;
            bool reuseExisting = keepContent && t.Version == t.SavedVersion && SessionStore.Default.HasWrittenContent(t.Id, t.Version);
            list.Add(new SessionTab
            {
                Id = t.Id, FilePath = path, Dirty = dirty, HeaderNameExplicit = named,
                CamX = t.CamX, CamY = t.CamY, Zoom = t.Zoom,
                Content = keepContent && !reuseExisting ? PatternSnapshot.From(doc, path) : null,
                KeepExistingContent = reuseExisting,
                Version = t.Version,
            });
            versions.Add((t, t.Version));
        }
        int active = Math.Max(0, list.FindIndex(x => x.Id == ActiveDoc.Id));
        return (list, active, versions);
    }

    /// <summary>Snapshots on the UI thread, then serializes and flushes on a background thread so large patterns don't stall drawing.</summary>
    void StartSessionSave()
    {
        if (ScreenshotPath != null) return;
        var (list, active, versions) = CaptureSessionSnapshot();
        bool structureWasChanged = sessionStructureChanged;
        sessionStructureChanged = false;
        var task = Task.Run(() => SessionStore.Default.Save(list, active));
        sessionSaveTask = task;
        _ = FinishSessionSaveAsync(task, versions, structureWasChanged);
    }

    async Task FinishSessionSaveAsync(Task<bool> task, List<(DocTab Tab, long Version)> versions, bool structureWasChanged)
    {
        bool ok = false;
        try { ok = await task; } catch { }
        if (ok)
        {
            foreach (var (t, v) in versions)
                if (v > t.SavedVersion) t.SavedVersion = v;
        }
        else if (structureWasChanged)
        {
            sessionStructureChanged = true;
        }
    }

    /// <summary>Writes all open tabs synchronously (used on close, crash backup, restore, and save/close-tab). False if the disk refused.</summary>
    bool SaveSession()
    {
        if (ScreenshotPath != null) return true;
        try { sessionSaveTask?.GetAwaiter().GetResult(); } catch { }
        var (list, active, versions) = CaptureSessionSnapshot();
        if (!SessionStore.Default.Save(list, active)) return false;
        foreach (var (t, v) in versions)
            if (v > t.SavedVersion) t.SavedVersion = v;
        sessionStructureChanged = false;
        return true;
    }

    /// <summary>
    /// Opens the work of the last session (and of any copy that crashed or lost power) as tabs.
    /// Returns false when there was nothing to restore.
    /// </summary>
    bool RestoreSession()
    {
        var data = SessionStore.Default.RestoreOrphans(AutoSaveStore.Default);
        if (data.Tabs.Count == 0)
        {
            foreach (var s in data.SourceSessions) SessionStore.Default.Discard(s);
            return false;
        }

        // First restored document goes on the board (in place of the editor's built-in blank), the rest wait in tabs.
        tabs.Clear();
        switchingTab = true;
        editor.SwitchTo(data.Tabs[0].State);
        switchingTab = false;
        foreach (var item in data.Tabs)
            tabs.Add(new DocTab { Stored = tabs.Count == 0 ? null : item.State, CamX = item.Info.CamX, CamY = item.Info.CamY, Zoom = item.Info.Zoom });
        activeTab = 0;
        if (data.ActiveIndex != 0) SwitchToTab(data.ActiveIndex);

        // Only drop the old copies once this window's own session holds the same work.
        if (SaveSession())
        {
            foreach (var s in data.SourceSessions) SessionStore.Default.Discard(s);
            foreach (var (_, file) in data.LegacyBackups) AutoSaveStore.Default.Discard(file);
        }
        BuildTabStrip();
        restoreNote = $"เปิดงานล่าสุดคืนมา {data.Tabs.Count} แท็บ" +
                      (data.UnsavedCount > 0 ? $" (ยังไม่ได้บันทึก {data.UnsavedCount} แท็บ — งานไม่หาย กด Ctrl+S เมื่อพร้อม)" : "") +
                      (data.MissingCount > 0 ? $" • หาไฟล์ไม่เจอ {data.MissingCount} ไฟล์ (ถูกย้าย/ลบ หรืออยู่บน USB ที่ไม่ได้เสียบ)" : "");
        return true;
    }

    string? restoreNote;
}
