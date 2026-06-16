using System.Windows;
using PerAppTuner.UI.ViewModels;

namespace PerAppTuner.UI.Views;

public partial class FirstRunGuideWindow : Window
{
    public FirstRunGuideWindow(FirstRunGuideViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
