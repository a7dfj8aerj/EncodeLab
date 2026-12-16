using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace EncodeLab.Desktop;

public partial class MainWindow
{
    DataGridLength[] benchmarkDefaults = [];
    double dragWidth;
    double originalWidth;

    static double ColumnWidth(DataGridColumn column)
    {
        double width = column.Width.IsAbsolute ? column.Width.Value : column.ActualWidth;
        return Math.Max(ManualColumnMinimum, width);
    }

    static void ApplyVisibility(DataGrid grid, string[]? hidden)
    {
        var visible = grid.Columns.Where(c => hidden?.Contains(c.SortMemberPath) != true).ToList();
        if (visible.Count == 0) visible.Add(grid.Columns[0]);
        foreach (var column in grid.Columns)
            column.Visibility = visible.Contains(column) ? Visibility.Visible : Visibility.Collapsed;
    }

    void InitializeColumns()
    {
        benchmarkDefaults = BenchmarkTable.Columns.Select(c => c.Width).ToArray();
        foreach (var column in BenchmarkTable.Columns)
            column.MinWidth = ManualColumnMinimum;
        if (prefs.BenchmarkWidths is {} widths && widths.Length == BenchmarkTable.Columns.Count)
            for (int i=0; i<widths.Length; i++)
                BenchmarkTable.Columns[i].Width = Math.Max(ManualColumnMinimum, widths[i]);
        ApplyVisibility(Results, prefs.HiddenHistory??["Build","BuildVersion","EncodeCommand"]);
        ApplyVisibility(BenchmarkTable, prefs.HiddenBenchmark);
    }

    void PersistColumns(DataGrid grid)
    {
        var hidden = grid.Columns.Where(c => c.Visibility != Visibility.Visible)
            .Select(c => c.SortMemberPath).ToArray();
        if (grid == Results)
        {
            prefs = prefs with { HiddenHistory = hidden };
            StoreWidths();
            ScheduleFit();
        }
        else
        {
            var widths = grid.Columns.All(c => c.Width.IsAbsolute)
                ? grid.Columns.Select(ColumnWidth).ToArray() : null;
            prefs = prefs with { HiddenBenchmark = hidden, BenchmarkWidths = widths };
        }
        if (ready) Save();
    }

    void StartManualSizing(DataGrid grid)
    {
        var widths = grid.Columns.Select(ColumnWidth).ToArray();
        if (grid == Results && prefs.AutoFit)
        {
            fitTimer.Stop();
            prefs = prefs with { Widths = widths };
            FitColumns.IsChecked = false;
        }
        for (int i=0; i<widths.Length; i++) grid.Columns[i].Width = widths[i];
    }

    void DividerStart(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb { TemplatedParent: DataGridColumnHeader { Column: {} column } }) return;
        StartManualSizing(Results.Columns.Contains(column) ? Results : BenchmarkTable);
        originalWidth = dragWidth = ColumnWidth(column);
        e.Handled = true;
    }

    void DividerMove(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb { TemplatedParent: DataGridColumnHeader { Column: {} column } }) return;
        dragWidth = Math.Clamp(dragWidth + e.HorizontalChange, ManualColumnMinimum, 10000);
        column.Width = dragWidth;
        e.Handled = true;
    }

    void DividerEnd(object sender, DragCompletedEventArgs e)
    {
        if (sender is not Thumb { TemplatedParent: DataGridColumnHeader { Column: {} column } }) return;
        if (e.Canceled) column.Width = originalWidth;
        PersistColumns(Results.Columns.Contains(column) ? Results : BenchmarkTable);
        e.Handled = true;
    }

    void EditColumns(object sender, RoutedEventArgs e)
    {
        var grid = sender == HistoryColumns ? Results : BenchmarkTable;
        var dialog = new Window {
            Owner=this, Title=T("Columns"), Width=390, Height=Math.Min(650,SystemParameters.WorkArea.Height-50),
            MinWidth=330, MinHeight=260, WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ShowInTaskbar=false, FontFamily=FontFamily, FontSize=14
        };
        var body = new DockPanel { Margin=new Thickness(16) };
        dialog.Content=body;
        var buttons = new DockPanel { Margin=new Thickness(0,12,0,0), LastChildFill=false };
        DockPanel.SetDock(buttons,Dock.Bottom);
        body.Children.Add(buttons);
        var apply = new Button { Content=T("ApplyColumns"), IsDefault=true, MinWidth=72 };
        var cancel = new Button { Content=T("Stop"), IsCancel=true, Margin=new Thickness(0,0,8,0) };
        var reset = new Button { Content=T("ResetColumns") };
        DockPanel.SetDock(apply,Dock.Right);
        DockPanel.SetDock(cancel,Dock.Right);
        buttons.Children.Add(apply);
        buttons.Children.Add(cancel);
        buttons.Children.Add(reset);
        var note = new TextBlock { Text=T("WidthHelp"), TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,0,0,10) };
        DockPanel.SetDock(note,Dock.Top);
        body.Children.Add(note);
        var list = new StackPanel();
        body.Children.Add(new ScrollViewer { Content=list, VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        var editors = new List<(DataGridColumn Column,CheckBox Visible,TextBox Width,int Initial)>();
        foreach (var column in grid.Columns)
        {
            int initial=(int)Math.Round(ColumnWidth(column));
            var row = new DockPanel { Margin=new Thickness(0,3,6,3) };
            var check = new CheckBox { Content=column.Header, IsChecked=column.Visibility==Visibility.Visible,
                VerticalAlignment=VerticalAlignment.Center };
            var field = new TextBox { Width=85, Text=initial.ToString(), TextAlignment=TextAlignment.Right };
            System.Windows.Automation.AutomationProperties.SetName(field,column.Header+" "+T("ColumnWidth"));
            DockPanel.SetDock(field,Dock.Right);
            row.Children.Add(field);
            row.Children.Add(check);
            list.Children.Add(row);
            editors.Add((column,check,field,initial));
        }
        reset.Click+=(_,_)=>{
            ApplyVisibility(grid,grid==Results?["Build","BuildVersion","EncodeCommand"]:null);
            if (grid==Results) {
                FitColumns.IsChecked=true;
                prefs=prefs with { Widths=null };
            } else {
                for(int i=0;i<benchmarkDefaults.Length;i++)grid.Columns[i].Width=benchmarkDefaults[i];
            }
            PersistColumns(grid);
            dialog.DialogResult=true;
        };
        apply.Click+=(_,_)=>{
            if (!editors.Any(x=>x.Visible.IsChecked==true)) { note.Text=T("KeepColumn"); return; }
            var changes=new Dictionary<DataGridColumn,int>();
            foreach(var item in editors)
            {
                if (!int.TryParse(item.Width.Text,out int width) || width is <40 or >10000)
                {
                    note.Text=T("WidthRange");
                    item.Width.Focus();
                    item.Width.SelectAll();
                    return;
                }
                if(width!=item.Initial)changes[item.Column]=width;
            }
            if(changes.Count>0)StartManualSizing(grid);
            foreach(var (column,width) in changes)column.Width=width;
            ApplyVisibility(grid,editors.Where(x=>x.Visible.IsChecked!=true).Select(x=>x.Column.SortMemberPath).ToArray());
            PersistColumns(grid);
            dialog.DialogResult=true;
        };
        dialog.ShowDialog();
    }
}
