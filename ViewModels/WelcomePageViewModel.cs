using System;
using System.Windows.Input;

namespace PLAY929.ViewModels
{
    public class WelcomePageViewModel
    {
        public ICommand EnterCommand { get; }

        public WelcomePageViewModel(Action onEnter)
        {
            EnterCommand = new RelayCommand(_ => onEnter());
        }
    }
}