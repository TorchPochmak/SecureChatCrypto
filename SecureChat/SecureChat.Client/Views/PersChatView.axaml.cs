using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SecureChat.Client.ViewModels;

namespace SecureChat.Client.Views
{
    public partial class PersChatView : UserControl
    {
        public PersChatView()
        {
            AddHandler(DragDrop.DragEnterEvent, OnDragEnter);
            AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        }

        private void OnDragOver(object? sender, DragEventArgs e)
        {
            if (DataContext is PersChatViewModel vm)
            {
                vm.IsDragOver = e.Data.Contains(DataFormats.FileNames);
            }
            if (e.Data.Contains(DataFormats.FileNames))
            {
                e.DragEffects = DragDropEffects.Copy;
            }
            else
            {
                e.DragEffects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private void OnDragEnter(object? sender, DragEventArgs e)
        {
            if (DataContext is PersChatViewModel vm)
            {
                vm.IsDragOver = e.Data.Contains(DataFormats.FileNames);
            }
        }

        private void OnDragLeave(object? sender, RoutedEventArgs e)
        {
            if (DataContext is PersChatViewModel vm)
            {
                vm.IsDragOver = false;
            }
        }

        private void OnDrop(object? sender, DragEventArgs e)
        {
            if (DataContext is PersChatViewModel vm && e.Data.Contains(DataFormats.FileNames))
            {
                vm.IsDragOver = false;
                var files = e.Data.GetFileNames();
                if (files != null)
                {
                    vm.HandleDroppedFilesCommand.Execute(files);
                }
            }
            e.Handled = true;
        }
    }
}
