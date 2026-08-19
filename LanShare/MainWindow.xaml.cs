using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace LanShare;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LanShare", "WebView2");
        Directory.CreateDirectory(userDataFolder);

        var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
        await WebView.EnsureCoreWebView2Async(env);

        var url = App.Host?.BaseUrl ?? "about:blank";
        WebView.CoreWebView2.Navigate(url);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!App.ReallyExit)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
