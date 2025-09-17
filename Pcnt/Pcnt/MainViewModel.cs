using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Pcnt
{
    /// <summary>
    /// Picking Rate 화면용 ViewModel
    /// </summary>
    public class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        #region Private Fields

        private int _success;
        private int _fail;
        private bool _isRunning;
        private DateTime? _t0;
        private DateTime? _t1;
        private bool _disposed;

        private string _selectedSite;
        private string _displaySite;
        private string _selectedOutlet;
        private string _displayOutlet;
        private string _saveDirectory;

        private readonly DispatcherTimer _timer;

        #endregion

        #region Collections and Properties

        public ObservableCollection<string> Sites { get; } =
            new ObservableCollection<string> { "성남", "제주", "송도" };

        public string SelectedSite
        {
            get => _selectedSite;
            set { SetProperty(ref _selectedSite, value); RaiseCanExecutes(); }
        }

        public string DisplaySite
        {
            get => _displaySite;
            set => SetProperty(ref _displaySite, value);
        }

        public ObservableCollection<string> Outlet { get; } =
            new ObservableCollection<string> { "PP", "PET", "PS" };

        public string SelectedOutlet
        {
            get => _selectedOutlet;
            set { SetProperty(ref _selectedOutlet, value); RaiseCanExecutes(); }
        }

        public string DisplayOutlet
        {
            get => _displayOutlet;
            set => SetProperty(ref _displayOutlet, value);
        }

        public string SaveDirectory
        {
            get => _saveDirectory ?? DefaultSaveDirectory;
            set => SetProperty(ref _saveDirectory, value);
        }

        private static string DefaultSaveDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PickingRateLogs");

        #endregion

        #region Derived Properties

        public int SuccessCount => _success;
        public int FailCount => _fail;
        public int TotalCount => _success + _fail;

        public double SuccessRate => TotalCount == 0 ? 0.0 : (double)_success / TotalCount * 100.0;
        public string SummaryText => $"성공률: {SuccessRate:F1}% ({SuccessCount}/{TotalCount})";

        private TimeSpan CurrentElapsed =>
            _t0 is null ? TimeSpan.Zero : ((_t1 ?? DateTime.Now) - _t0.Value);

        public string ElapsedText => $"경과시간 {CurrentElapsed:hh\\:mm\\:ss}";

        private double ItemsPerMinute
        {
            get
            {
                var sec = CurrentElapsed.TotalSeconds;
                if (sec <= 0) return 0.0;
                return TotalCount * 60.0 / sec;
            }
        }

        public string ThroughputText => $"분당 처리량 {ItemsPerMinute:F1} items/min";

        public bool IsRunning
        {
            get => _isRunning;
            private set
            {
                if (SetProperty(ref _isRunning, value))
                {
                    RaiseCanExecutes();
                }
            }
        }

        #endregion

        #region Commands

        public ICommand StartCommand { get; private set; }
        public ICommand FinishCommand { get; private set; }
        public ICommand ResetCommand { get; private set; }
        public ICommand SuccessCommand { get; private set; }
        public ICommand FailCommand { get; private set; }
        public ICommand SaveCommand { get; private set; }
        public ICommand BrowseFolderCommand { get; private set; }

        public ICommand SetSiteCommand { get; private set; }
        public ICommand SetOutletCommand { get; private set; }

        #endregion

        #region Constructor

        public MainViewModel()
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (_, __) => RaiseTimeRelated();

            InitializeCommands();

            SaveDirectory = DefaultSaveDirectory;
            RaiseAll();
        }

        private void InitializeCommands()
        {
            StartCommand = new RelayCommand(_ => Start(), _ => CanStart());
            FinishCommand = new RelayCommand(_ => Finish(), _ => IsRunning);
            ResetCommand = new RelayCommand(_ => Reset(), _ => true);
            SuccessCommand = new RelayCommand(_ => OnSuccess(), _ => IsRunning);
            FailCommand = new RelayCommand(_ => OnFail(), _ => IsRunning);
            SaveCommand = new RelayCommand(_ => SaveAll(), _ => CanSave());
            BrowseFolderCommand = new RelayCommand(_ => BrowseFolder(), _ => true);

            SetSiteCommand = new RelayCommand(
                _ => DisplaySite = SelectedSite,
                _ => !string.IsNullOrWhiteSpace(SelectedSite));

            SetOutletCommand = new RelayCommand(
                _ => DisplayOutlet = SelectedOutlet,
                _ => !string.IsNullOrWhiteSpace(SelectedOutlet));
        }

        #endregion

        #region Command Logic

        private bool CanStart()
        {
            return !IsRunning &&
                   !string.IsNullOrWhiteSpace(SelectedSite) &&
                   !string.IsNullOrWhiteSpace(SelectedOutlet);
        }

        private void Start()
        {
            if (IsRunning || !CanStart()) return;

            _t0 = DateTime.Now;
            _t1 = null;
            IsRunning = true;
            _timer.Start();
            RaiseTimeRelated();
        }

        private void Finish()
        {
            if (!IsRunning) return;

            _t1 = DateTime.Now;
            IsRunning = false;
            _timer.Stop();
            RaiseTimeRelated();
        }

        private void Reset()
        {
            var result = MessageBox.Show(
                "모든 데이터가 초기화됩니다. 계속하시겠습니까?",
                "Reset Confirmation",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            _success = 0;
            _fail = 0;
            _t0 = null;
            _t1 = null;
            IsRunning = false;
            _timer.Stop();
            RaiseAll();
        }

        private void OnSuccess()
        {
            if (!IsRunning) return;
            _success++;
            RaiseCountsAndDerived();
            RaiseTimeRelated();
        }

        private void OnFail()
        {
            if (!IsRunning) return;
            _fail++;
            RaiseCountsAndDerived();
            RaiseTimeRelated();
        }

        private void BrowseFolder()
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "저장 폴더를 선택하세요";
                dialog.SelectedPath = SaveDirectory;

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    SaveDirectory = dialog.SelectedPath;
                }
            }
        }

        #endregion

        #region Save Logic

        private bool CanSave()
        {
            return !IsRunning
                   && TotalCount > 0
                   && !string.IsNullOrWhiteSpace(SelectedSite)
                   && !string.IsNullOrWhiteSpace(SelectedOutlet);
        }

        private void SaveAll()
        {
            try
            {
                if (!CanSave()) return;

                var site = SanitizeForPath(SelectedSite);
                var now = _t1 ?? DateTime.Now;
                var y = now.ToString("yyyy");
                var ym = now.ToString("yyyyMM");
                var ymd = now.ToString("yyyyMMdd");

                var root = SaveDirectory;
                var dir = Path.Combine(root, site, y, ym);
                Directory.CreateDirectory(dir);

                var basePath = Path.Combine(dir, $"{ymd}_{site}");

                var guid8 = Guid.NewGuid().ToString("N").Substring(0, 8);
                var sessionId = $"{ymd}-{DateTime.Now:HHmmss}-{guid8}";
                var startIso = _t0?.ToString("s") ?? "";
                var endIso = _t1?.ToString("s") ?? "";
                var duration = CurrentElapsed.ToString(@"hh\:mm\:ss");
                var ratePct = SuccessRate.ToString("F1");
                var ipm = ItemsPerMinute.ToString("F1");

                SaveTsv(
                    tsvPath: basePath + ".tsv",
                    sessionId, site, SelectedOutlet ?? "", startIso, endIso,
                    SuccessCount, FailCount, TotalCount, ratePct, ipm, duration, "1.1.0"
                );

                SaveHumanText(
                    txtPath: basePath + ".txt",
                    sessionId, site, SelectedOutlet ?? "", startIso, endIso,
                    SuccessCount, FailCount, TotalCount, ratePct, ipm, duration, "1.1.0"
                );

                MessageBox.Show("저장 완료", "Save", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"저장 실패: {ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void SaveTsv(string tsvPath,
            string sessionId, string site, string outlet, string startIso, string endIso,
            int succ, int fail, int total, string ratePct, string ipm, string duration, string appVer)
        {
            bool hasHeader = File.Exists(tsvPath) && new FileInfo(tsvPath).Length > 0;

            string Esc(string s)
            {
                if (s == null) s = "";
                s = s.Replace("\t", " ");
                s = s.Replace("\r", " ").Replace("\n", " ");
                return s;
            }

            string JoinTsv(params object[] fields)
            {
                var parts = new string[fields.Length];
                for (int i = 0; i < fields.Length; i++)
                    parts[i] = Esc(fields[i]?.ToString());
                return string.Join("\t", parts);
            }

            var sb = new StringBuilder();
            if (!hasHeader)
            {
                sb.AppendLine(JoinTsv(
                    "SessionId", "Site", "Outlet", "StartTime", "EndTime",
                    "Success", "Fail", "Total", "SuccessRate(%)", "ItemsPerMinute", "Duration", "AppVersion"
                ));
            }
            sb.AppendLine(JoinTsv(
                sessionId, site, outlet, startIso, endIso,
                succ, fail, total, ratePct, ipm, duration, appVer
            ));

            File.AppendAllText(tsvPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static void SaveHumanText(string txtPath,
            string sessionId, string site, string outlet, string startIso, string endIso,
            int succ, int fail, int total, string ratePct, string ipm, string duration, string appVer)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Session ID : {sessionId}");
            sb.AppendLine($"Site       : {site}");
            sb.AppendLine($"Outlet     : {outlet}");
            sb.AppendLine($"StartTime  : {startIso}");
            sb.AppendLine($"EndTime    : {endIso}");
            sb.AppendLine($"Success    : {succ}");
            sb.AppendLine($"Fail       : {fail}");
            sb.AppendLine($"Total      : {total}");
            sb.AppendLine($"SuccessRate: {ratePct} %");
            sb.AppendLine($"Items/Min  : {ipm}");
            sb.AppendLine($"Duration   : {duration}");
            sb.AppendLine($"AppVersion : {appVer}");
            sb.AppendLine(new string('-', 48));

            File.AppendAllText(txtPath, sb.ToString(), Encoding.UTF8);
        }

        private static string SanitizeForPath(string name)
        {
            var invalid = new string(Path.GetInvalidFileNameChars()) + new string(Path.GetInvalidPathChars());
            var rx = new Regex($"[{Regex.Escape(invalid)}]");
            var cleaned = rx.Replace(name ?? "", "_").Trim();
            return string.IsNullOrEmpty(cleaned) ? "SITE" : cleaned;
        }

        #endregion

        #region Property Change Notifications

        private void RaiseCountsAndDerived()
        {
            OnPropertyChanged(nameof(SuccessCount));
            OnPropertyChanged(nameof(FailCount));
            OnPropertyChanged(nameof(TotalCount));
            OnPropertyChanged(nameof(SuccessRate));
            OnPropertyChanged(nameof(SummaryText));
        }

        private void RaiseTimeRelated()
        {
            OnPropertyChanged(nameof(ElapsedText));
            OnPropertyChanged(nameof(ThroughputText));
        }

        private void RaiseAll()
        {
            RaiseCountsAndDerived();
            RaiseTimeRelated();
            RaiseCanExecutes();
        }

        private void RaiseCanExecutes()
        {
            (StartCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (FinishCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ResetCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (SuccessCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (FailCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (SaveCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (SetSiteCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (SetOutletCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            if (disposing) _timer?.Stop();
            _disposed = true;
        }

        #endregion
    }

    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Func<object, bool> _canExecute;

        public RelayCommand(Action<object> execute, Func<object, bool> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public bool CanExecute(object parameter) => _canExecute?.Invoke(parameter) ?? true;
        public void Execute(object parameter) => _execute(parameter);

        public event EventHandler CanExecuteChanged;
        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
