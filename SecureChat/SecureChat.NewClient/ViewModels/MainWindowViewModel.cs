using System.Collections.Generic;
using System.Windows.Controls;

namespace SecureChat.NewClient.ViewModels;

public partial class MainWindowViewModel : ViewModelBase, SecureChat.Common.INavigationService
{
    private UserControl? _currentPage;
    private Stack<UserControl> _navigationStack = new Stack<UserControl>();

    public UserControl? CurrentPage
    {
        get => _currentPage;
        set
        {
            if (_currentPage != null)
            {
                _navigationStack.Push(_currentPage);
            }
            _currentPage = value;
            OnPropertyChanged(nameof(CurrentPage));
        }
    }

    public MainWindowViewModel()
    {
        ShowRegister();
    }

    public void ShowRegister()
    {
        _navigationStack.Clear();
        var view = new SecureChat.NewClient.Views.RegisterView { DataContext = new RegisterViewModel(this) };
        CurrentPage = view;
    }

    public void ShowChats()
    {
        Services.EventService.Instance.StartLongPolling();
        _navigationStack.Clear();
        var view = new SecureChat.NewClient.Views.ChatsView { DataContext = new ChatsViewModel(this) };
        CurrentPage = view;
    }

    public void ShowPersChat(int chatId, string algorithm, string padding, string mode)
    {
        var view = new SecureChat.NewClient.Views.PersChatView
        {
            DataContext = new PersChatViewModel(this, chatId, algorithm, padding, mode)
        };
        CurrentPage = view;
    }

    public void ShowLogin()
    {
        Services.EventService.Instance.StopLongPolling();
        _navigationStack.Clear();
        var view = new SecureChat.NewClient.Views.LoginView { DataContext = new LoginViewModel(this) };
        CurrentPage = view;
    }

    public void NavigateBack()
    {
        if (_navigationStack.Count > 0)
        {
            var previousPage = _navigationStack.Pop();
            _currentPage = previousPage;
            OnPropertyChanged(nameof(CurrentPage));

            if (previousPage is SecureChat.NewClient.Views.ChatsView)
            {
                (previousPage.DataContext as ChatsViewModel)?.LoadChatsCommand.Execute(null);
            }
        }
        else
        {
            ShowChats();
        }
    }
}
