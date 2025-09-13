using Avalonia.Controls;
using PLAY929.ViewModels;

namespace PLAY929
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainWindowViewModel();
        }
    }
}