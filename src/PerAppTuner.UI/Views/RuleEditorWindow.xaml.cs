using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using PerAppTuner.Core.Models;
using PerAppTuner.Infrastructure.Windows.Process;
using PerAppTuner.UI.ViewModels;

namespace PerAppTuner.UI.Views;

public partial class RuleEditorWindow : Window
{
    private readonly RuleEditorViewModel _viewModel;

    public Rule? SavedRule { get; private set; }
    public bool WasDeleted { get; private set; }

    public RuleEditorWindow(RuleEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.DeleteRequested += () =>
        {
            var result = System.Windows.MessageBox.Show(
                $"确认删除规则 \"{_viewModel.RuleName}\"？",
                "删除规则",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                WasDeleted = true;
                DialogResult = false;
                Close();
            }
        };

        Loaded += async (_, _) => await _viewModel.InitializeAsync();
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        var rule = await _viewModel.SaveAsync();
        if (rule != null)
        {
            SavedRule = rule;
            DialogResult = true;
            Close();
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnAppDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is AppSelectorService.AppEntry entry)
        {
            _viewModel.SelectAppCommand.Execute(entry);
        }
    }

    private void OnBrowseExe(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "可执行文件 (*.exe)|*.exe",
            Title = "选择应用程序"
        };

        if (dialog.ShowDialog() == true)
        {
            var exePath = dialog.FileName;
            var processName = System.IO.Path.GetFileName(exePath);
            _viewModel.ProcessName = processName;
            if (string.IsNullOrWhiteSpace(_viewModel.RuleName))
            {
                _viewModel.RuleName = System.IO.Path.GetFileNameWithoutExtension(exePath);
            }
        }
    }
}
