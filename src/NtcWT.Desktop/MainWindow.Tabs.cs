using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NtcWT.Core;
using IOPath = System.IO.Path;

namespace NtcWT.Desktop;

/// <summary>
/// Document tabs and disk session: several patterns open at once, each with its own undo and view, and
/// every open tab written to %LOCALAPPDATA%/NtcWT/sessions (~/.local/share/NtcWT/sessions on Linux) every 10s.
/// </summary>
public partial class MainWindow
{
    sealed class DocTab
    {
        public string Id = Guid.NewGuid().ToString("N");
        public Editor.DocumentState? Stored;
        public int CamX, CamY;
        public double Zoom;
        public long Version, SavedVersion = -1;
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
        TabScroll.AddHandler(PointerWheelChangedEvent, (_, e) =>
        {
            TabScroll.Offset = new Vector(Math.Max(0, TabScroll.Offset.X - e.Delta.Y * 40), TabScroll.Offset.Y);
            e.Handled = true;
        }, RoutingStrategies.Tunnel);

        if (ScreenshotPath != null) return;
        sessionTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(SessionSeconds) };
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
        return path != null ? IOPath.GetFileName(path) : string.IsNullOrWhiteSpace(doc.Settings.PatternName) ? "ลายใหม่" : doc.Settings.PatternName;
    }

    readonly List<(Border Tab, Ellipse Dot)> tabViews = [];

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

            var dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = AppTheme.Warning,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsVisible = dirty,
            };
            ToolTip.SetTip(dot, "ยังไม่บันทึก");

            var close = new Button
            {
                Content = Icons.Make("close", 10),
                MinWidth = 20,
                MinHeight = 20,
                Width = 20,
                Height = 20,
                Padding = new Thickness(0),
                Margin = new Thickness(8, 0, 0, 0),
            };
            close.Classes.Add("icon");
            ToolTip.SetTip(close, "ปิดแท็บ (Ctrl+W)");
            close.Click += async (_, _) => await CloseTabAsync(index);

            var label = new TextBlock
            {
                Text = TabTitle(t),
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 200,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = active ? AppTheme.Text : AppTheme.TextSecondary,
                FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal,
            };

            var row = new DockPanel();
            DockPanel.SetDock(dot, Dock.Left);
            DockPanel.SetDock(close, Dock.Right);
            row.Children.Add(dot);
            row.Children.Add(close);
            row.Children.Add(label);

            var tab = new Border
            {
                Child = row,
                Padding = new Thickness(12, 0, 6, 0),
                Margin = new Thickness(0, 0, 2, 0),
                MinWidth = 110,
                CornerRadius = new CornerRadius(6, 6, 0, 0),
                Cursor = HandCursors.Hand,
                Background = active ? AppTheme.Back : Brushes.Transparent,
                BorderBrush = active ? AppTheme.Accent : Brushes.Transparent,
                BorderThickness = new Thickness(0, 2, 0, 0),
            };
            ToolTip.SetTip(tab, (path ?? "ยังไม่ได้บันทึกเป็นไฟล์") + "\nคลิกกลาง (ล้อเมาส์) = ปิด • Ctrl+Tab = แท็บถัดไป");

            tab.PointerPressed += (_, e) =>
            {
                var kind = e.GetCurrentPoint(tab).Properties.PointerUpdateKind;
                if (kind == PointerUpdateKind.MiddleButtonPressed)
                {
                    _ = CloseTabAsync(index);
                    e.Handled = true;
                }
                else if (kind == PointerUpdateKind.LeftButtonPressed)
                {
                    if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) == null)
                        SwitchToTab(index);
                }
            };
            if (!active)
            {
                tab.PointerEntered += (_, _) => tab.Background = AppTheme.Hover;
                tab.PointerExited += (_, _) => tab.Background = Brushes.Transparent;
            }
            TabStrip.Children.Add(tab);
            tabViews.Add((tab, dot));
        }
        if (activeTab < TabStrip.Children.Count)
        {
            var on = TabStrip.Children[activeTab];
            Dispatcher.UIThread.Post(() => on.BringIntoView(), DispatcherPriority.Loaded);
        }
    }

    /// <summary>Unsaved dots and names, after edits and saves (cheaper than rebuilding the bar).</summary>
    void UpdateTabLabels()
    {
        if (tabViews.Count != tabs.Count) { BuildTabStrip(); return; }
        for (int i = 0; i < tabs.Count; i++)
        {
            var (_, path, dirty, _) = TabInfo(tabs[i]);
            tabViews[i].Dot.IsVisible = dirty;
            if (tabViews[i].Tab.Child is DockPanel { Children.Count: 3 } row && row.Children[2] is TextBlock label)
                label.Text = TabTitle(tabs[i]);
            ToolTip.SetTip(tabViews[i].Tab, (path ?? "ยังไม่ได้บันทึกเป็นไฟล์") + "\nคลิกกลาง (ล้อเมาส์) = ปิด • Ctrl+Tab = แท็บถัดไป");
        }
    }

    // ---- opening, switching, closing --------------------------------------------------------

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

    bool ActivateTabFor(string path)
    {
        string full = IOPath.GetFullPath(path);
        for (int i = 0; i < tabs.Count; i++)
        {
            if (TabInfo(tabs[i]).Path is { } p && PathComparer.Equals(IOPath.GetFullPath(p), full))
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

    async Task CloseTabAsync(int index)
    {
        if (index < 0 || index >= tabs.Count) return;
        if (TabInfo(tabs[index]).Dirty)
        {
            SwitchToTab(index);
            if (!await ConfirmDiscardAsync()) return;
            index = activeTab;
        }
        string name = TabTitle(tabs[index]);
        if (tabs.Count == 1)
        {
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

    async void OnCloseTab(object? sender, RoutedEventArgs? e) => await CloseTabAsync(activeTab);

    void OnNewTab(object? sender, RoutedEventArgs? e) => OnNew(null, null);

    // ---- session on disk ----------------------------------------------------------------------

    (List<SessionTab> Tabs, int Active, List<(DocTab Tab, long Version)> Versions) CaptureSessionSnapshot()
    {
        RememberView(ActiveDoc);
        var list = new List<SessionTab>();
        var versions = new List<(DocTab Tab, long Version)>();
        foreach (var t in tabs)
        {
            var (doc, path, dirty, named) = TabInfo(t);
            if (t.Pristine && !dirty && path == null) continue;
            bool keepContent = dirty || path == null;
            bool reuseExisting = keepContent && t.Version == t.SavedVersion && SessionStore.Default.HasWrittenContent(t.Id, t.Version);
            list.Add(new SessionTab
            {
                Id = t.Id,
                FilePath = path,
                Dirty = dirty,
                HeaderNameExplicit = named,
                CamX = t.CamX,
                CamY = t.CamY,
                Zoom = t.Zoom,
                Content = keepContent && !reuseExisting ? PatternSnapshot.From(doc, path) : null,
                KeepExistingContent = reuseExisting,
                Version = t.Version,
            });
            versions.Add((t, t.Version));
        }
        int active = Math.Max(0, list.FindIndex(x => x.Id == ActiveDoc.Id));
        return (list, active, versions);
    }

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

    bool RestoreSession()
    {
        var data = SessionStore.Default.RestoreOrphans(AutoSaveStore.Default);
        if (data.Tabs.Count == 0)
        {
            foreach (var s in data.SourceSessions) SessionStore.Default.Discard(s);
            return false;
        }

        tabs.Clear();
        switchingTab = true;
        editor.SwitchTo(data.Tabs[0].State);
        switchingTab = false;
        foreach (var item in data.Tabs)
            tabs.Add(new DocTab { Stored = tabs.Count == 0 ? null : item.State, CamX = item.Info.CamX, CamY = item.Info.CamY, Zoom = item.Info.Zoom });
        activeTab = 0;
        if (data.ActiveIndex != 0) SwitchToTab(data.ActiveIndex);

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
