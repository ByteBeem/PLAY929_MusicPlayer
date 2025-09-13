using Avalonia.Controls;
using ReactiveUI;
using System.Reactive;
using PLAY929.Views;

namespace PLAY929.ViewModels
{
    public class MainWindowViewModel : ReactiveObject
    {
        private UserControl _currentPage = new WelcomePage();
        public UserControl CurrentPage
        {
            get => _currentPage;
            set => this.RaiseAndSetIfChanged(ref _currentPage, value);
        }


        public ReactiveCommand<Unit, UserControl> ShowWelcomeCommand { get; }
        public ReactiveCommand<Unit, UserControl> ShowHomeCommand { get;}

        public MainWindowViewModel()
        {
            ShowWelcomeCommand = ReactiveCommand.Create(() => CurrentPage = new WelcomePage());
            ShowHomeCommand = ReactiveCommand.Create(() => CurrentPage = new HomePage());

            CurrentPage = new WelcomePage();
        }
    }
}