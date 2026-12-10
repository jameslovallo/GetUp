using System.ComponentModel;
using Microsoft.UI.Xaml;

namespace GetUp.Models
{
    /// <summary>One installed package known to WinGET, with an optional pending update.</summary>
    public sealed class PackageInfo : INotifyPropertyChanged
    {
        public required string Id { get; init; }

        public required string Name { get; init; }

        public required string Version { get; init; }

        public string? LatestVersion { get; init; }

        public bool HasUpdate => !string.IsNullOrEmpty(LatestVersion);

        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _isUpdating;

        /// <summary>True while this package's own upgrade is running (drives the per-row spinner).</summary>
        public bool IsUpdating
        {
            get => _isUpdating;
            private set
            {
                if (_isUpdating == value)
                {
                    return;
                }

                _isUpdating = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsUpdating)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UpdatingVisibility)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VersionVisibility)));
            }
        }

        public Visibility UpdatingVisibility => IsUpdating ? Visibility.Visible : Visibility.Collapsed;

        public Visibility VersionVisibility => IsUpdating ? Visibility.Collapsed : Visibility.Visible;

        public void SetUpdating(bool value) => IsUpdating = value;
    }
}
