using System.IO;
using System.Windows;

namespace PerAppTuner.UI.Services;

/// <summary>
/// 系统托盘图标服务。AD-01 决策：通过 System.Windows.Forms.NotifyIcon 实现。
/// 单例，由 CompositionRoot 持有。
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private readonly System.Windows.Forms.ContextMenuStrip _contextMenu;
    private readonly System.Windows.Forms.ToolStripMenuItem _toggleRulesItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _activeRulesItem;
    private bool _rulesEnabled = true;

    public TrayIconService()
    {
        _contextMenu = BuildContextMenu();
        _toggleRulesItem = (System.Windows.Forms.ToolStripMenuItem)_contextMenu.Items[0];
        _activeRulesItem = (System.Windows.Forms.ToolStripMenuItem)_contextMenu.Items[1];

        // 从嵌入资源或文件加载图标；暂无则用系统默认图标
        var icon = LoadIcon();

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = icon,
            Text = "PerAppTuner — Light and Sound obey the Apex.",
            Visible = true,
            ContextMenuStrip = _contextMenu
        };

        _notifyIcon.MouseClick += OnMouseClick;
    }

    /// <summary>
    /// 左键单击弹出快速面板（由外部订阅）。
    /// </summary>
    public event Action? LeftClick;

    /// <summary>
    /// 打开主窗口（由外部订阅）。
    /// </summary>
    public event Action? OpenMainWindowRequested;

    /// <summary>
    /// 退出应用（由外部订阅）。
    /// </summary>
    public event Action? ExitRequested;

    /// <summary>
    /// 请求打开设置窗口（由外部订阅）。
    /// </summary>
    public event Action? SettingsRequested;

    /// <summary>
    /// 规则暂停/恢复状态。
    /// </summary>
    public bool RulesEnabled
    {
        get => _rulesEnabled;
        private set
        {
            _rulesEnabled = value;
            _toggleRulesItem.Checked = value;
            _notifyIcon.Text = value ? "PerAppTuner — Light and Sound obey the Apex." : "PerAppTuner (已暂停)";
        }
    }

    public void SetRulesEnabled(bool enabled) => RulesEnabled = enabled;

    /// <summary>
    /// 更新悬停提示中的激活规则列表。
    /// </summary>
    public void SetActiveRules(IReadOnlyList<string> ruleNames)
    {
        _activeRulesItem.DropDownItems.Clear();

        if (ruleNames.Count == 0)
        {
            _activeRulesItem.DropDownItems.Add("(无)", null, OnNullClick);
        }
        else
        {
            foreach (var name in ruleNames)
            {
                _activeRulesItem.DropDownItems.Add(name, null, OnNullClick);
            }
        }
    }

    public void ShowBalloonTip(string title, string text, System.Windows.Forms.ToolTipIcon icon)
    {
        _notifyIcon.ShowBalloonTip(3000, title, text, icon);
    }

    private System.Windows.Forms.ContextMenuStrip BuildContextMenu()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();

        var toggleItem = new System.Windows.Forms.ToolStripMenuItem("启用所有规则")
        {
            CheckOnClick = true,
            Checked = true
        };
        toggleItem.Click += (_, _) =>
        {
            RulesEnabled = toggleItem.Checked;
        };

        // 宽 240px 足够显示进程名
        var rulesHintItem = new System.Windows.Forms.ToolStripMenuItem("当前激活规则 ►")
        {
            DropDown = { AutoClose = false }
        };
        rulesHintItem.DropDownItems.Add("(无)", null, OnNullClick);

        var openItem = new System.Windows.Forms.ToolStripMenuItem("打开主界面");
        openItem.Click += (_, _) => OpenMainWindowRequested?.Invoke();

        var settingsItem = new System.Windows.Forms.ToolStripMenuItem("设置");
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke();

        var exitItem = new System.Windows.Forms.ToolStripMenuItem("退出");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(toggleItem);
        menu.Items.Add(rulesHintItem);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(settingsItem);
        menu.Items.Add(openItem);
        menu.Items.Add(exitItem);

        return menu;
    }

    private void OnMouseClick(object? sender, System.Windows.Forms.MouseEventArgs e)
    {
        if (e.Button == System.Windows.Forms.MouseButtons.Left)
        {
            LeftClick?.Invoke();
        }
    }

    private static void OnNullClick(object? sender, EventArgs e)
    {
        // 占位，不做任何操作
    }

    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "app.ico");
            if (File.Exists(iconPath))
                return new System.Drawing.Icon(iconPath);
        }
        catch
        {
            // 图标加载失败时使用系统默认图标（不崩溃）
        }

        // 兜底：用 SystemIcons.Application
        return System.Drawing.SystemIcons.Application;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
    }
}
