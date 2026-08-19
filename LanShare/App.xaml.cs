using System;
using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using LanShare.Server;
using Microsoft.Win32;

namespace LanShare;

public partial class App : Application
{
    public static WebHost? Host { get; private set; }
    public static bool ReallyExit { get; private set; }

    private TaskbarIcon? _tray;
    private MainWindow? _main;

    private async void OnStartup(object sender, StartupEventArgs e)
    {
        Host = new WebHost();
        await Host.StartAsync();

        try
        {
            _tray = new TaskbarIcon
            {
                IconSource = LoadTrayIcon(),
                ToolTipText = $"LanShare — {Host.LanUrl}",
                ContextMenu = (ContextMenu)Resources["TrayMenu"]
            };
            _tray.TrayLeftMouseDown += (_, __) => ShowMainWindow();
            _tray.NoLeftClickDelay = true;
            _tray.ContextMenu!.Opened += (_, __) => SyncAutoStartCheck();
            _tray.ForceCreate();
        }
        catch (Exception ex)
        {
            MessageBox.Show("托盘图标创建失败:\n" + ex, "LanShare");
        }

        ShowMainWindow();
    }

    private static System.Windows.Media.ImageSource? LoadTrayIcon()
    {
        // 1. 优先从 pack URI(资源被 <Resource> 打进程序集)
        try
        {
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.UriSource = new Uri("pack://application:,,,/LanShare;component/Resources/tray.ico", UriKind.Absolute);
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch { }

        // 2. 兜底:从 exe 同目录读文件
        try
        {
            var path = System.IO.Path.Combine(
                AppContext.BaseDirectory, "Resources", "tray.ico");
            if (System.IO.File.Exists(path))
            {
                var img = new System.Windows.Media.Imaging.BitmapImage();
                img.BeginInit();
                img.UriSource = new Uri(path, UriKind.Absolute);
                img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                img.EndInit();
                img.Freeze();
                return img;
            }
        }
        catch { }
        return null;
    }

    private void ShowMainWindow()
    {
        if (_main is null || !_main.IsLoaded)
        {
            _main = new MainWindow();
            _main.Show();
        }
        else
        {
            if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
            _main.Show();
            _main.Activate();
            _main.Topmost = true; _main.Topmost = false;
        }
    }

    private void OpenMainWindow_Click(object sender, RoutedEventArgs e) => ShowMainWindow();

    private void CopyLanUrl_Click(object sender, RoutedEventArgs e)
    {
        var url = Host?.LanUrl ?? Host?.BaseUrl ?? "";
        if (!string.IsNullOrEmpty(url))
        {
            try { Clipboard.SetText(url); } catch { }
            _tray?.ShowNotification(
                title: "已复制",
                message: url,
                icon: NotificationIcon.Info);
        }
    }

    private async void Exit_Click(object sender, RoutedEventArgs e)
    {
        ReallyExit = true;
        _tray?.Dispose();
        _tray = null;
        if (Host is not null) await Host.StopAsync();
        Shutdown();
    }

    // ---------- 开机自启 ----------
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "LanShare";

    private static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            var v = key?.GetValue(RunValueName) as string;
            if (string.IsNullOrEmpty(v)) return false;
            var expected = "\"" + System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName + "\"";
            return string.Equals(v, expected, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static void SetAutoStart(bool enable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (key is null) return;
        if (enable)
        {
            var exe = System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName!;
            key.SetValue(RunValueName, "\"" + exe + "\"");
        }
        else
        {
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
    }

    private void SyncAutoStartCheck()
    {
        var menu = (ContextMenu)Resources["TrayMenu"];
        foreach (var item in menu.Items)
        {
            if (item is MenuItem mi && mi.Header?.ToString() == "开机自启")
            {
                mi.IsChecked = IsAutoStartEnabled();
                break;
            }
        }
    }

    private void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem mi) return;
        try
        {
            SetAutoStart(mi.IsChecked);
            _tray?.ShowNotification(
                title: "LanShare",
                message: mi.IsChecked ? "已开启开机自启" : "已关闭开机自启",
                icon: NotificationIcon.Info);
        }
        catch (Exception ex)
        {
            MessageBox.Show("设置失败:" + ex.Message, "LanShare");
            mi.IsChecked = IsAutoStartEnabled();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }
}
