using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using GetUp.Models;
using GetUp.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using WinRT.Interop;

namespace GetUp
{
    public sealed partial class MainWindow : Window
    {
        private readonly ObservableCollection<PackageInfo> _updateAvailable = new();
        private readonly ObservableCollection<PackageInfo> _upToDate = new();
        private Storyboard? _spinStoryboard;

        public MainWindow()
        {
            InitializeComponent();

            UpdateAvailableList.ItemsSource = _updateAvailable;
            UpToDateList.ItemsSource = _upToDate;

            InitializeWindow();
            AppTitleBar.Loaded += async (_, _) => await ScanAsync();
        }

        private void InitializeWindow()
        {
            SystemBackdrop = new MicaBackdrop();
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            ResizeAndCenter(880, 640);
        }

        private void ResizeAndCenter(int width, int height)
        {
            IntPtr hwnd = WindowNative.GetWindowHandle(this);
            var monitorInfo = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
            GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref monitorInfo);

            int x = monitorInfo.rcWork.Left + (monitorInfo.rcWork.Width - width) / 2;
            int y = monitorInfo.rcWork.Top + (monitorInfo.rcWork.Height - height) / 2;
            SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, SWP_NOZORDER);
        }

        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
        private const uint SWP_NOZORDER = 0x0004;

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public uint cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private void StartTitleBarSpin()
        {
            if (_spinStoryboard is null)
            {
                var animation = new DoubleAnimation
                {
                    From = 0,
                    To = 360,
                    Duration = TimeSpan.FromSeconds(1),
                    RepeatBehavior = RepeatBehavior.Forever,
                    EnableDependentAnimation = true,
                };
                Storyboard.SetTarget(animation, TitleBarIcon);
                Storyboard.SetTargetProperty(animation, "(UIElement.RenderTransform).(CompositeTransform.Rotation)");

                _spinStoryboard = new Storyboard();
                _spinStoryboard.Children.Add(animation);
            }

            _spinStoryboard.Begin();
        }

        private void StopTitleBarSpin()
        {
            _spinStoryboard?.Stop();
            TitleBarIconTransform.Rotation = 0;
        }

        private async Task ScanAsync()
        {
            StartTitleBarSpin();
            UpdateAllButton.IsEnabled = false;
            CheckNowButton.IsEnabled = false;
            StatusRow.Visibility = Visibility.Collapsed;

            try
            {
                var packages = await WingetService.ScanAsync();

                var updates = packages.Where(p => p.HasUpdate).ToList();
                var upToDate = packages.Where(p => !p.HasUpdate).ToList();

                _updateAvailable.Clear();
                foreach (var package in updates)
                {
                    _updateAvailable.Add(package);
                }

                _upToDate.Clear();
                foreach (var package in upToDate)
                {
                    _upToDate.Add(package);
                }

                UpdateAvailableList.Visibility = updates.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                UpToDateList.Visibility = upToDate.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                NoPackagesText.Visibility = upToDate.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                StaleTitle.Text = $"{updates.Count} Stale";
                FreshTitle.Text = $"{upToDate.Count} Fresh";

                // With nothing stale the whole Stale section goes away and the
                // Fresh header carries a Check Now button instead; with stale
                // packages, vice versa.
                bool hasStale = updates.Count > 0;
                StaleSection.Visibility = hasStale ? Visibility.Visible : Visibility.Collapsed;
                CheckNowButton.Visibility = hasStale ? Visibility.Collapsed : Visibility.Visible;
                CheckNowButton.Content = "Check Now";
                CheckNowButton.IsEnabled = !hasStale;

                UpdateAllButton.Content = "Update All";
                UpdateAllButton.IsEnabled = hasStale;

                // Counts live in the section titles now; hide the status line.
                StatusText.Text = string.Empty;
                StatusRow.Visibility = Visibility.Collapsed;
                StopTitleBarSpin();
            }
            catch (Exception ex)
            {
                StopTitleBarSpin();
                // Restore whichever button the previous results left showing.
                UpdateAllButton.Content = "Update All";
                UpdateAllButton.IsEnabled = _updateAvailable.Count > 0;
                CheckNowButton.Content = "Check Now";
                CheckNowButton.IsEnabled = CheckNowButton.Visibility == Visibility.Visible;
                StatusRow.Visibility = Visibility.Visible;
                StatusText.Text = $"Scan failed: {ex.Message}";
            }
        }

        private static StackPanel SpinnerLabel(string text)
        {
            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    new ProgressRing { IsActive = true, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center },
                },
            };
        }

        private void SetUpdatingButton(int percent)
        {
            // Progress lives on the button itself: spinner + "Updating {%}".
            UpdateAllButton.Content = SpinnerLabel($"Updating {percent}%");
        }

        private async void CheckNowButton_Click(object sender, RoutedEventArgs e)
        {
            // Mirror Update All: spinner on the button itself while checking.
            // ScanAsync spins the title-bar icon, disables both buttons, and
            // restores this button's label/enabled state when it finishes
            // (or swaps in Update All if new stale packages appear).
            CheckNowButton.Content = SpinnerLabel("Checking...");
            await ScanAsync();
        }

        private async void UpdateAllButton_Click(object sender, RoutedEventArgs e)
        {
            // Upgrade stale packages one at a time so progress is determinate:
            // overall % on the button itself, plus a per-row spinner.
            var stale = _updateAvailable.ToList();
            if (stale.Count == 0)
            {
                return;
            }

            StartTitleBarSpin();
            UpdateAllButton.IsEnabled = false;
            StatusRow.Visibility = Visibility.Collapsed;
            SetUpdatingButton(0);

            int completed = 0;
            foreach (var package in stale)
            {
                package.SetUpdating(true);
                try
                {
                    await WingetService.UpdatePackageAsync(package.Id);
                }
                catch (Exception ex)
                {
                    StopTitleBarSpin();
                    UpdateAllButton.Content = "Update All";
                    StatusRow.Visibility = Visibility.Visible;
                    StatusText.Text = $"Update failed: {ex.Message}";
                    package.SetUpdating(false);
                    await ScanAsync();
                    return;
                }

                package.SetUpdating(false);
                completed++;
                int percent = completed * 100 / stale.Count;
                SetUpdatingButton(percent);
            }

            await ScanAsync();
        }
    }
}
