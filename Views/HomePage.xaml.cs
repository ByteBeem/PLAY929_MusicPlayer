using Avalonia.Controls;
using PLAY929.ViewModels;


namespace PLAY929.Views
{
    public partial class HomePage : UserControl
    {
        public HomePage()
        {
            InitializeComponent();
            DataContext = new HomePageViewModel();
        }
    }
}