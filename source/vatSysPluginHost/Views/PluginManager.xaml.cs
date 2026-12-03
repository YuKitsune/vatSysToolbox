using System.Collections.Specialized;
using System.Windows.Controls;
using vatSysPluginHost.ViewModels;

namespace vatSysPluginHost.Views;

public partial class PluginManager : UserControl
{
    public PluginManager(PluginManagerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        // Show the newest log entry
        viewModel.LogEntries.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems is { Count: > 0 })
                LogList.ScrollIntoView(e.NewItems[e.NewItems.Count - 1]);
        };
    }
}
