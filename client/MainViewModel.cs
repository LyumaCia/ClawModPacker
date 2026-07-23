using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;

namespace ModPackerClient
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly Config _config;
        private readonly NetworkManager _network;
        private readonly DatabaseManager _db;
        private readonly FileManager _fileManager;
        private SyncEngine? _syncEngine;

        private string _serverAddress;
        private int _serverPort;
        private string _modsDir;
        private string _username;
        private string _uuid;
        private string _logText = "";
        private int _progressPercent;
        private bool _isSyncing;
        private string _statusText = "就绪";

        public MainViewModel()
        {
            _config = Config.Load("config.json");

            _serverAddress = _config.ServerAddress;
            _serverPort = _config.ServerPort;
            _modsDir = _config.ModsDir;
            _username = _config.Username;
            _uuid = _config.Uuid;

            _network = new NetworkManager();
            _db = new DatabaseManager();
            _fileManager = new FileManager();

            StartSyncCommand = new RelayCommand(async () => await OnStartSync(), () => !IsSyncing);
            SelectModsDirCommand = new RelayCommand(OnSelectModsDir);
            RegenerateDbCommand = new RelayCommand(OnRegenerateDb, () => !IsSyncing);
        }

        // ---------- Properties ----------
        public string ServerAddress
        {
            get => _serverAddress;
            set { _serverAddress = value; OnPropertyChanged(); }
        }

        public int ServerPort
        {
            get => _serverPort;
            set { _serverPort = value; OnPropertyChanged(); }
        }

        public string ModsDir
        {
            get => _modsDir;
            set { _modsDir = value; OnPropertyChanged(); }
        }

        public string Username
        {
            get => _username;
            set { _username = value; OnPropertyChanged(); }
        }

        public string Uuid
        {
            get => _uuid;
            set { _uuid = value; OnPropertyChanged(); }
        }

        public string LogText
        {
            get => _logText;
            set { _logText = value; OnPropertyChanged(); }
        }

        public int ProgressPercent
        {
            get => _progressPercent;
            set { _progressPercent = value; OnPropertyChanged(); }
        }

        public bool IsSyncing
        {
            get => _isSyncing;
            set { _isSyncing = value; OnPropertyChanged(); CommandManager.InvalidateRequerySuggested(); }
        }

        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        // ---------- Commands ----------
        public ICommand StartSyncCommand { get; }
        public ICommand SelectModsDirCommand { get; }
        public ICommand RegenerateDbCommand { get; }

        private async Task OnStartSync()
        {
            if (string.IsNullOrWhiteSpace(ModsDir))
            {
                AppendLog("请先选择 Mods 目录。");
                return;
            }

            if (!Directory.Exists(ModsDir))
            {
                AppendLog("所选 Mods 目录不存在。");
                return;
            }

            if (string.IsNullOrWhiteSpace(Username))
            {
                AppendLog("请输入用户名。");
                return;
            }

            if (string.IsNullOrWhiteSpace(Uuid))
            {
                AppendLog("请输入 UUID。");
                return;
            }

            // 保存配置（持久化用户名/UUID/ModsDir）
            _config.ServerAddress = ServerAddress;
            _config.ServerPort = ServerPort;
            _config.ModsDir = ModsDir;
            _config.Username = Username;
            _config.Uuid = Uuid;
            _config.Save("config.json");

            IsSyncing = true;
            StatusText = "正在连接...";
            AppendLog("开始同步...");

            try
            {
                string caCertFullPath = Path.Combine(_config.CertsDir, _config.CaCertFile);
                if (!File.Exists(caCertFullPath))
                {
                    AppendLog($"错误：未找到 CA 证书文件（{caCertFullPath}）。请将 ca.crt 放入该目录。");
                    StatusText = "错误";
                    return;
                }

                _network.Connect(ServerAddress, ServerPort, caCertFullPath);
                AppendLog("已连接到服务器。");

                _syncEngine = new SyncEngine(
                    _network,
                    _db,
                    _fileManager,
                    ModsDir,
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local_db.json"),
                    AppendLog,
                    (percent, msg) =>
                    {
                        ProgressPercent = percent;
                        StatusText = msg;
                    });

                await _syncEngine.ExecuteAsync(Username, Uuid).ConfigureAwait(false);
                AppendLog("同步成功完成。");
                StatusText = "已完成";
            }
            catch (Exception ex)
            {
                AppendLog($"错误：{ex.Message}");
                StatusText = "出错";
            }
            finally
            {
                IsSyncing = false;
            }
        }

        private void OnSelectModsDir()
        {
            var dialog = new OpenFolderDialog();
            if (dialog.ShowDialog() == true)
            {
                ModsDir = dialog.FolderName;
                _config.ModsDir = ModsDir;
                _config.Save("config.json");
                AppendLog($"Mods 目录已设置为：{ModsDir}");
            }
        }

        private void OnRegenerateDb()
        {
            if (string.IsNullOrWhiteSpace(ModsDir))
            {
                AppendLog("请先选择 Mods 目录。");
                return;
            }
            _db.Initialize(ModsDir, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local_db.json"));
            AppendLog("本地数据库已重新生成。");
        }

        private void AppendLog(string message)
        {
            var timestamp = DateTime.Now.ToString("HH:mm:ss");
            LogText += $"[{timestamp}] {message}\n";
        }

        // ---------- INotifyPropertyChanged ----------
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // ---------- RelayCommand ----------
    public class RelayCommand : ICommand
    {
        private readonly Func<Task>? _asyncExecute;
        private readonly Action? _execute;
        private readonly Func<bool>? _canExecute;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public RelayCommand(Func<Task> asyncExecute, Func<bool>? canExecute = null)
        {
            _asyncExecute = asyncExecute;
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

        public async void Execute(object? parameter)
        {
            if (_asyncExecute != null)
                await _asyncExecute();
            else
                _execute?.Invoke();
        }
    }
}