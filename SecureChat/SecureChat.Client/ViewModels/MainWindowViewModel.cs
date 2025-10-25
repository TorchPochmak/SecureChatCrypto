using Avalonia.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SecureChat.Client.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private UserControl _currentPage;
    private Stack<UserControl> _navigationStack = new Stack<UserControl>();

    public UserControl CurrentPage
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
        //ShowRegister();
    }

    public void ShowRegister()
    {
        _navigationStack.Clear(); // Clear navigation on showing register
        var view = new SecureChat.Client.Views.RegisterView { DataContext = new RegisterViewModel(this) };
        CurrentPage = view;
    }

    public void ShowChats()
    {
        // Start LongPolling when entering chats view (user is authenticated)
        Services.EventService.Instance.StartLongPolling();
        
        // Clear navigation when showing main chats view
        _navigationStack.Clear();
        
        var view = new SecureChat.Client.Views.ChatsView { DataContext = new ChatsViewModel(this) };
        CurrentPage = view;
    }

    public void ShowPersChat(int chatId, string algorithm, string padding, string mode)
    {
        var view = new SecureChat.Client.Views.PersChatView
        {
            DataContext = new PersChatViewModel(this, chatId, algorithm, padding, mode)
        };
        CurrentPage = view;
    }

    public void ShowLogin()
    {
        // Stop LongPolling when logging out
        Services.EventService.Instance.StopLongPolling();
        
        // Clear navigation on logout
        _navigationStack.Clear();
        
        var view = new SecureChat.Client.Views.LoginView { DataContext = new LoginViewModel(this) };
        CurrentPage = view;
    }

    public void NavigateBack()
    {
        if (_navigationStack.Count > 0)
        {
            var previousPage = _navigationStack.Pop();
            _currentPage = previousPage;
            OnPropertyChanged(nameof(CurrentPage));
            
            // Refresh data if navigating back to chats
            if (previousPage is Views.ChatsView)
            {
                (previousPage.DataContext as ChatsViewModel)?.LoadChatsCommand.Execute(null);
            }
        }
        else
        {
            ShowChats(); // Fallback to chats list if no navigation history
        }
    }
}
