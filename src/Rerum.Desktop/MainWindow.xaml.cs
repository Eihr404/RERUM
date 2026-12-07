using System.Windows;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop;

public partial class MainWindow : Window
{
    internal MainWindow()
    {
        InitializeComponent();
        DataContext = new ShellViewModel();
        Width = Math.Min(Width, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Min(Height, Math.Max(MinHeight, SystemParameters.WorkArea.Height));
    }
}
