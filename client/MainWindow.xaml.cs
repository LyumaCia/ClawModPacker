using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace ModPackerClient
{
    public partial class MainWindow : Window
    {
        private MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;

            // ★ 订阅属性变化，当日志文本更新时自动滚动到底部
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.LogText))
            {
                // 在 UI 线程上执行滚动
                Dispatcher.Invoke(() =>
                {
                    LogBox.ScrollToEnd();
                });
            }
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}