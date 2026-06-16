using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace PerAppTuner.UI.Controls;

public partial class MonitorBrightnessItem : System.Windows.Controls.UserControl
{
    public MonitorBrightnessItem()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 滑块拖拽完成时通知 ViewModel 发送最终亮度值。
    /// </summary>
    private void OnDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (DataContext is ViewModels.MonitorBrightnessViewModel vm)
        {
            vm.OnDragCompleted();
        }
    }
}
