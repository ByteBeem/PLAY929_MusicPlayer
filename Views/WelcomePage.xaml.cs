using Avalonia.Controls;
using PLAY929.ViewModels;
using System;

namespace PLAY929.Views
{
    public partial class WelcomePage : UserControl
    {
        public WelcomePage()
        {
            InitializeComponent();
            DataContext = new WelcomePageViewModel(OnEnterClicked);
        }

          private void OnEnterClicked()
        {
            if (this.VisualRoot is Window window)
            {
                window.Content = new HomePage(); 
            }
        }
    }
}