using System.Windows;
using System.Windows.Controls;
using System.Windows;
using SecureChat.NewClient.ViewModels;
using System;

namespace SecureChat.NewClient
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
