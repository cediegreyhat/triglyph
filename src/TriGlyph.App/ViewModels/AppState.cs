using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TriGlyph.App.ViewModels
{
    /// <summary>Live state the views bind to.</summary>
    public sealed class AppState : INotifyPropertyChanged
    {
        private string _display = "--";
        private string _unitSuffix = "C";
        private double? _celsius;
        private string _status = "starting up";
        private string _source = "-";
        private string _device = "not detected";
        private string _matchReason = "";
        private string _caveat;
        private bool _isStale = true;
        private bool _isConnected;

        public event PropertyChangedEventHandler PropertyChanged;

        // The dispatcher that created this state. Every mutation must happen on
        // it: cross-thread mutation is only "safe today" because the dispatcher
        // timer happens to be the sole actor, and the day a background writer
        // appears it corrupts the bound collections with no error at all.
        private readonly System.Windows.Threading.Dispatcher _owner =
            System.Windows.Threading.Dispatcher.CurrentDispatcher;

        public string Display { get => _display; set => Set(ref _display, value); }
        public string UnitSuffix { get => _unitSuffix; set => Set(ref _unitSuffix, value); }

        /// <summary>The raw Celsius reading, when there is one — colour bands and the
        /// tray icon reason in Celsius, never in the display unit.</summary>
        public double? Celsius { get => _celsius; set => Set(ref _celsius, value); }
        public string Status { get => _status; set => Set(ref _status, value); }
        public string Source { get => _source; set => Set(ref _source, value); }
        public string Device { get => _device; set => Set(ref _device, value); }
        public string MatchReason { get => _matchReason; set => Set(ref _matchReason, value); }

        /// <summary>The reading source's honesty caveat — a board temperature is not a
        /// core temperature. Empty string (not null) when nothing is wrong, so views
        /// can bind visibility without null checks.</summary>
        public string Caveat { get => _caveat; set => Set(ref _caveat, value); }
        public bool IsStale { get => _isStale; set => Set(ref _isStale, value); }
        public bool IsConnected { get => _isConnected; set => Set(ref _isConnected, value); }

        /// <summary>The structured ring, newest first, as renderable lines.</summary>
        public ObservableCollection<string> Ring { get; } = new ObservableCollection<string>();

        /// <summary>Per-source health lines for the settings panel: name, state,
        /// last detail, and when it last produced a reading.</summary>
        public ObservableCollection<string> SourceHealth { get; } = new ObservableCollection<string>();

        public ObservableCollection<string> Candidates { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> Reports { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> Log { get; } = new ObservableCollection<string>();

        public void AppendLog(string line)
        {
            if (!_owner.CheckAccess())
            {
                throw new InvalidOperationException("AppState.AppendLog mutated off the UI thread");
            }

            string safe = (line ?? "").Replace('\r', ' ').Replace('\n', ' ');
            if (safe.Length > 300) safe = safe.Substring(0, 300) + "…";
            Log.Insert(0, safe);
            while (Log.Count > 400)
            {
                Log.RemoveAt(Log.Count - 1);
            }
        }

        private void Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (!_owner.CheckAccess())
            {
                throw new InvalidOperationException(
                    "AppState." + name + " mutated off the UI thread");
            }

            if (Equals(field, value))
            {
                return;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}