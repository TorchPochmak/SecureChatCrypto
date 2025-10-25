using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SecureChat.NewClient.ViewModels;

namespace SecureChat.NewClient.Views
{
    public partial class PersChatView : UserControl
    {
        public PersChatView()
        {
            InitializeComponent();
            this.DataContextChanged += PersChatView_DataContextChanged;
        }

        private void PersChatView_DataContextChanged(object? sender, DependencyPropertyChangedEventArgs e)
        {
            if (MessagesItemsControl != null && e.NewValue is PersChatViewModel vm)
            {
                var items = MessagesItemsControl.Items;
                
                if (e.OldValue is PersChatViewModel)
                {
                    items.CurrentChanged -= ScrollToBottom;
                }

                items.CurrentChanged += ScrollToBottom;
                ScrollToBottom(null, null);
            }
        }

        private void ScrollToBottom(object sender, System.EventArgs e)
        {
            Dispatcher.BeginInvoke(new System.Action(() => 
            {
                MessagesScrollViewer?.ScrollToEnd();
            }), System.Windows.Threading.DispatcherPriority.ContextIdle);
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effects = DragDropEffects.Copy;
            else
                e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            if (DataContext is PersChatViewModel vm && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                vm.HandleDroppedFilesCommand.Execute(files);
            }
        }

        private void DownloadFile_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is PersChatViewModel vm && sender is Button b && b.Tag != null)
            {
                var param = b.Tag;
                if (param is MessageModel model && !string.IsNullOrEmpty(model.Content))
                {
                    var sfd = new Microsoft.Win32.SaveFileDialog()
                    {
                        FileName = model.FileName ?? "file",
                        Filter = "All files (*.*)|*.*"
                    };
                    var res = sfd.ShowDialog();
                    if (res == true)
                    {
                        try
                        {
                            var bytes = System.Convert.FromBase64String(model.Content);
                            System.IO.File.WriteAllBytes(sfd.FileName, bytes);
                            return;
                        }
                        catch {
                        
                        }
                    }
                }
                 vm.DownloadFileCommand.Execute(param);
            }
        }

        private void Send_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is PersChatViewModel vm)
            {
                if (vm.SendMessageCommand.CanExecute(null)) vm.SendMessageCommand.Execute(null);
            }
        }
    }
}
